/*
 * This file is part of BelkoProtocol, a Better Rimworlds Project.
 *
 * Copyright © 2026 Theodore R. Smith
 * Author: Theodore R. Smith <hopeseekr@gmail.com>
 *   GPG Fingerprint: D8EA 6E4D 5952 159D 7759  2BB4 EEB6 CE72 F441 EC41
 *   https://github.com/BetterRimworlds/BelkoProtocol/
 *
 * This file is licensed under the CC BY-ND License.
 */

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text;
using RimWorld;
using Verse;
using Verse.AI;

namespace BetterRimworlds.BelkoProtocol;

/// ThinkNode job giver that assigns authorized, geographically bounded labor jobs
/// to Belko-implanted prisoners according to their individual priorities and the
/// map-wide prisoner schedule.
/// Strictly enforces Prisoner Area boundaries for both job targets and hauling destinations.
public class JobGiver_BelkoPrisonerLabor : ThinkNode_JobGiver
{
    private const int MaxCellsToInspectPerGiver = 120;
    private const int MaxThingsToInspectPerGiver = 96;
    private static readonly ConditionalWeakTable<Pawn, LaborTraceStamp> TraceStamps = new();

    protected override Job TryGiveJob(Pawn pawn)
    {
        StringBuilder trace = BeginTrace(pawn);
        Job job = FindLaborJob(pawn, trace);
        if (trace != null)
        {
            trace.Append(job == null
                ? "result: no labor job"
                : $"result: {job.def.defName} at {job.targetA}");
            LaborTrace.Write(trace.ToString());
        }

        return job;
    }

    private static StringBuilder BeginTrace(Pawn pawn)
    {
        if (BelkoProtocol.Settings?.debugMode != true || pawn?.IsPrisonerOfColony != true ||
            !BelkoImplantUtility.HasImplant(pawn))
        {
            return null;
        }

        int now = Find.TickManager.TicksGame;
        LaborTraceStamp stamp = TraceStamps.GetValue(pawn, static _ => new LaborTraceStamp());
        if (now >= stamp.Tick && now - stamp.Tick < LaborTrace.IntervalTicks)
        {
            return null;
        }

        stamp.Tick = now;
        return new StringBuilder($"Labor trace: {pawn.LabelShort} ({pawn.ThingID}) at {pawn.Position}, tick {now}; ");
    }

    private sealed class LaborTraceStamp
    {
        public int Tick = -LaborTrace.IntervalTicks;
    }

