/*
 * This file is part of BelkoProtocol, a Better Rimworlds Project.
 *
 * Copyright © 2026 Theodore R. Smith
 * Author: Theodore R. Smith <hopeseekr@gmail.com>
 *   GPG Fingerprint: D8EA 6E4D 5952 159D 7759  2BB4 EEB6 CE72 F441 EC41
 *   https://github.com/BetterRimworlds/BelkoProtocol/
 *
 * This file is licensed under the CC BY-ND License.
 */

using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace BetterRimworlds.BelkoProtocol;

[HarmonyPatch(typeof(JobDriver), nameof(JobDriver.Cleanup))]
internal static class LaborMoodPatch
{
    private static void Postfix(JobDriver __instance, JobCondition condition)
    {
        if (condition != JobCondition.Succeeded)
        {
            return;
        }

        Pawn pawn = __instance.pawn;
        WorkGiverDef giver = __instance.job?.workGiverDef;
        if (giver == null || pawn?.IsPrisonerOfColony != true || pawn.Map?.IsPlayerHome != true)
        {
            return;
        }

        MemoryThoughtHandler memories = pawn.needs?.mood?.thoughts?.memories;
        if (memories == null)
        {
            return;
        }

        bool pollutionCleanup = LaborUtility.IsWorkGiverInCategory(giver, BelkoLaborCategory.PollutionCleanup);
        if (pollutionCleanup ||
            LaborUtility.IsWorkGiverInCategory(giver, BelkoLaborCategory.Cleaning) ||
            LaborUtility.IsWorkGiverInCategory(giver, BelkoLaborCategory.Hauling))
        {
            memories.TryGainMemory(BelkoDefOf.BRW_BelkoReducedSentenceHardLabor);
        }

        if (pollutionCleanup && pawn.story?.traits?.HasTrait(TraitDefOf.Psychopath) != true)
        {
            memories.TryGainMemory(BelkoDefOf.BRW_BelkoCleanedPollution);
        }
    }
}
