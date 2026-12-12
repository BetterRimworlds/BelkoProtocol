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

using System.Collections.Generic;
using RimWorld;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Central eligibility utility and strictly curated WorkGiver whitelist for Belko prisoner labor.
/// Preserves genuine prisoner status and never grants combat, hunting, medical, wardening,
/// turret, or prisoner-release WorkGivers.
public static class LaborUtility
{
    private static bool workGiversInitialized;
    private static Dictionary<BelkoLaborCategory, List<WorkGiverDef>> workGiversByCategory;

    public static readonly BelkoLaborCategory[] AllCategories =
    {
        BelkoLaborCategory.PollutionCleanup,
        BelkoLaborCategory.Cleaning,
        BelkoLaborCategory.Hauling,
        BelkoLaborCategory.Growing,
        BelkoLaborCategory.PlantCutting,
        BelkoLaborCategory.BasicLabor
    };

    public static bool IsEnabled(Pawn pawn)
    {
        if (pawn == null || !pawn.Spawned || pawn.Map == null)
        {
            return false;
        }

        if (BelkoProtocol.Settings != null && !BelkoProtocol.Settings.prisonerLaborEnabled)
        {
            return false;
        }

        MapComponent_BelkoPrisonerManager mgr = pawn.Map.GetComponent<MapComponent_BelkoPrisonerManager>();
        return mgr != null && mgr.GetOrCreateLaborSettings(pawn).laborEnabled;
    }

    /// Central eligibility check for Belko prisoner labor (Section 12.7 & 19.3).
    /// Ensures prisoner status, armed implant, labor enabled, physical capacity,
    /// no mental break/prison break, no medical rest/tending conflict, and no transport suspension.
    public static bool CanPerformBelkoLabor(Pawn pawn, out string reason)
    {
        reason = null;
        if (pawn == null ||
            !pawn.Spawned ||
            pawn.Map == null ||
            !pawn.Map.IsPlayerHome ||
            !pawn.IsPrisonerOfColony ||
            pawn.Dead)
        {
            reason = "not a living colony prisoner on a home map";
            return false;
        }

        if (pawn.Downed || pawn.InMentalState || PrisonBreakUtility.IsPrisonBreaking(pawn))
        {
            reason = "downed, in a mental state, or prison-breaking";
            return false;
        }

        if (!BelkoImplantUtility.IsArmed(pawn) || TransportUtility.IsTransportSuspended(pawn))
        {
            reason = "implant not armed or transport suspended";
            return false;
        }

        if (!IsEnabled(pawn))
        {
            reason = "labor disabled";
            return false;
        }

        if (!MeetsLaborHealthThresholds(pawn, out reason))
        {
            return false;
        }

        // Medical care & urgent rest always take precedence over prisoner labor (Section 12.5 & 13).
        if (HealthAIUtility.ShouldSeekMedicalRest(pawn) ||
            HealthAIUtility.ShouldSeekMedicalRestUrgent(pawn))
        {
            reason = "medical rest or treatment needed";
            return false;
        }

        // Do not starve or work to exhaustion.
        if (pawn.needs?.food != null && pawn.needs.food.CurLevelPercentage < 0.25f)
        {
            reason = "food below 25%";
            return false;
        }

        if (pawn.needs?.rest != null && pawn.needs.rest.CurLevelPercentage < 0.20f)
        {
            reason = "rest below 20%";
            return false;
        }

        // Must have a valid Prisoner Area on the map and currently be inside it.
        if (!BelkoBoundaryUtility.IsInAuthorizedArea(pawn))
        {
            reason = "outside Prisoner Area or area missing";
            return false;
        }

        return true;
    }

    internal static bool MeetsLaborHealthThresholds(Pawn pawn, out string reason)
    {
        PawnCapacitiesHandler capacities = pawn.health?.capacities;
        if (capacities == null)
        {
            reason = "missing health capacities";
            return false;
        }

        if (capacities.GetLevel(PawnCapacityDefOf.Moving) <= 0.50f)
        {
            reason = "Moving at or below 50%";
            return false;
        }

        if (capacities.GetLevel(PawnCapacityDefOf.Manipulation) <= 0.70f)
        {
            reason = "Manipulation at or below 70%";
            return false;
        }

        Hediff toxicBuildup = pawn.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
        if (toxicBuildup?.Severity > 0.50f)
        {
            reason = "toxic buildup above 50%";
            return false;
        }

        reason = null;
        return true;
    }

    internal static bool IsLaborWorkGiver(WorkGiverDef giver)
    {
        if (giver == null)
        {
            return false;
        }

        EnsureWorkGiversInitialized();
        foreach (List<WorkGiverDef> givers in workGiversByCategory.Values)
        {
            if (givers.Contains(giver))
            {
                return true;
            }
        }

        return false;
    }

    public static List<WorkGiverDef> GetWorkGiversForCategory(BelkoLaborCategory category)
    {
        EnsureWorkGiversInitialized();

        if (category == BelkoLaborCategory.PollutionCleanup &&
            BelkoProtocol.Settings != null &&
            !BelkoProtocol.Settings.pollutionCleanupLaborEnabled)
        {
            return null;
        }

        return workGiversByCategory.TryGetValue(category, out List<WorkGiverDef> list) ? list : null;
    }

    internal static bool IsWorkGiverInCategory(WorkGiverDef giver, BelkoLaborCategory category)
    {
        EnsureWorkGiversInitialized();
        return workGiversByCategory.TryGetValue(category, out List<WorkGiverDef> list) && list.Contains(giver);
    }

    private static void EnsureWorkGiversInitialized()
    {
        if (workGiversInitialized)
        {
            return;
        }

        workGiversInitialized = true;
        workGiversByCategory = new Dictionary<BelkoLaborCategory, List<WorkGiverDef>>();

        // 1. Pollution cleanup (Biotech optional; PoluxKeeper automatically hooks WorkGiver_ClearPollution)
        AddWorkGivers(BelkoLaborCategory.PollutionCleanup,
            "CleanClearPollution");

        // 2. Cleaning
        AddWorkGivers(BelkoLaborCategory.Cleaning,
            "CleanFilth",
            "CleanClearSnow");

        // 3. Hauling (includes Biotech wastepack hauling & optional PoluxKeeper wastepack delivery)
        AddWorkGivers(BelkoLaborCategory.Hauling,
            "PoluxKeeper_DeliverWastepack",
            "EmptyWasteContainer",
            "HaulToWastepackAtomizer",
            "HaulGeneral",
            "HaulMerge");

        // 4. Growing (includes optional PoluxKeeper Polux tree harvesting)
        AddWorkGivers(BelkoLaborCategory.Growing,
            "PoluxKeeper_HarvestTrees",
            "GrowerHarvest",
            "GrowerSow");

        // 5. Plant cutting
        AddWorkGivers(BelkoLaborCategory.PlantCutting,
            "PlantsCut");

        // 6. Basic low-risk labor (strictly excludes BasicReleasePrisoner, ExtractSkull, combat, etc.)
        AddWorkGivers(BelkoLaborCategory.BasicLabor,
            "Flick",
            "Open");
    }

    private static void AddWorkGivers(BelkoLaborCategory category, params string[] defNames)
    {
        List<WorkGiverDef> list = new List<WorkGiverDef>();
        for (int i = 0; i < defNames.Length; i++)
        {
            WorkGiverDef def = DefDatabase<WorkGiverDef>.GetNamedSilentFail(defNames[i]);
            if (def != null && def.Worker is WorkGiver_Scanner)
            {
                list.Add(def);
            }
        }

        workGiversByCategory[category] = list;
    }
}
