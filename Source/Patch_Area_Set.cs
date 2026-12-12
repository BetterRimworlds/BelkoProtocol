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

/// Phase II Patch 8b: Detects cell removals on the map's Prisoner Area (plain vanilla Area_Allowed)
/// so shrinking warnings and Section 17 attribution work without storing a custom Area subclass
/// in RimWorld's AreaManager.
[HarmonyPatch]
internal static class Patch_Area_Set
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(Area_Allowed),
            "Set",
            new[] { typeof(IntVec3), typeof(bool) });
    }

    private static void Prefix(Area __instance, IntVec3 c, bool val, out bool __state)
    {
        __state = !val &&
                  __instance is Area_Allowed &&
                  __instance.Map != null &&
                  c.InBounds(__instance.Map) &&
                  __instance[c];
    }

    private static void Postfix(Area __instance, IntVec3 c, bool val, bool __state)
    {
        if (!__state || val || __instance.Map == null)
        {
            return;
        }

        MapComponent_BelkoPrisonerManager mgr =
            __instance.Map.GetComponent<MapComponent_BelkoPrisonerManager>();
        if (mgr != null && ReferenceEquals(mgr.PrisonerArea, __instance))
        {
            mgr.NotifyPrisonerAreaCellChanged(c, false);
        }
    }
}
