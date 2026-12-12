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

using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace BetterRimworlds.BelkoProtocol;

/// Unified geographical authorization and deterministic boundary enforcement engine
/// for Belko-implanted prisoners. Used consistently by wandering, labor, pathfinding,
/// doors, alerts, and enforcement.
public static class BelkoBoundaryUtility
{
    private const int AreaShrinkAttributionWindowTicks = GenDate.TicksPerHour * 2;
    public const int MapEdgeEscapeStopDistance = 8;

    public static bool IsFleeingOrEscaping(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || !pawn.Spawned)
        {
            return false;
        }

        if (PrisonBreakUtility.IsPrisonBreaking(pawn))
        {
            return true;
        }

        if (pawn.CurJob != null && pawn.CurJob.exitMapOnArrival)
        {
            return true;
        }

        if (pawn.CurJobDef == JobDefOf.Flee || pawn.CurJobDef == JobDefOf.FleeAndCower)
        {
            return true;
        }

        if (pawn.InMentalState && pawn.MentalStateDef == MentalStateDefOf.PanicFlee)
        {
            return true;
        }

        DutyDef dutyDef = pawn.mindState?.duty?.def;
        if (dutyDef != null &&
            (dutyDef == DutyDefOf.PrisonerEscape ||
             dutyDef == DutyDefOf.ExitMapBest ||
             dutyDef == DutyDefOf.ExitMapRandom ||
             dutyDef == DutyDefOf.ExitMapBestAndDefendSelf ||
             dutyDef == DutyDefOf.ExitMapNearDutyTarget))
        {
            return true;
        }