    private static Job FindLaborJob(Pawn pawn, StringBuilder trace)
    {
        if (!LaborUtility.CanPerformBelkoLabor(pawn, out string reason))
        {
            trace?.Append($"ineligible: {reason}; ");
            return null;
        }

        Map map = pawn.Map;
        MapComponent_BelkoPrisonerManager mgr = map.GetComponent<MapComponent_BelkoPrisonerManager>();
        if (mgr == null)
        {
            trace?.Append("map manager missing; ");
            return null;
        }

        Area_Allowed area = mgr.PrisonerArea;
        if (area == null || area.TrueCount == 0)
        {
            trace?.Append("Prisoner Area missing or empty; ");
            return null;
        }

        // Respect map-wide prisoner schedule (Section 12.6).
        TimeAssignmentDef curAssignment = mgr.Schedule.GetCurrentAssignment(map);
        trace?.Append($"hour {GenLocalDate.HourOfDay(map)} ({curAssignment.defName}); ");
        if (curAssignment == TimeAssignmentDefOf.Sleep)
        {
            return null;
        }

        // Vanilla prisoners may not have a Joy need, but the recreation slot still applies.
        if (curAssignment == TimeAssignmentDefOf.Joy)
        {
            trace?.Append("recreation takes priority; ");
            return null;
        }

        LaborSettings settings = mgr.GetOrCreateLaborSettings(pawn);
        trace?.Append($"pollution priority {settings.GetPriority(BelkoLaborCategory.PollutionCleanup)}, " +
                      $"cleanup setting {BelkoProtocol.Settings?.pollutionCleanupLaborEnabled}, " +
                      $"marked cells {map.areaManager.PollutionClear?.TrueCount ?? 0}; ");

        // Scan categories in descending priority order: High -> Normal -> Low.
        for (int prio = (int)BelkoLaborPriority.High; prio >= (int)BelkoLaborPriority.Low; prio--)
        {
            BelkoLaborPriority targetPrio = (BelkoLaborPriority)prio;
            for (int c = 0; c < LaborUtility.AllCategories.Length; c++)
            {
                BelkoLaborCategory category = LaborUtility.AllCategories[c];
                if (settings.GetPriority(category) != targetPrio)
                {
                    continue;
                }

                List<WorkGiverDef> givers = LaborUtility.GetWorkGiversForCategory(category);
                if (givers == null || givers.Count == 0)
                {
                    if (category == BelkoLaborCategory.PollutionCleanup)
                    {
                        trace?.Append("no pollution work giver available; ");
                    }
                    continue;
                }

                for (int g = 0; g < givers.Count; g++)
                {
                    WorkGiverDef wgDef = givers[g];
                    if (wgDef == null)
                    {
                        continue;
                    }

                    StringBuilder pollutionTrace = category == BelkoLaborCategory.PollutionCleanup ? trace : null;
                    pollutionTrace?.Append($"{wgDef.defName}: ");

                    if (wgDef.workType != null && pawn.WorkTypeIsDisabled(wgDef.workType))
                    {
                        pollutionTrace?.Append($"work type {wgDef.workType.defName} disabled for pawn; ");
                        continue;
                    }

                    if (wgDef.Worker is not WorkGiver_Scanner scanner)
                    {
                        pollutionTrace?.Append("not a scanner; ");
                        continue;
                    }

                    try
                    {
                        if (scanner.ShouldSkip(pawn))
                        {
                            pollutionTrace?.Append("ShouldSkip returned true; ");
                            continue;
                        }

                        Job job = TryGetJobFromScanner(pawn, scanner, area, map, pollutionTrace);
                        if (job != null && IsJobAuthorized(pawn, job, area, map))
                        {
                            job.workGiverDef = wgDef;
                            return job;
                        }

                        if (job != null)
                        {
                            pollutionTrace?.Append($"job at {job.targetA} failed final authorization; ");
                        }
                    }
                    catch (Exception ex)
                    {
                        pollutionTrace?.Append($"scanner threw {ex.GetType().Name}; ");
                        ContractUtility.DebugLog(
                            $"WorkGiver {wgDef.defName} threw for prisoner {pawn.LabelShort}: {ex.Message}");
                    }
                }
            }
        }

        return null;
    }

    private static Job TryGetJobFromScanner(
        Pawn pawn,
        WorkGiver_Scanner scanner,
        Area_Allowed area,
        Map map,
        StringBuilder pollutionTrace)
    {
        WorkGiverDef def = scanner.def;

        // 1. Cell-based WorkGivers (e.g., ClearPollution, ClearSnow, GrowerSow, GrowerHarvest).
        if (def.scanCells)
        {
            IEnumerable<IntVec3> cells = scanner.PotentialWorkCellsGlobal(pawn);
            if (cells != null)
            {
                IntVec3 bestCell = IntVec3.Invalid;
                int bestDistSq = int.MaxValue;
                int inspected = 0;
                int markedInArea = 0;
                int pollutedInspected = 0;
                int scannerAccepted = 0;
                int failedReachability = 0;
                IntVec3 firstUnreachable = IntVec3.Invalid;
                IntVec3 pawnPos = pawn.Position;

                foreach (IntVec3 c in cells)
                {
                    if (!c.InBounds(map) || !area[c])
                    {
                        continue;
                    }

                    markedInArea++;
                    int distSq = (c - pawnPos).LengthHorizontalSquared;
                    if (distSq >= bestDistSq)
                    {
                        continue;
                    }

                    inspected++;
                    if (inspected > MaxCellsToInspectPerGiver && bestCell.IsValid)
                    {
                        break;
                    }

                    if (pollutionTrace != null && map.pollutionGrid.IsPolluted(c))
                    {
                        pollutedInspected++;
                    }

                    if (!scanner.HasJobOnCell(pawn, c))
                    {
                        continue;
                    }

                    scannerAccepted++;
                    if (!BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, c, scanner.PathEndMode, Danger.Some))
                    {
                        failedReachability++;
                        if (!firstUnreachable.IsValid)
                        {
                            firstUnreachable = c;
                        }
                        continue;
                    }

                    bestDistSq = distSq;
                    bestCell = c;

                    if (distSq <= 16)
                    {
                        break;
                    }
                }

                pollutionTrace?.Append($"scan saw {markedInArea} marked cells in area, inspected {pollutedInspected} polluted cells, " +
                                       $"scanner accepted {scannerAccepted}, Belko reachability rejected {failedReachability}; ");
                if (pollutionTrace != null && firstUnreachable.IsValid)
                {
                    bool vanillaReachable = pawn.CanReach(firstUnreachable, scanner.PathEndMode, Danger.Some);
                    pollutionTrace.Append($"first rejected cell {firstUnreachable}: vanilla CanReach={vanillaReachable}; ");
                }

                if (bestCell.IsValid)
                {
                    Job cellJob = scanner.JobOnCell(pawn, bestCell);
                    if (cellJob != null)
                    {
                        return cellJob;
                    }
                    pollutionTrace?.Append($"JobOnCell returned null at {bestCell}; ");
                }
            }
            else
            {
                pollutionTrace?.Append("scanner did not return any cell list; ");
            }
        }

