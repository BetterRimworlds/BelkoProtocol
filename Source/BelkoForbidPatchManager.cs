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

/// Dynamically installs and removes the two hot-path ForbidUtility postfixes so that
/// when no armed Belko-implanted prisoners exist on any map, ForbidUtility.InAllowedArea
/// and ForbidUtility.CaresAboutForbidden run at 100% native vanilla speed with zero
/// Harmony wrapper overhead.
internal static class BelkoForbidPatchManager
{
    private const string HarmonyId = "BetterRimworlds.BelkoProtocol.ForbidUtility";

    private static Harmony forbidHarmony;
    private static MethodBase inAllowedAreaMethod;
    private static MethodBase caresAboutForbiddenMethod;
    private static bool isPatched;

    internal static void EnsurePatched()
    {
        if (isPatched)
        {
            return;
        }

        forbidHarmony ??= new Harmony(HarmonyId);

        bool anyPatched = false;

        try
        {
            inAllowedAreaMethod ??= AccessTools.Method(
                typeof(ForbidUtility),
                nameof(ForbidUtility.InAllowedArea),
                new[] { typeof(IntVec3), typeof(Pawn) });
            MethodInfo postfix = AccessTools.Method(
                typeof(Patch_ForbidUtility_InAllowedArea),
                nameof(Patch_ForbidUtility_InAllowedArea.Postfix));

            if (inAllowedAreaMethod != null && postfix != null)
            {
                forbidHarmony.Patch(inAllowedAreaMethod, postfix: new HarmonyMethod(postfix));
                anyPatched = true;
            }
        }
        catch (System.Exception ex)
        {
            Log.Error($"[BelkoProtocol] On-demand Harmony patch failed on Patch_ForbidUtility_InAllowedArea: {ex}");
        }

        try
        {
            caresAboutForbiddenMethod ??= AccessTools.Method(
                typeof(ForbidUtility),
                nameof(ForbidUtility.CaresAboutForbidden),
                new[] { typeof(Pawn), typeof(bool), typeof(bool) });
            MethodInfo postfix = AccessTools.Method(
                typeof(Patch_ForbidUtility_CaresAboutForbidden),
                nameof(Patch_ForbidUtility_CaresAboutForbidden.Postfix));

            if (caresAboutForbiddenMethod != null && postfix != null)
            {
                forbidHarmony.Patch(caresAboutForbiddenMethod, postfix: new HarmonyMethod(postfix));
                anyPatched = true;
            }
        }
        catch (System.Exception ex)
        {
            Log.Error($"[BelkoProtocol] On-demand Harmony patch failed on Patch_ForbidUtility_CaresAboutForbidden: {ex}");
        }

        isPatched = anyPatched;
    }

    internal static void EnsureUnpatched()
    {
        if (!isPatched || forbidHarmony == null)
        {
            return;
        }

        try
        {
            if (inAllowedAreaMethod != null)
            {
                forbidHarmony.Unpatch(inAllowedAreaMethod, HarmonyPatchType.Postfix, HarmonyId);
            }
        }
        catch (System.Exception ex)
        {
            Log.Error($"[BelkoProtocol] On-demand Harmony unpatch failed on Patch_ForbidUtility_InAllowedArea: {ex}");
        }

        try
        {
            if (caresAboutForbiddenMethod != null)
            {
                forbidHarmony.Unpatch(caresAboutForbiddenMethod, HarmonyPatchType.Postfix, HarmonyId);
            }
        }
        catch (System.Exception ex)
        {
            Log.Error($"[BelkoProtocol] On-demand Harmony unpatch failed on Patch_ForbidUtility_CaresAboutForbidden: {ex}");
        }

        isPatched = false;
    }

    internal static void SyncPatchState()
    {
        if (HasAnyArmedPrisonerOnAnyMap())
        {
            EnsurePatched();
        }
        else
        {
            EnsureUnpatched();
        }
    }

    private static bool HasAnyArmedPrisonerOnAnyMap()
    {
        var maps = Find.Maps;
        if (maps == null)
        {
            return false;
        }

        for (int m = 0; m < maps.Count; m++)
        {
            var prisoners = maps[m]?.mapPawns?.PrisonersOfColonySpawned;
            if (prisoners == null)
            {
                continue;
            }

            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn p = prisoners[i];
                if (p != null && !p.Dead && BelkoImplantUtility.IsArmed(p))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
