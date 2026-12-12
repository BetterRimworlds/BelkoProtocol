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

/// Zero-allocation, per-tick 1-slot cache for ForbidUtility hot-path postfixes.
/// Avoids repeated hediff, comp, prison-break, and MapComponent scans when RimWorld
/// queries InAllowedArea/CaresAboutForbidden thousands of times per tick for the same prisoner.
internal static class BelkoForbidFastCache
{
    [System.ThreadStatic]
    private static int cachedPawnId;

    [System.ThreadStatic]
    private static int cachedTick;

    [System.ThreadStatic]
    private static Map cachedMap;

    [System.ThreadStatic]
    private static bool cachedIsEligible;

    [System.ThreadStatic]
    private static Area_Allowed cachedArea;

    internal static bool TryGetEligible(Pawn pawn, out Area_Allowed area)
    {
        int tick = Find.TickManager?.TicksGame ?? -1;
        int pawnId = pawn.thingIDNumber;
        Map map = pawn.Map;

        if (tick >= 0 &&
            pawnId == cachedPawnId &&
            tick == cachedTick &&
            ReferenceEquals(map, cachedMap))
        {
            area = cachedArea;
            return cachedIsEligible;
        }

        bool eligible = pawn.IsPrisonerOfColony &&
                        BelkoImplantUtility.IsArmed(pawn) &&
                        !PrisonBreakUtility.IsPrisonBreaking(pawn);
        area = eligible ? BelkoBoundaryUtility.GetPrisonerArea(map) : null;

        cachedPawnId = pawnId;
        cachedTick = tick;
        cachedMap = map;
        cachedIsEligible = eligible;
        cachedArea = area;
        return eligible;
    }
}