        return false;
    }

    /// Guarantees a Belko-implanted colony prisoner cannot escape off the map edge.
    /// Drops any fleeing prisoner within 8 cells of the map edge (or attempting Pawn.ExitMap)
    /// into a multi-day catatonic breakdown.
    public static bool TryEnforceMapEdgeAntiEscape(Pawn pawn, HediffComp_BelkoImplant comp, bool forceAtExit = false)
    {
        if (pawn == null || comp == null || pawn.Dead || !pawn.Spawned || pawn.Map == null)
        {
            return false;
        }

        if (!pawn.Map.IsPlayerHome || !pawn.IsPrisonerOfColony || comp.state == BelkoImplantState.Dormant)
        {
            return false;
        }

        // Authorized player-faction warden carrying the prisoner is never treated as an escape.
        if (pawn.CarriedBy != null && pawn.CarriedBy.Faction == Faction.OfPlayer)
        {
            return false;
        }

        if (ContractUtility.TryGetActiveContract(pawn, out QuestPart_BelkoPrisonerContract contract) &&
            contract.IsPrisonerReturned(pawn))
        {
            return false;
        }

        if (!forceAtExit)
        {
            if (pawn.Downed)
            {
                return false;
            }

            if (pawn.Position.DistanceToEdge(pawn.Map) > MapEdgeEscapeStopDistance || !IsFleeingOrEscaping(pawn))
            {
                return false;
            }
        }

        BelkoImplantUtility.ApplyMapEdgeCatatonicBreakdown(pawn);
        return true;
    }

    public static Area_Allowed GetPrisonerArea(Map map)
    {
        if (map == null || !map.IsPlayerHome)
        {
            return null;
        }

        return map.GetComponent<MapComponent_BelkoPrisonerManager>()?.PrisonerArea;
    }

    public static Area_Allowed GetOrCreatePrisonerArea(Map map)
    {
        if (map == null || !map.IsPlayerHome)
        {
            return null;
        }

        return map.GetComponent<MapComponent_BelkoPrisonerManager>()?.EnsurePrisonerArea();
    }

    public static bool IsAuthorizedCell(Pawn pawn, IntVec3 cell, Map map)
    {
        if (map == null || !cell.InBounds(map))
        {
            return false;
        }

        Area_Allowed area = GetPrisonerArea(map);
        if (area == null || area.TrueCount == 0)
        {
            return false;
        }

        return area[cell];
    }

    public static bool IsInAuthorizedArea(Pawn pawn)
    {
        if (pawn == null || !pawn.Spawned || pawn.Map == null)
        {
            return false;
        }

        return IsAuthorizedCell(pawn, pawn.Position, pawn.Map);
    }

    /// Determines whether an armed implanted prisoner is permitted to open the given door.
    /// Grants access only to doors inside the Prisoner Area or directly bordering an authorized cell
    /// (never universal door access into unauthorized zones).
    public static bool IsDoorAuthorizedForPrisoner(Building_Door door, Pawn pawn)
    {
        if (door == null || pawn == null || !pawn.Spawned || door.Map == null)
        {
            return false;
        }

        Area_Allowed area = GetPrisonerArea(door.Map);
        if (area == null || area.TrueCount == 0)
        {
            return false;
        }

        IntVec3 pos = door.Position;
        if (area[pos])
        {
            return true;
        }

        // Also allow if the door connects two authorized cells (e.g. player painted both sides
        // of a doorway without painting the door tile itself), OR if the pawn is currently
        // outside and trying to step back into an authorized cell through this door.
        int authorizedNeighbors = 0;
        for (int i = 0; i < 4; i++)
        {
            IntVec3 adj = pos + GenAdj.CardinalDirections[i];
            if (adj.InBounds(door.Map) && area[adj])
            {
                authorizedNeighbors++;
            }
        }

        if (authorizedNeighbors >= 2)
        {
            return true;
        }

        if (authorizedNeighbors >= 1 && !area[pawn.Position])
        {
            return true;
        }

        return false;
    }

    /// Validates that a target lies within the Prisoner Area AND can be reached without
    /// voluntarily pathing through prohibited cells (handles disconnected Prisoner Areas).
    public static bool CanReachAuthorizedTarget(
        Pawn pawn,
        LocalTargetInfo target,
        PathEndMode peMode = PathEndMode.Touch,
        Danger maxDanger = Danger.Some)
    {
        if (pawn == null || !pawn.Spawned || pawn.Map == null || !target.IsValid)
        {
            return false;
        }

        Map map = pawn.Map;
        Area_Allowed area = GetPrisonerArea(map);
        if (area == null || area.TrueCount == 0)
        {
            return false;
        }

        IntVec3 destCell = target.Cell;
        if (!destCell.InBounds(map) || !area[destCell])
        {
            return false;
        }

        if (!pawn.CanReach(target, peMode, maxDanger))
        {
            return false;
        }

        // Fast-path: if pawn and target are in the same Region, check direct connectivity.
        if (pawn.Position.GetRegion(map) == destCell.GetRegion(map))
        {
            return true;
        }

        // Verify region-level path stays strictly within regions that contain authorized cells
        // so disconnected Prisoner Areas are never crossed via unauthorized hallways/fields.
        return HasAuthorizedRegionPath(pawn, destCell, area, map, maxDanger);
    }

    private static bool HasAuthorizedRegionPath(
        Pawn pawn,
        IntVec3 destCell,
        Area_Allowed area,
        Map map,
        Danger maxDanger)
    {
        Region startRegion = pawn.Position.GetRegion(map);
        Region destRegion = destCell.GetRegion(map);
        if (startRegion == null || destRegion == null)
        {
            return false;
        }

        if (startRegion == destRegion)
        {
            return true;
        }

        TraverseParms tp = TraverseParms.For(pawn, maxDanger, TraverseMode.ByPawn);
        bool found = false;

        RegionTraverser.BreadthFirstTraverse(
            startRegion,
            entryCondition: (from, to) =>
            {
                if (!to.Allows(tp, isDestination: to == destRegion))
                {
                    return false;
                }

                // Every intermediate region must intersect the Prisoner Area (or be an authorized doorway).
                return IsRegionAuthorized(to, pawn, area, map);
            },
            regionProcessor: reg =>
            {
                if (reg == destRegion)
                {
                    found = true;
                    return true;
                }

                return false;
            },
            maxRegions: 999999);

        return found;
    }

    private static bool IsRegionAuthorized(Region region, Pawn pawn, Area_Allowed area, Map map)
    {
        if (RegionHasAuthorizedCell(region, area))
        {
            return true;
        }

        if (region.type == RegionType.Portal)
        {
            Building_Door door = region.AnyCell.GetDoor(map);
            if (door != null && IsDoorAuthorizedForPrisoner(door, pawn))
            {
                return true;
            }
        }

        return false;
    }

    private static bool RegionHasAuthorizedCell(Region region, Area_Allowed area)
    {
        if (region == null || area == null)
        {
            return false;
        }

        // Fast check: test one cell guaranteed to belong to this region before iterating.
        if (area[region.AnyCell])
        {
            return true;
        }

        foreach (IntVec3 c in region.Cells)
        {
            if (area[c])
            {
                return true;
            }
        }

        return false;
    }

    /// Computes the Chebyshev distance from <paramref name="cell"/> to the nearest cell inside
    /// <paramref name="area"/>, bounded to <paramref name="maxSearchRadius"/> + 1.
    /// O(1) when inside the area; fast expanding-ring search only when outside.
    public static int GetDistanceOutsideAuthorizedArea(
        IntVec3 cell,
        Area_Allowed area,
        Map map,
        int maxSearchRadius)
    {
        if (area == null || map == null || !cell.InBounds(map))
        {
            return 0;
        }

        if (area[cell])
        {
            return 0;
        }

        int limit = Mathf.Max(1, maxSearchRadius);
        for (int r = 1; r <= limit; r++)
        {
            int minX = cell.x - r;
            int maxX = cell.x + r;
            int minZ = cell.z - r;
            int maxZ = cell.z + r;

            for (int x = minX; x <= maxX; x++)
            {
                IntVec3 top = new IntVec3(x, 0, maxZ);
                if (top.InBounds(map) && area[top]) return r;

                IntVec3 bot = new IntVec3(x, 0, minZ);
                if (bot.InBounds(map) && area[bot]) return r;
            }

            for (int z = minZ + 1; z < maxZ; z++)
            {
                IntVec3 left = new IntVec3(minX, 0, z);
                if (left.InBounds(map) && area[left]) return r;

                IntVec3 right = new IntVec3(maxX, 0, z);
                if (right.InBounds(map) && area[right]) return r;
            }
        }

        return limit + 1;
    }

    /// Deterministic boundary enforcement state machine invoked periodically for each
    /// pawn with an installed Belko implant.
    public static void EvaluatePawnBoundary(Pawn pawn, HediffComp_BelkoImplant comp)
    {
        if (pawn == null || comp == null || pawn.Dead)
        {
            return;
        }

        int now = Find.TickManager.TicksGame;

        // 1. Non-prisoners (recruited, released, etc.) automatically remain Dormant.
        if (!pawn.IsPrisonerOfColony)
        {
            if (comp.state != BelkoImplantState.Dormant)
            {
                comp.SetDormant();
                BelkoImplantUtility.ClearNeurologicalIncapacitation(pawn);
            }
            return;
        }

        // 2. Hard map-edge anti-escape safeguard: a fleeing Belko prisoner within 8 cells of
        // the map edge is immediately dropped into a multi-day catatonic breakdown, even if
        // transport suspension is active (as long as they are not being carried by a warden).
        if (TryEnforceMapEdgeAntiEscape(pawn, comp))
        {
            return;
        }

        // 3. Check manual incapacitation expiration.
        if (comp.manualIncapacitationUntilTick > 0 && now >= comp.manualIncapacitationUntilTick)
        {
            comp.CancelManualIncapacitation();
        }

        // 4. Check authorized transportation suspension (pods, shuttles, warden carry, delivery, manual hold).
        if (TransportUtility.IsTransportSuspended(pawn))
        {
            if (comp.state != BelkoImplantState.TransportSuspension)
            {
                comp.state = BelkoImplantState.TransportSuspension;
                comp.ClearViolation();
            }
            return;
        }

        Map map = pawn.Map;
        if (map == null || !map.IsPlayerHome)
        {
            return;
        }

        // 4. Ensure a valid Prisoner Area exists before enforcing anything.
        Area_Allowed area = GetOrCreatePrisonerArea(map);
        if (area == null || area.TrueCount == 0)
        {
            // Never treat a missing or empty Prisoner Area as an automatic violation (Section 7.5).
            comp.ClearViolation();
            return;
        }

        bool insideArea = area[pawn.Position];

        // 5. Transition from TransportSuspension or Dormant -> Armed once safely inside custody/area.
        if (comp.state == BelkoImplantState.TransportSuspension || comp.state == BelkoImplantState.Dormant)
        {
            if (insideArea)
            {
                comp.SetArmed();
                BelkoImplantUtility.ClearNeurologicalIncapacitation(pawn);
            }
            // If newly delivered outside the Prisoner Area, keep TransportSuspension until
            // a warden escorts them into the Prisoner Area (Section 4.2).
            return;
        }

        // 6. Armed / Incapacitating enforcement.
        if (insideArea)
        {
            if (comp.IsViolatingBoundary || comp.state == BelkoImplantState.Incapacitating)
            {
                comp.ClearViolation();
                comp.state = BelkoImplantState.Armed;
                BelkoForbidPatchManager.EnsurePatched();
                // Allow temporary incapacitation to recover cleanly without down/recovery loops.
            }
            return;
        }

        // Pawn is OUTSIDE the authorized Prisoner Area!
        if (comp.violationStartTick < 0)
        {
            comp.violationStartTick = now;
            if (!comp.violationNotified)
            {
                comp.violationNotified = true;
                Messages.Message(
                    "Belko_Warning_BoundaryViolation".Translate(pawn.LabelShort),
                    pawn,
                    MessageTypeDefOf.NegativeEvent);
            }
        }

        Settings settings = BelkoProtocol.Settings;
        int toleranceCells = Mathf.Max(1, settings?.terminalBoundaryToleranceCells ?? 5);
        int graceTicks = Mathf.Max(60, (settings?.firstStageGraceSeconds ?? 60) * 60);
        bool terminalEnabled = settings?.terminalEnforcementEnabled ?? true;

        int distanceOutside = GetDistanceOutsideAuthorizedArea(pawn.Position, area, map, toleranceCells);

        // Stage 2: Terminal violation if beyond permitted boundary tolerance.
        if (terminalEnabled && !comp.terminalExecuted && distanceOutside > toleranceCells)
        {
            ExecuteTerminalEnforcement(pawn, comp, now);
            return;
        }

        // Stage 1: First-stage non-lethal neurological incapacitation after grace period.
        if (now - comp.violationStartTick >= graceTicks)
        {
            if (comp.state != BelkoImplantState.Incapacitating)
            {
                comp.state = BelkoImplantState.Incapacitating;
                pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced);
            }

            if (!pawn.Downed)
            {
                BelkoImplantUtility.ApplyNeurologicalIncapacitation(pawn, 1.0f);
            }
        }
    }

    private static void ExecuteTerminalEnforcement(Pawn pawn, HediffComp_BelkoImplant comp, int now)
    {
        comp.terminalExecuted = true;
        comp.state = BelkoImplantState.TerminalViolation;

        Map map = pawn.Map;
        IntVec3 pos = pawn.Position;

        // Fictional non-explosive neurological overload visual indication (affects only the offending pawn).
        if (map != null && pos.InBounds(map))
        {
            FleckMaker.ThrowMicroSparks(pawn.DrawPos, map);
            FleckMaker.ThrowSmoke(pawn.DrawPos, map, 1.0f);
        }

        Find.LetterStack.ReceiveLetter(
            "Belko_Letter_TerminalEnforcementLabel".Translate(),
            "Belko_Letter_TerminalEnforcementText".Translate(pawn.LabelShort),
            LetterDefOf.Death,
            new TargetInfo(pos, map));

        // Section 17: If the player deliberately shrank the Prisoner Area out from under a contract
        // prisoner shortly before terminal enforcement, attribute it as contractual misuse rather
        // than unavoidable mortality.
        bool deliberateAreaMisuse =
            comp.areaShrinkAttributionTick > 0 &&
            (now - comp.areaShrinkAttributionTick) <= AreaShrinkAttributionWindowTicks;

        if (deliberateAreaMisuse &&
            ContractUtility.TryGetActiveContract(pawn, out QuestPart_BelkoPrisonerContract contract) &&
            !contract.IsPrisonerReturned(pawn))
        {
            contract.NotifyExplicitViolation(
                pawn,
                $"Contract prisoner {pawn.LabelShort} was killed by terminal Belko enforcement after the Prisoner Area was shrunk around them.");
        }

        // Inflict lethal neurological damage on the Brain using DamageDefOf.Burn so ordinary
        // autonomous enforcement counts toward Phase I mortality allowance (not ExecutionCut).
        BodyPartRecord brain = pawn.health?.hediffSet?.GetBrain();
        DamageInfo dinfo = new DamageInfo(
            DamageDefOf.Burn,
            amount: 999f,
            armorPenetration: 999f,
            angle: -1f,
            instigator: null,
            hitPart: brain,
            weapon: null,
            category: DamageInfo.SourceCategory.ThingOrUnknown);

        pawn.TakeDamage(dinfo);
        if (!pawn.Dead)
        {
            pawn.Kill(dinfo);
        }
    }
}
