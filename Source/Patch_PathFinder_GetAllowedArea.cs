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

/// Phase II Patch 12: Feeds Area_BelkoPrisoners into RimWorld's native pathfinder allowed-area
/// lookup so armed Belko-implanted prisoners route around forbidden cells the same way
/// colonists respect allowed areas instead of cutting straight through prohibited zones.
/// Resolves Verse.PathUtility.GetAllowedArea (1.6+) with fallback to Verse.AI.PathFinder.GetAllowedArea (1.2-1.5).
[HarmonyPatch]
internal static class Patch_PathFinder_GetAllowedArea
{
    private static MethodBase TargetMethod()
    {
        Type pathUtilityType = AccessTools.TypeByName("Verse.PathUtility");
        if (pathUtilityType != null)
        {
            MethodInfo method = AccessTools.Method(pathUtilityType, "GetAllowedArea", new[] { typeof(Pawn) });
            if (method != null)
            {
                return method;
            }
        }

        return AccessTools.Method(typeof(PathFinder), "GetAllowedArea", new[] { typeof(Pawn) });
    }

    private static void Postfix(Pawn pawn, ref Area __result)
    {
        if (__result != null || pawn == null || !pawn.Spawned || !pawn.IsPrisonerOfColony)
        {
            return;
        }

        if (!BelkoImplantUtility.IsArmed(pawn) || PrisonBreakUtility.IsPrisonBreaking(pawn))
        {
            return;
        }

        Area_Allowed area = BelkoBoundaryUtility.GetPrisonerArea(pawn.Map);
        if (area != null && area.TrueCount > 0)
        {
            __result = area;
        }
    }
}
