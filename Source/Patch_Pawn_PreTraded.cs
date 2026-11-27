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

/// Patch 5: Detects selling an active Belko contract prisoner to a trader.
[HarmonyPatch]
internal static class Patch_Pawn_PreTraded
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(Pawn),
            nameof(Pawn.PreTraded),
            new[] { typeof(TradeAction), typeof(Pawn), typeof(ITrader) });
    }

    private static void Postfix(Pawn __instance, TradeAction action)
    {
        if (action != TradeAction.PlayerSells || __instance == null)
        {
            return;
        }

        if (ContractUtility.TryGetActiveContract(__instance, out QuestPart_BelkoPrisonerContract contract) &&
            !contract.IsPrisonerReturned(__instance))
        {
            contract.NotifyExplicitViolation(
                __instance,
                $"Contract prisoner {__instance.LabelShort} was sold.");
        }
    }
}