        // 2. Thing-based WorkGivers (e.g., CleanFilth, HaulGeneral, PlantsCut, PoluxKeeper_DeliverWastepack).
        if (def.scanThings)
        {
            IEnumerable<Thing> globalThings = scanner.PotentialWorkThingsGlobal(pawn);
            if (globalThings != null)
            {
                Thing bestThing = null;
                int bestDistSq = int.MaxValue;
                int inspected = 0;
                IntVec3 pawnPos = pawn.Position;

                foreach (Thing t in globalThings)
                {
                    if (t == null || t.Destroyed || !t.Spawned || !area[t.Position])
                    {
                        continue;
                    }

                    int distSq = (t.Position - pawnPos).LengthHorizontalSquared;
                    if (distSq >= bestDistSq)
                    {
                        continue;
                    }

                    inspected++;
                    if (inspected > MaxThingsToInspectPerGiver && bestThing != null)
                    {
                        break;
                    }

                    if (!scanner.HasJobOnThing(pawn, t))
                    {
                        continue;
                    }

                    if (!BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, t, scanner.PathEndMode, Danger.Some))
                    {
                        continue;
                    }

                    bestDistSq = distSq;
                    bestThing = t;

                    if (distSq <= 16)
                    {
                        break;
                    }
                }

                if (bestThing != null)
                {
                    Job thingJob = scanner.JobOnThing(pawn, bestThing);
                    if (thingJob != null)
                    {
                        return thingJob;
                    }
                }
            }
            else if (!scanner.PotentialWorkThingRequest.IsUndefined)
            {
                Predicate<Thing> validator = t =>
                    t != null &&
                    !t.Destroyed &&
                    t.Spawned &&
                    area[t.Position] &&
                    scanner.HasJobOnThing(pawn, t) &&
                    BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, t, scanner.PathEndMode, Danger.Some);

                Thing closest = GenClosest.ClosestThingReachable(
                    pawn.Position,
                    map,
                    scanner.PotentialWorkThingRequest,
                    scanner.PathEndMode,
                    TraverseParms.For(pawn, Danger.Some),
                    maxDistance: 9999f,
                    validator: validator);

                if (closest != null)
                {
                    Job thingJob = scanner.JobOnThing(pawn, closest);
                    if (thingJob != null)
                    {
                        return thingJob;
                    }
                }
            }
        }

        return null;
    }

    /// Verifies that every target in the generated job (pickup, destination, queued cells)
    /// resides within the Prisoner Area and is reachable without crossing prohibited cells.
    private static bool IsJobAuthorized(Pawn pawn, Job job, Area_Allowed area, Map map)
    {
        if (job == null || area == null || map == null)
        {
            return false;
        }

        if (job.targetA.IsValid && !IsTargetInsideArea(pawn, job.targetA, area, map))
        {
            return false;
        }

        if (job.targetB.IsValid && !IsTargetInsideArea(pawn, job.targetB, area, map))
        {
            return false;
        }

        if (job.targetQueueA != null)
        {
            for (int i = 0; i < job.targetQueueA.Count; i++)
            {
                if (job.targetQueueA[i].IsValid && !IsTargetInsideArea(pawn, job.targetQueueA[i], area, map))
                {
                    return false;
                }
            }
        }

        if (job.targetQueueB != null)
        {
            for (int i = 0; i < job.targetQueueB.Count; i++)
            {
                if (job.targetQueueB[i].IsValid && !IsTargetInsideArea(pawn, job.targetQueueB[i], area, map))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool IsTargetInsideArea(
        Pawn pawn,
        LocalTargetInfo target,
        Area_Allowed area,
        Map map)
    {
        IntVec3 c = target.Cell;
        if (!c.InBounds(map) || !area[c])
        {
            return false;
        }

        return BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, target, PathEndMode.ClosestTouch, Danger.Some);
    }
}
