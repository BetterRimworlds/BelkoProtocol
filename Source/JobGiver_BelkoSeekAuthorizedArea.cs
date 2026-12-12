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

/// If an armed Belko-implanted prisoner finds themselves outside their authorized Prisoner Area
/// (e.g., after an area modification or unexpected displacement) and is NOT prison-breaking
/// or in a mental state, immediately path back into the nearest authorized cell.
public class JobGiver_BelkoSeekAuthorizedArea : ThinkNode_JobGiver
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

        Area_Allowed area = BelkoBoundaryUtility.GetPrisonerArea(pawn.Map);
        if (area == null || area.TrueCount == 0 || area[pawn.Position])
        {
            return null;
        }

        if (CellFinder.TryFindRandomReachableNearbyCell(
                pawn.Position,
                pawn.Map,
                radius: 25f,
                TraverseParms.For(pawn, Danger.Some),
                cellValidator: c => c.Standable(pawn.Map) && area[c],
                regionValidator: null,
                out IntVec3 dest))
        {
            return JobMaker.MakeJob(JobDefOf.Goto, dest);
        }

        return null;
    }
}
