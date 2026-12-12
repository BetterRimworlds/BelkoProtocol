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

namespace BetterRimworlds.BelkoProtocol;

/// Situational thought worker for "Allowed outside the prison" (Section 9).
/// Applies when a genuine prisoner with an operational Belko implant is within their
/// authorized Prisoner Area and outside conventional internal prison accommodation.
public class ThoughtWorker_BelkoOutdoorFreedom : ThoughtWorker
{
    protected override ThoughtState CurrentStateInternal(Pawn p)
    {
        if (p == null ||
            !p.Spawned ||
            p.Map == null ||
            p.Dead ||
            !p.IsPrisonerOfColony)
        {
            return ThoughtState.Inactive;
        }

        if (!BelkoImplantUtility.IsArmed(p))
        {
            return ThoughtState.Inactive;
        }

        if (!BelkoBoundaryUtility.IsInAuthorizedArea(p))
        {
            return ThoughtState.Inactive;
        }

        // Remove the benefit while inside conventional internal prison accommodation.
        Room room = p.GetRoom();
        if (room != null && !room.PsychologicallyOutdoors && room.IsPrisonCell)
        {
            return ThoughtState.Inactive;
        }

        return ThoughtState.ActiveAtStage(0);
    }
}
