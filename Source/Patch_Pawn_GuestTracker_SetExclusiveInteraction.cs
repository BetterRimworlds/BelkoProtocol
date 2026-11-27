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

/// Patch 2: Prevents setting prohibited exclusive prisoner interaction modes
/// (Recruit, Enslave, Release, Execution) on active Belko contract prisoners.
[HarmonyPatch]
internal static class Patch_Pawn_GuestTracker_SetExclusiveInteraction
{
    private static readonly FieldInfo PawnField =
        AccessTools.Field(typeof(Pawn_GuestTracker), "pawn");

    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(Pawn_GuestTracker),
            nameof(Pawn_GuestTracker.SetExclusiveInteraction),
            new[] { typeof(PrisonerInteractionModeDef) });
    }

    private static bool Prefix(Pawn_GuestTracker __instance, PrisonerInteractionModeDef def)
    {
        if (def == null || !ContractUtility.IsProhibitedInteractionMode(def))
        {
            return true;
        }

        Pawn pawn = PawnField?.GetValue(__instance) as Pawn;
        if (pawn == null || !ContractUtility.IsContractPrisoner(pawn))
        {
            return true;
        }

        Messages.Message(
            "Belko_InteractionModeProhibited".Translate(),
            pawn,
            MessageTypeDefOf.RejectInput,
            historical: false);
        return false;
    }
}
