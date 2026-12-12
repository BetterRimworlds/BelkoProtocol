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

using RimWorld;
using Verse;
using Verse.AI;

namespace BetterRimworlds.BelkoProtocol;

/// Allows free roaming during safe recreation hours. Otherwise, when no labor
/// or higher-priority job is available, sends prisoners back to roofed accommodation.
public class JobGiver_BelkoPrisonerReturnToCell : ThinkNode_JobGiver
{
    protected override Job TryGiveJob(Pawn pawn)
    {
        if (pawn == null ||
            !pawn.Spawned ||
            pawn.Map == null ||
            !pawn.IsPrisonerOfColony ||
            pawn.Downed ||
            pawn.InMentalState ||
            PrisonBreakUtility.IsPrisonBreaking(pawn))
        {
            return null;
        }

        if (!BelkoImplantUtility.IsArmed(pawn) || TransportUtility.IsTransportSuspended(pawn))
        {
            return null;
        }

        Map map = pawn.Map;
        Area_Allowed area = BelkoBoundaryUtility.GetPrisonerArea(map);
        if (area == null || area.TrueCount == 0)
        {
            return null;
        }

        if (CanRoamForRecreation(pawn) &&
            CellFinder.TryFindRandomReachableNearbyCell(
                pawn.Position,
                map,
                radius: 28f,
                TraverseParms.For(pawn, Danger.Some),
                cellValidator: c => c != pawn.Position && c.Standable(map) &&
                    BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, c, PathEndMode.OnCell, Danger.Some),
                regionValidator: null,
                out IntVec3 recreationCell))
        {
            // Keep the expiry short near an hour boundary so roaming doesn't run far into the next slot.
            int ticksUntilNextHour = GenDate.TicksPerHour - GenLocalDate.DayTick(map) % GenDate.TicksPerHour;
            return MakeWanderJob(recreationCell, Math.Min(Rand.Range(180, 420), ticksUntilNextHour));
        }

        Room currentRoom = pawn.GetRoom();
        if (IsShelteredPrisonRoom(currentRoom) && pawn.Position.Roofed(map) && area[pawn.Position])
        {
            if (CellFinder.TryFindRandomReachableNearbyCell(
                    pawn.Position,
                    map,
                    radius: 6f,
                    TraverseParms.For(pawn, Danger.Some),
                    cellValidator: c => c != pawn.Position && c.GetRoom(map) == currentRoom &&
                        IsReachableShelterCell(pawn, c, area),
                    regionValidator: r => r.Room == currentRoom,
                    out IntVec3 wanderCell))
            {
                return MakeWanderJob(wanderCell, Rand.Range(180, 420));
            }
        }
        else
        {
            IntVec3 destination = FindReturnCell(pawn, area);
            if (destination.IsValid)
            {
                Job gotoJob = JobMaker.MakeJob(JobDefOf.Goto, destination);
                gotoJob.locomotionUrgency = LocomotionUrgency.Jog;
                return gotoJob;
            }
        }

        // Don't fall through to outdoor wandering when no sheltered cell is reachable.
        return JobMaker.MakeJob(JobDefOf.Wait, 240);
    }

    internal static bool CanRoamForRecreation(Pawn pawn)
    {
        Map map = pawn.Map;
        return map.GetComponent<MapComponent_BelkoPrisonerManager>()?.Schedule.GetCurrentAssignment(map) ==
            TimeAssignmentDefOf.Joy && JoyUtility.EnjoyableOutsideNow(pawn);
    }

    private static Job MakeWanderJob(IntVec3 destination, int expiryInterval)
    {
        Job job = JobMaker.MakeJob(JobDefOf.GotoWander, destination);
        job.locomotionUrgency = LocomotionUrgency.Amble;
        job.expiryInterval = expiryInterval;
        return job;
    }

    internal static bool IsShelteredPrisonRoom(Room room)
    {
        return room != null && room.IsPrisonCell && !room.PsychologicallyOutdoors;
    }

    private static IntVec3 FindReturnCell(Pawn pawn, Area_Allowed area)
    {
        IntVec3 closest = IntVec3.Invalid;
        int closestDistance = int.MaxValue;
        var reachableRegions = new Dictionary<Region, bool>();
        Building_Bed ownedBed = pawn.ownership?.OwnedBed;
        if (ownedBed != null && ownedBed.Map == pawn.Map && ownedBed.ForPrisoners)
        {
            FindClosestShelteredCell(pawn, ownedBed.GetRoom(), area, reachableRegions, ref closest, ref closestDistance);
            if (closest.IsValid)
            {
                return closest;
            }
        }

        var checkedRooms = new HashSet<Room>();
        foreach (Building_Bed bed in pawn.Map.listerBuildings.AllBuildingsColonistOfClass<Building_Bed>())
        {
            if (bed.Spawned && bed.ForPrisoners && checkedRooms.Add(bed.GetRoom()))
            {
                FindClosestShelteredCell(pawn, bed.GetRoom(), area, reachableRegions, ref closest, ref closestDistance);
            }
        }

        return closest;
    }

    private static void FindClosestShelteredCell(
        Pawn pawn,
        Room room,
        Area_Allowed area,
        Dictionary<Region, bool> reachableRegions,
        ref IntVec3 closest,
        ref int closestDistance)
    {
        if (!IsShelteredPrisonRoom(room))
        {
            return;
        }

        Map map = pawn.Map;
        foreach (IntVec3 cell in room.Cells)
        {
            int distance = (cell - pawn.Position).LengthHorizontalSquared;
            if (distance >= closestDistance || !area[cell] || !cell.Roofed(map) || !cell.Standable(map))
            {
                continue;
            }

            Region region = cell.GetRegion(map);
            if (region == null)
            {
                continue;
            }

            if (!reachableRegions.TryGetValue(region, out bool canReach))
            {
                canReach = BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, cell, PathEndMode.OnCell, Danger.Some);
                reachableRegions[region] = canReach;
            }

            if (canReach)
            {
                closest = cell;
                closestDistance = distance;
            }
        }
    }

    private static bool IsReachableShelterCell(Pawn pawn, IntVec3 cell, Area_Allowed area)
    {
        return area[cell] && cell.Roofed(pawn.Map) && cell.Standable(pawn.Map) &&
            BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, cell, PathEndMode.OnCell, Danger.Some);
    }
}
