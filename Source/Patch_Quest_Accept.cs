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

/// Patch 6: Enforces global faction-wide contract exclusivity when accepting a Belko quest.
[HarmonyPatch]
internal static class Patch_Quest_Accept
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(Quest),
            nameof(Quest.Accept),
            new[] { typeof(Pawn) });
    }

    private static bool Prefix(Quest __instance)
    {
        if (__instance == null)
        {
            return true;
        }

        if (ContractUtility.GetContractPart(__instance) == null)
        {
            return true;
        }

        GameComponent_BelkoContractScheduler scheduler =
            Current.Game?.GetComponent<GameComponent_BelkoContractScheduler>();
        if (scheduler != null && !scheduler.CanAcceptContract(__instance))
        {
            Messages.Message(
                "Belko_AlreadyActiveContract".Translate(),
                MessageTypeDefOf.RejectInput,
                historical: false);
            return false;
        }

        return true;
    }
}
