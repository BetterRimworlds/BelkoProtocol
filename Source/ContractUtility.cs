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

using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Stable public utility API for Belko Protocol Phase I and future Phase II integration.
public static class ContractUtility
{
    public const int MinOfferIntervalDays = 60;
    public const int MaxOfferIntervalDays = 180;
    public const int MinContractDurationDays = 15;
    public const int MaxContractDurationDays = 60;
    public const float MortalityAllowanceFraction = 0.10f;

    public static readonly IntRange[] PrisonerTiers =
    {
        new IntRange(1, 5),
        new IntRange(6, 10),
        new IntRange(11, 25),
        new IntRange(26, 50)
    };

    // =========================================================================
    // Stable Public API (Phase I & Phase II)
    // =========================================================================

    /// Returns true if the pawn is a currently tracked prisoner of an active Belko contract.
    public static bool IsContractPrisoner(Pawn pawn)
    {
        if (pawn == null)
        {
            return false;
        }

        return TryGetActiveContract(pawn, out _);
    }

    /// Returns true if any Belko penal colony contract is currently active across the player's faction.
    public static bool HasActiveContract()
    {
        return GetActiveContract() != null;
    }

    /// Gets the currently active Belko contract across the player's faction, if any.
    public static QuestPart_BelkoPrisonerContract GetActiveContract()
    {
        if (Current.Game == null)
        {
            return null;
        }

        GameComponent_BelkoContractScheduler scheduler =
            Current.Game.GetComponent<GameComponent_BelkoContractScheduler>();
        if (scheduler != null)
        {
            QuestPart_BelkoPrisonerContract fromScheduler = scheduler.GetActiveContractPart();
            if (fromScheduler != null)
            {
                return fromScheduler;
            }
        }

        // Fallback scan of active quests in case the scheduler reference is being reconciled.
        QuestManager qm = Find.QuestManager;
        if (qm == null)
        {
            return null;
        }

        List<Quest> quests = qm.QuestsListForReading;
        for (int i = 0; i < quests.Count; i++)
        {
            Quest q = quests[i];
            if (q == null || q.State != QuestState.Ongoing)
            {
                continue;
            }

            QuestPart_BelkoPrisonerContract part = GetContractPart(q);
            if (part != null && part.IsActiveContractState)
            {
                return part;
            }
        }

        return null;
    }

    /// Attempts to find the active Belko contract that owns the given prisoner.
    public static bool TryGetActiveContract(
        Pawn pawn,
        out QuestPart_BelkoPrisonerContract contract)
    {
        contract = null;
        if (pawn == null)
        {
            return false;
        }

        QuestPart_BelkoPrisonerContract active = GetActiveContract();
        if (active != null && active.IsTrackedPrisoner(pawn))
        {
            contract = active;
            return true;
        }

        return false;
    }

