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

/// Phase II Patch 2: Integrates Area_BelkoPrisoners into RimWorld's native ForbidUtility.InAllowedArea
/// for armed implanted prisoners so food, rest, joy, hauling, cleaning, pollution cleanup,
/// and storage selection automatically respect the Prisoner Area.
/// Managed on-demand by <see cref="BelkoForbidPatchManager"/>.
internal static class Patch_ForbidUtility_InAllowedArea
{
    internal static void Postfix(IntVec3 c, Pawn forPawn, ref bool __result)
    {
        if (forPawn == null || forPawn.guest == null || !forPawn.guest.IsPrisoner || !forPawn.Spawned)
        {
            return;
        }

        if (BelkoForbidFastCache.TryGetEligible(forPawn, out Area_Allowed area) &&
            area != null &&
            area.TrueCount > 0)
        {
            __result = c.InBounds(forPawn.Map) && area[c];
        }
    }
}
