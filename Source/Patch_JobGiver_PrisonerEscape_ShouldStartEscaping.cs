/*
 * This file is part of BelkoProtocol, a Better Rimworlds Project.
 *
 * Copyright © 2026 Theodore R. Smith
 * Author: Theodore R. Smith <hopeseekr@gmail.com>
 *   GPG Fingerprint: D8EA 6E4D 5952 159D 7759  2BB4 EEB6 CE72 F441 EC41
 *   https://github.com/BetterRimworlds/BelkoProtocol/
 *
 * This file is licensed under the CC BY-ND License.
 *
 * =============================================================================
 * BELKO PROTOCOL PHASE II HARMONY PATCHES — SCOPE & COMPATIBILITY NOTES
 * =============================================================================
 * Every patch below is applied per-type inside try/catch in BelkoProtocol.cs.
 * All patches are strictly scoped to Belko-implanted prisoners and Area_BelkoPrisoners.
 * Ordinary non-implanted prisoners remain 100% subject to vanilla confinement.
 * =============================================================================
 */

using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace BetterRimworlds.BelkoProtocol;

/// Phase II Patch 4: Prevents healthy armed implanted prisoners who are legitimately outdoors
/// inside their Prisoner Area from triggering passive open-door escape behavior on every tick.
/// Genuine prison breaks (PrisonBreakUtility.IsPrisonBreaking) still attempt escape and
/// trigger implant boundary enforcement normally (Section 15).
[HarmonyPatch]
internal static class Patch_JobGiver_PrisonerEscape_ShouldStartEscaping
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(JobGiver_PrisonerEscape),
            "ShouldStartEscaping",
            new[] { typeof(Pawn) });
    }

    private static void Postfix(Pawn pawn, ref bool __result)
    {
        if (!__result || pawn == null || !pawn.IsPrisonerOfColony)
        {
            return;
        }

        HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(pawn);
        if (comp != null &&
            comp.state != BelkoImplantState.Dormant &&
            !PrisonBreakUtility.IsPrisonBreaking(pawn) &&
            BelkoBoundaryUtility.IsInAuthorizedArea(pawn))
        {
            __result = false;
        }
    }
}
