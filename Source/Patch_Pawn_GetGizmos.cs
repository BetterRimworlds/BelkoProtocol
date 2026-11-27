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

/// Patch 7: Adds a "Hand over prisoners" gizmo on allied civilian extraction escort pawns
/// during active non-Imperial contract retrieval.
[HarmonyPatch]
internal static class Patch_Pawn_GetGizmos
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(typeof(Pawn), nameof(Pawn.GetGizmos));
    }

    private static IEnumerable<Gizmo> Postfix(IEnumerable<Gizmo> __result, Pawn __instance)
    {
        foreach (Gizmo g in __result)
        {
            yield return g;
        }

        if (__instance == null || !__instance.Spawned || __instance.Dead)
        {
            yield break;
        }

        Lord lord = __instance.GetLord();
        if (lord?.LordJob is not LordJob_BelkoCivilianExtraction extractionJob)
        {
            yield break;
        }

        QuestPart_BelkoPrisonerContract contract = ContractUtility.GetActiveContract();
        if (contract == null ||
            contract.Phase != BelkoContractPhase.Retrieving ||
            contract.IsImperial)
        {
            yield break;
        }

        yield return new Command_Action
        {
            defaultLabel = "Belko_Gizmo_TransferPrisonersLabel".Translate(),
            defaultDesc = "Belko_Gizmo_TransferPrisonersDesc".Translate(extractionJob.sponsorName ?? contract.sponsorDisplayName),
            icon = TexCommand.GatherSpotActive,
            action = () =>
            {
                int transferred = contract.HandOverAllReadyPrisonersOnMap(__instance.Map);
                if (transferred == 0)
                {
                    Messages.Message(
                        "No surviving contract prisoners are currently in custody on this map.",
                        MessageTypeDefOf.RejectInput,
                        historical: false);
                }
            }
        };
    }
}