    public static QuestPart_BelkoPrisonerContract GetContractPart(Quest quest)
    {
        if (quest == null)
        {
            return null;
        }

        List<QuestPart> parts = quest.PartsListForReading;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] is QuestPart_BelkoPrisonerContract contractPart)
            {
                return contractPart;
            }
        }

        return null;
    }

    // =========================================================================
    // Sponsor & Map Selection
    // =========================================================================

    /// Returns true if the given map is a valid player home map capable of receiving prisoners.
    public static bool IsEligibleReceivingMap(Map map)
    {
        return map != null && map.IsPlayerHome && !map.IsPocketMap;
    }

    /// Returns a valid player home map capable of receiving prisoners, or null.
    /// Prefers the currently focused map when it is an eligible player home map.
    public static Map FindEligibleReceivingMap()
    {
        Map current = Find.CurrentMap;
        if (IsEligibleReceivingMap(current))
        {
            return current;
        }

        List<Map> maps = Find.Maps;
        if (maps == null || maps.Count == 0)
        {
            return null;
        }

        List<Map> candidates = new List<Map>();
        for (int i = 0; i < maps.Count; i++)
        {
            Map map = maps[i];
            if (IsEligibleReceivingMap(map))
            {
                candidates.Add(map);
            }
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates.RandomElement();
    }

    /// Selects an eligible allied sponsoring settlement (civilian or Imperial when Royalty is active).
    public static bool TryFindEligibleSponsor(
        out Faction sponsorFaction,
        out Settlement sponsorSettlement,
        out bool isImperial)
    {
        sponsorFaction = null;
        sponsorSettlement = null;
        isImperial = false;

        List<Settlement> worldSettlements = Find.WorldObjects?.Settlements;
        if (worldSettlements == null || worldSettlements.Count == 0)
        {
            return false;
        }

        List<Settlement> civilianSettlements = new List<Settlement>();
        List<Settlement> imperialSettlements = new List<Settlement>();

        Faction empire = RoyaltyIntegration.GetAlliedEmpireFaction();

        for (int i = 0; i < worldSettlements.Count; i++)
        {
            Settlement s = worldSettlements[i];
            if (s == null || s.Destroyed || s.Faction == null)
            {
                continue;
            }

            Faction f = s.Faction;
            if (!IsEligibleSponsorFaction(f))
            {
                continue;
            }

            if (empire != null && f == empire)
            {
                imperialSettlements.Add(s);
            }
            else
            {
                civilianSettlements.Add(s);
            }
        }

        bool canImperial = empire != null && (imperialSettlements.Count > 0 || !empire.defeated);
        bool canCivilian = civilianSettlements.Count > 0;

        if (!canImperial && !canCivilian)
        {
            return false;
        }

        // When both allied Empire and allied civilian settlements exist, give Empire a distinct
        // but balanced chance (~35%) so players experience both civilian and Imperial contracts.
        bool pickImperial;
        if (canImperial && canCivilian)
        {
            pickImperial = Rand.Chance(0.35f);
        }
        else
        {
            pickImperial = canImperial;
        }

        if (pickImperial)
        {
            isImperial = true;
            sponsorFaction = empire;
            sponsorSettlement = imperialSettlements.Count > 0
                ? imperialSettlements.RandomElement()
                : null;
            return true;
        }

        sponsorSettlement = civilianSettlements.RandomElement();
        sponsorFaction = sponsorSettlement.Faction;
        isImperial = false;
        return true;
    }

    public static bool IsEligibleSponsorFaction(Faction faction)
    {
        if (faction == null || faction.IsPlayer || faction.defeated || faction.Hidden)
        {
            return false;
        }

        if (faction.def == null || !faction.def.humanlikeFaction || faction.def.permanentEnemy)
        {
            return false;
        }

        if (faction.PlayerRelationKind != FactionRelationKind.Ally)
        {
            return false;
        }

        return true;
    }

    // =========================================================================
    // Tier Scaling, Mortality & Difficulty
    // =========================================================================

    /// Selects one of the four prisoner population tiers (0..3), scaling probabilities with
    /// colony threat points so larger contracts become more likely for established colonies
    /// without hard DLC, wealth, or title gates.
    public static int SelectContractTier(float threatPoints)
    {
        float w0 = 1.0f;
        float w1 = threatPoints >= 400f ? 1.0f : 0.45f;
        float w2 = threatPoints >= 1000f ? 1.0f : (threatPoints >= 600f ? 0.40f : 0.12f);
        float w3 = threatPoints >= 2200f ? 0.90f : (threatPoints >= 1300f ? 0.35f : 0.05f);

        // Established colonies shift weight toward larger contracts while keeping all tiers possible.
        if (threatPoints >= 3000f)
        {
            w0 = 0.35f;
            w1 = 0.70f;
            w2 = 1.15f;
            w3 = 1.15f;
        }

        float total = w0 + w1 + w2 + w3;
        float roll = Rand.Range(0f, total);
        if (roll < w0) return 0;
        roll -= w0;
        if (roll < w1) return 1;
        roll -= w1;
        if (roll < w2) return 2;
        return 3;
    }

    public static int CalculatePermittedDeaths(int actualPrisonerCount)
    {
        if (actualPrisonerCount <= 0)
        {
            return 0;
        }

        return Mathf.FloorToInt(actualPrisonerCount * MortalityAllowanceFraction);
    }

    /// Determines whether pirate liberation raids are permitted under the current storyteller
    /// difficulty settings. Disabled on Peaceful and Community Builder (and equivalent Custom settings).
    public static bool AreLiberationRaidsAllowed()
    {
        Storyteller storyteller = Find.Storyteller;
        if (storyteller == null)
        {
            return false;
        }

        Difficulty diff = storyteller.difficulty;
        DifficultyDef diffDef = storyteller.difficultyDef;

        if (diff == null)
        {
            return false;
        }

        if (!diff.allowBigThreats || !diff.allowViolentQuests)
        {
            return false;
        }

        // Explicitly suppress Peaceful and Community Builder ("Easy").
        if (diffDef != null)
        {
            if (string.Equals(diffDef.defName, "Peaceful", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(diffDef.defName, "Easy", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        // Community Builder has threatScale = 0.30; Adventure Story has threatScale = 0.60.
        // Suppress Custom settings with effective threatScale at or below Community Builder.
        if (diff.threatScale <= 0.35f)
        {
            return false;
        }

        return true;
    }

    /// Finds an eligible hostile pirate faction for liberation raids, or null if none exists.
    public static Faction FindEligiblePirateFaction()
    {
        FactionManager fm = Find.FactionManager;
        if (fm == null)
        {
            return null;
        }

        List<Faction> pirateMatches = new List<Faction>();
        List<Faction> fallbackHostileHumanlike = new List<Faction>();

        foreach (Faction f in fm.AllFactionsListForReading)
        {
            if (f == null || f.IsPlayer || f.defeated || f.Hidden || f.def == null)
            {
                continue;
            }

            if (!f.def.humanlikeFaction || !f.HostileTo(Faction.OfPlayer))
            {
                continue;
            }

            // Never use friendly/ally or non-hostile settlements as liberation raiders.
            if (f.PlayerRelationKind != FactionRelationKind.Hostile)
            {
                continue;
            }

            bool isPirate =
                f.def == FactionDefOf.Pirate ||
                (f.def.defName != null && f.def.defName.IndexOf("Pirate", StringComparison.OrdinalIgnoreCase) >= 0);

            if (isPirate)
            {
                pirateMatches.Add(f);
            }
            else if (f.def.permanentEnemy && f.def.techLevel >= TechLevel.Industrial)
            {
                fallbackHostileHumanlike.Add(f);
            }
        }

        if (pirateMatches.Count > 0)
        {
            return pirateMatches.RandomElement();
        }

        if (fallbackHostileHumanlike.Count > 0)
        {
            return fallbackHostileHumanlike.RandomElement();
        }

        return null;
    }

    /// Returns true if the given prisoner interaction mode is prohibited for active Belko contract prisoners.
    public static bool IsProhibitedInteractionMode(PrisonerInteractionModeDef mode)
    {
        if (mode == null)
        {
            return false;
        }

        if (mode == PrisonerInteractionModeDefOf.AttemptRecruit ||
            mode == PrisonerInteractionModeDefOf.Release ||
            mode == PrisonerInteractionModeDefOf.Execution)
        {
            return true;
        }

        // Ideology's Enslave mode (resolved safely by defName so Core alone works without Ideology).
        if (string.Equals(mode.defName, "Enslave", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    public static void DebugLog(string message)
    {
        if (BelkoProtocol.Settings != null && BelkoProtocol.Settings.debugMode)
        {
            Log.Message($"[BelkoProtocol] {message}");
        }
    }
}
