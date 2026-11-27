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

/// Patch 3: Displays prohibited prisoner interaction modes as disabled in the Prisoner UI tab
/// for active Belko contract prisoners to prevent accidental contract violations.
[HarmonyPatch]
internal static class Patch_ITab_Pawn_Visitor_DrawExclusiveInteractionRow
{
    private static readonly PropertyInfo SelPawnProp =
        AccessTools.Property(typeof(ITab), "SelPawn");

    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(ITab_Pawn_Visitor),
            "DrawExclusiveInteractionRow",
            new[] { typeof(Rect).MakeByRefType(), typeof(PrisonerInteractionModeDef) });
    }

    private static bool Prefix(ITab_Pawn_Visitor __instance, ref Rect rect, PrisonerInteractionModeDef mode)
    {
        if (mode == null || !ContractUtility.IsProhibitedInteractionMode(mode))
        {
            return true;
        }

        Pawn pawn = SelPawnProp?.GetValue(__instance) as Pawn;
        if (pawn == null || !ContractUtility.IsContractPrisoner(pawn))
        {
            return true;
        }

        float xMin = rect.xMin;
        Color prevColor = GUI.color;
        GUI.color = ColoredText.SubtleGrayColor;
        Widgets.RadioButtonLabeled(rect, mode.LabelCap, chosen: false, disabled: true);
        GUI.color = prevColor;

        if (Mouse.IsOver(rect))
        {
            TooltipHandler.TipRegion(rect, "Belko_InteractionModeProhibited".Translate());
        }

        rect.y += 28f;
        rect.xMin = xMin;
        return false;
    }
}
