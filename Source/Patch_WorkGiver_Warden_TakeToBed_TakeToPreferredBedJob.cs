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

/// Phase II Patch 5: Prevents wardens from interrupting authorized labor or
/// scheduled roaming. Other prisoners can still be escorted normally.
[HarmonyPatch]
internal static class Patch_WorkGiver_Warden_TakeToBed_TakeToPreferredBedJob
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(WorkGiver_Warden_TakeToBed),
            "TakeToPreferredBedJob",
            new[] { typeof(Pawn), typeof(Pawn) });
    }

    private static bool Prefix(Pawn prisoner, ref Job __result)
    {
        if (prisoner == null || !prisoner.Spawned || !prisoner.IsPrisonerOfColony)
        {
            return true;
        }

        if (prisoner.Downed ||
            PrisonBreakUtility.IsPrisonBreaking(prisoner) ||
            HealthAIUtility.ShouldSeekMedicalRest(prisoner))
        {
            return true;
        }

        if (BelkoImplantUtility.IsArmed(prisoner) &&
            BelkoBoundaryUtility.IsInAuthorizedArea(prisoner) &&
            (LaborUtility.IsLaborWorkGiver(prisoner.CurJob?.workGiverDef) ||
             (prisoner.CurJobDef == JobDefOf.GotoWander &&
              JobGiver_BelkoPrisonerReturnToCell.CanRoamForRecreation(prisoner))))
        {
            __result = null;
            return false;
        }

        return true;
    }
}
