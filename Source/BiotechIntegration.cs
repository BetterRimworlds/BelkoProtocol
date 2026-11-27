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

using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Optional Biotech DLC integration. Safe to call when Biotech is not installed or enabled.
public static class BiotechIntegration
{
    public static bool IsBiotechActive => ModsConfig.BiotechActive;

    public static bool IsAuthorizedHemogenExtraction(RecipeWorker recipeWorker, Pawn pawn)
    {
        if (!IsBiotechActive || recipeWorker == null || pawn == null)
        {
            return false;
        }

        if (recipeWorker is RimWorld.Recipe_ExtractHemogen)
        {
            return ContractUtility.IsContractPrisoner(pawn);
        }

        return false;
    }
}
