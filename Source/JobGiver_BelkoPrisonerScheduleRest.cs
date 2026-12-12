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

/// During scheduled Sleep hours on the map-wide prisoner schedule, sends implanted prisoners
/// to their assigned/available prison bed if they are not already fully rested.
public class JobGiver_BelkoPrisonerScheduleRest : ThinkNode_JobGiver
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

        if (pawn.needs?.rest == null || pawn.needs.rest.CurLevelPercentage >= 0.85f)
        {
            return null;
        }

        MapComponent_BelkoPrisonerManager mgr = pawn.Map.GetComponent<MapComponent_BelkoPrisonerManager>();
        if (mgr == null || mgr.Schedule.GetCurrentAssignment(pawn.Map) != TimeAssignmentDefOf.Sleep)
        {
            return null;
        }

        Building_Bed bed = RestUtility.FindBedFor(pawn);
        if (bed != null &&
            bed.ForPrisoners &&
            JobGiver_BelkoPrisonerReturnToCell.IsShelteredPrisonRoom(bed.GetRoom()) &&
            bed.Position.Roofed(pawn.Map) &&
            BelkoBoundaryUtility.CanReachAuthorizedTarget(pawn, bed, PathEndMode.OnCell, Danger.Some))
        {
            return JobMaker.MakeJob(JobDefOf.LayDown, bed);
        }

        return null;
    }
}
