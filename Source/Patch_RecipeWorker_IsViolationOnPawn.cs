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
 * BELKO PROTOCOL HARMONY PATCHES — SCOPE & COMPATIBILITY NOTES
 * =============================================================================
 * All patches below are applied per-type inside try/catch in BelkoProtocol.cs.
 * Every patch is strictly scoped to active Belko contract prisoners, Belko
 * quests, or Belko civilian extraction escorts. Vanilla behavior for unrelated
 * prisoners, quests, and factions is completely preserved.
 * =============================================================================
 */

using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace BetterRimworlds.BelkoProtocol;

/// Patch 1: Authorizes Biotech hemogen extraction on active Belko contract prisoners
/// so routine nonfatal extraction never triggers faction goodwill penalties or surgery
/// violations. Unrelated prisoners and vanilla hospitality quests are unaffected.
[HarmonyPatch]
internal static class Patch_RecipeWorker_IsViolationOnPawn
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(RecipeWorker),
            nameof(RecipeWorker.IsViolationOnPawn),
            new[] { typeof(Pawn), typeof(BodyPartRecord), typeof(Faction) });
    }

    private static void Postfix(RecipeWorker __instance, Pawn pawn, ref bool __result)
    {
        if (!__result || pawn == null)
        {
            return;
        }

        if (BiotechIntegration.IsAuthorizedHemogenExtraction(__instance, pawn))
        {
            __result = false;
        }
    }
}
