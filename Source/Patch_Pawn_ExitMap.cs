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

/// Phase II Patch 12: Final hard stop preventing any Belko-implanted colony prisoner from
/// leaving the map via Pawn.ExitMap. Drops them into a multi-day catatonic breakdown instead.
[HarmonyPatch]
internal static class Patch_Pawn_ExitMap
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(Pawn),
            nameof(Pawn.ExitMap),
            new[] { typeof(bool), typeof(Rot4) })
            ?? AccessTools.Method(typeof(Pawn), nameof(Pawn.ExitMap));
    }

    private static bool Prefix(Pawn __instance)
    {
        if (__instance == null || __instance.Dead || !__instance.Spawned || !__instance.IsPrisonerOfColony)
        {
            return true;
        }

        HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(__instance);
        if (comp != null && BelkoBoundaryUtility.TryEnforceMapEdgeAntiEscape(__instance, comp, forceAtExit: true))
        {
            return false;
        }

        return true;
    }
}
