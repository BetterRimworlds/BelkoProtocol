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

/// Phase II Patch 3: Ensures ForbidUtility.CaresAboutForbidden returns true for armed
/// implanted prisoners so vanilla job/path/cell checks actually consult InAllowedArea.
/// Managed on-demand by <see cref="BelkoForbidPatchManager"/>.
internal static class Patch_ForbidUtility_CaresAboutForbidden
{
    internal static void Postfix(Pawn pawn, ref bool __result)
    {
        if (__result || pawn == null || pawn.guest == null || !pawn.guest.IsPrisoner || !pawn.Spawned)
        {
            return;
        }

        if (BelkoForbidFastCache.TryGetEligible(pawn, out _))
        {
            __result = true;
        }
    }
}
