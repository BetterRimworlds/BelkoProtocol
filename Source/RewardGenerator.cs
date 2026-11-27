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
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Generates conservative, persisted contractual compensation choices for Belko penal colony quests.
/// Benchmark: Hosting up to 25 prisoners for 30 days ≈ 1 Archotech Arm (or 5 Honor for Imperial).
/// Always calculated from advertised maximum population and contract duration, never actual count.
public static class RewardGenerator
{
    public const float ReferencePrisoners = 25f;
    public const float ReferenceDays = 30f;
    public const float ReferenceWorkload = ReferencePrisoners * ReferenceDays;
    public const float MinRewardBudget = 350f;
    private const float FallbackArchotechArmMarketValue = 2800f;

    // Explicit allowlists for Imperial material rewards (Section 16.6).
    private static readonly string[] AllowedArchotechDefNames =
    {
        "ArchotechArm",
        "ArchotechEye",
        "ArchotechLeg"
    };

    private static readonly string[] AllowedBionicDefNames =
    {
        "BionicArm",
        "BionicEye",
        "BionicLeg",
        "BionicSpine",
        "BionicHeart",
        "BionicStomach",
        "BionicEar",
        "BionicJaw",
        "BionicTongue"
    };

    public static float GetReferenceArchotechArmMarketValue()
    {
        ThingDef archotechArm = DefDatabase<ThingDef>.GetNamedSilentFail("ArchotechArm");
        if (archotechArm != null && archotechArm.BaseMarketValue > 0f)
        {
            return archotechArm.BaseMarketValue;
        }

        return FallbackArchotechArmMarketValue;
    }

    public static float CalculateWorkloadRatio(int advertisedMaximum, int durationDays)
    {
        float workload = Mathf.Max(1f, advertisedMaximum * (float)durationDays);
        return workload / ReferenceWorkload;
    }

    public static float CalculateRewardBudget(int advertisedMaximum, int durationDays)
    {
        float ratio = CalculateWorkloadRatio(advertisedMaximum, durationDays);
        float raw = GetReferenceArchotechArmMarketValue() * Mathf.Pow(ratio, 0.75f);
        return Mathf.Max(MinRewardBudget, raw);
    }

    public static int CalculateImperialHonor(int advertisedMaximum, int durationDays)
    {
        float ratio = CalculateWorkloadRatio(advertisedMaximum, durationDays);
        return Mathf.Clamp(Mathf.RoundToInt(5f * Mathf.Pow(ratio, 0.75f)), 1, 15);
    }

    /// Builds and attaches a persisted QuestPart_Choice to the quest, wired to rewardSignal.
    public static QuestPart_Choice AttachRewardsToQuest(
        Quest quest,
        Map receivingMap,
        Faction sponsorFaction,
        bool isImperial,
        int advertisedMaximum,
        int durationDays,
        string rewardSignal)
    {
        float rewardBudget = CalculateRewardBudget(advertisedMaximum, durationDays);
        QuestPart_Choice choicePart = new QuestPart_Choice
        {
            inSignalChoiceUsed = rewardSignal
        };

        if (isImperial && RoyaltyIntegration.IsRoyaltyActive && sponsorFaction != null)
        {
            BuildImperialChoices(
                quest,
                choicePart,
                receivingMap,
                sponsorFaction,
                advertisedMaximum,
                durationDays,
                rewardBudget,
                rewardSignal);
        }
        else
        {
            BuildCivilianChoices(
                quest,
                choicePart,
                receivingMap,
                sponsorFaction,
                rewardBudget,
                rewardSignal);
        }

        quest.AddPart(choicePart);
        return choicePart;
    }

    // =========================================================================
    // Imperial Rewards (Honor, Bionics, Archotech, Gold, Uranium, Luciferium ONLY)
    // =========================================================================

    private static void BuildImperialChoices(
        Quest quest,
        QuestPart_Choice choicePart,
        Map receivingMap,
        Faction empireFaction,
        int advertisedMaximum,
        int durationDays,
        float rewardBudget,
        string rewardSignal)
    {
        // Option 1 (ALWAYS first): Honor, standalone, vanilla recipient selection.
        int honorAmount = CalculateImperialHonor(advertisedMaximum, durationDays);
        QuestPart_Choice.Choice honorChoice = new QuestPart_Choice.Choice();
        Reward_RoyalFavor favorReward = new Reward_RoyalFavor
        {
            faction = empireFaction,
            amount = honorAmount
        };
        QuestPart_GiveRoyalFavor favorPart = new QuestPart_GiveRoyalFavor
        {
            faction = empireFaction,
            amount = honorAmount,
            inSignal = rewardSignal,
            giveToAccepter = true
        };
        quest.AddPart(favorPart);
        honorChoice.rewards.Add(favorReward);
        honorChoice.questParts.Add(favorPart);
        choicePart.choices.Add(honorChoice);

        // Option 2: Archotech / Bionic body part(s) fitting the budget (whole implants only).
        List<Thing> implantThings = BuildImperialImplantBundle(rewardBudget);
        if (implantThings.Count > 0)
        {
            AddItemRewardChoice(quest, choicePart, receivingMap, implantThings, rewardSignal);
        }

        // Option 3: Strategic Imperial resource bundle (Gold, Uranium, or Luciferium ONLY).
        List<Thing> resourceThings = BuildImperialResourceBundle(rewardBudget);
        if (resourceThings.Count > 0)
        {
            AddItemRewardChoice(quest, choicePart, receivingMap, resourceThings, rewardSignal);
        }

        // Guarantee at least 2 choices if implants weren't affordable for tiny budgets.
        if (choicePart.choices.Count < 3)
        {
            List<Thing> altResourceThings = BuildImperialResourceBundle(rewardBudget, preferAlternative: true);
            if (altResourceThings.Count > 0)
            {
                AddItemRewardChoice(quest, choicePart, receivingMap, altResourceThings, rewardSignal);
            }
        }
    }

    private static List<Thing> BuildImperialImplantBundle(float rewardBudget)
    {
        List<ThingDef> archotechDefs = GetAllowedArchotechDefs();
        List<ThingDef> bionicDefs = GetAllowedBionicDefs();

        List<ThingDef> allImplants = new List<ThingDef>();
        allImplants.AddRange(archotechDefs);
        allImplants.AddRange(bionicDefs);

        if (allImplants.Count == 0)
        {
            return new List<Thing>();
        }

        // If the budget is too small for even the cheapest bionic (with reasonable tolerance),
        // skip generating an overpriced implant option.
        float cheapest = allImplants.Min(d => d.BaseMarketValue);
        if (rewardBudget < cheapest * 0.72f)
        {
            return new List<Thing>();
        }

        List<Thing> chosen = new List<Thing>();
        float remaining = rewardBudget;

        // First pick: prefer an implant closest to the budget (e.g., ~2800 budget -> 1 Archotech part).
        ThingDef primary = PickBestFittingImplant(allImplants, remaining, allowOvershootFactor: 1.15f);
        if (primary == null)
        {
            return chosen;
        }

        chosen.Add(ThingMaker.MakeThing(primary));
        remaining -= primary.BaseMarketValue;

        // For larger budgets (e.g., Tier IV 50 prisoners for 60 days ≈ 2.83 archotech arms),
        // allow additional whole implants without exceeding budget tolerance.
        int safety = 0;
        while (remaining >= cheapest * 0.80f && chosen.Count < 4 && safety++ < 8)
        {
            ThingDef next = PickBestFittingImplant(allImplants, remaining, allowOvershootFactor: 1.08f);
            if (next == null)
            {
                break;
            }

            chosen.Add(ThingMaker.MakeThing(next));
            remaining -= next.BaseMarketValue;
        }

        return chosen;
    }

    private static ThingDef PickBestFittingImplant(
        List<ThingDef> candidates,
        float budget,
        float allowOvershootFactor)
    {
        float maxAllowed = budget * allowOvershootFactor;
        List<ThingDef> eligible = candidates
            .Where(d => d.BaseMarketValue > 0f && d.BaseMarketValue <= maxAllowed)
            .ToList();

        if (eligible.Count == 0)
        {
            return null;
        }

        // Prefer implants whose value is close to the budget (within 35% of the closest match)
        // so the reference 25-prisoner / 30-day contract picks 1 Archotech part rather than 1 Bionic ear.
        float bestDiff = eligible.Min(d => Mathf.Abs(d.BaseMarketValue - budget));
        float tolerance = Mathf.Max(250f, bestDiff * 1.4f);

        List<ThingDef> topPicks = eligible
            .Where(d => Mathf.Abs(d.BaseMarketValue - budget) <= tolerance)
            .ToList();

        return (topPicks.Count > 0 ? topPicks : eligible).RandomElement();
    }

    private static List<ThingDef> GetAllowedArchotechDefs()
    {
        HashSet<ThingDef> defs = new HashSet<ThingDef>();
        for (int i = 0; i < AllowedArchotechDefNames.Length; i++)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(AllowedArchotechDefNames[i]);
            if (td != null && td.BaseMarketValue > 0f)
            {
                defs.Add(td);
            }
        }

        ThingCategoryDef archotechCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("BodyPartsArchotech");
        if (archotechCat != null)
        {
            foreach (ThingDef td in archotechCat.DescendantThingDefs)
            {
                if (td != null && td.BaseMarketValue > 0f && !td.isUnfinishedThing && !td.IsCorpse)
                {
                    defs.Add(td);
                }
            }
        }

        return defs.ToList();
    }

    private static List<ThingDef> GetAllowedBionicDefs()
    {
        HashSet<ThingDef> defs = new HashSet<ThingDef>();
        for (int i = 0; i < AllowedBionicDefNames.Length; i++)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(AllowedBionicDefNames[i]);
            if (td != null && td.BaseMarketValue > 0f)
            {
                defs.Add(td);
            }
        }

        ThingCategoryDef bionicCat = DefDatabase<ThingCategoryDef>.GetNamedSilentFail("BodyPartsBionic");
        if (bionicCat != null)
        {
            foreach (ThingDef td in bionicCat.DescendantThingDefs)
            {
                if (td != null && td.BaseMarketValue > 0f && !td.isUnfinishedThing && !td.IsCorpse)
                {
                    defs.Add(td);
                }
            }
        }

        return defs.ToList();
    }

    private static List<Thing> BuildImperialResourceBundle(float rewardBudget, bool preferAlternative = false)
    {
        List<ThingDef> allowedMaterials = new List<ThingDef>();
        if (ThingDefOf.Gold != null) allowedMaterials.Add(ThingDefOf.Gold);
        if (ThingDefOf.Uranium != null) allowedMaterials.Add(ThingDefOf.Uranium);
        if (ThingDefOf.Luciferium != null) allowedMaterials.Add(ThingDefOf.Luciferium);

        if (allowedMaterials.Count == 0)
        {
            return new List<Thing>();
        }

        allowedMaterials.Shuffle();
        if (preferAlternative && allowedMaterials.Count > 1)
        {
            // Pick a single focused material stack to be distinct from a mixed bundle.
            return MakeResourceStacks(allowedMaterials[0], rewardBudget);
        }

        // Mix 1 or 2 permitted materials (Gold / Uranium / Luciferium) to match budget cleanly.
        if (allowedMaterials.Count >= 2 && Rand.Chance(0.55f))
        {
            float split = Rand.Range(0.45f, 0.65f);
            List<Thing> combined = new List<Thing>();
            combined.AddRange(MakeResourceStacks(allowedMaterials[0], rewardBudget * split));
            combined.AddRange(MakeResourceStacks(allowedMaterials[1], rewardBudget * (1f - split)));
            return combined;
        }

        return MakeResourceStacks(allowedMaterials[0], rewardBudget);
    }

    private static List<Thing> MakeResourceStacks(ThingDef def, float targetValue)
    {
        List<Thing> stacks = new List<Thing>();
        if (def == null || def.BaseMarketValue <= 0f || targetValue <= 0f)
        {
            return stacks;
        }

        int totalCount = Mathf.Max(1, Mathf.RoundToInt(targetValue / def.BaseMarketValue));
        int remaining = totalCount;
        while (remaining > 0)
        {
            int stackSize = Mathf.Min(remaining, def.stackLimit);
            Thing thing = ThingMaker.MakeThing(def);
            thing.stackCount = stackSize;
            stacks.Add(thing);
            remaining -= stackSize;
        }

        return stacks;
    }

    // =========================================================================
    // Civilian Rewards (Vanilla RewardsGenerator respecting conservative budget)
    // =========================================================================

    private static void BuildCivilianChoices(
        Quest quest,
        QuestPart_Choice choicePart,
        Map receivingMap,
        Faction sponsorFaction,
        float rewardBudget,
        string rewardSignal)
    {
        const int targetChoices = 3;

        for (int i = 0; i < targetChoices; i++)
        {
            bool generated = TryAddVanillaCivilianChoice(
                quest,
                choicePart,
                receivingMap,
                sponsorFaction,
                rewardBudget,
                rewardSignal);

            if (!generated)
            {
                List<Thing> fallback = BuildCivilianFallbackBundle(rewardBudget, i);
                if (fallback.Count > 0)
                {
                    AddItemRewardChoice(quest, choicePart, receivingMap, fallback, rewardSignal);
                }
            }
        }
    }

    private static bool TryAddVanillaCivilianChoice(
        Quest quest,
        QuestPart_Choice choicePart,
        Map receivingMap,
        Faction sponsorFaction,
        float rewardBudget,
        string rewardSignal)
    {
        try
        {
            RewardsGeneratorParams parms = new RewardsGeneratorParams
            {
                rewardValue = rewardBudget,
                giverFaction = sponsorFaction,
                allowRoyalFavor = false,
                allowGoodwill = false,
                allowDevelopmentPoints = false,
                allowXenogermReimplantation = false,
                thingRewardRequired = true,
                thingRewardItemsOnly = true
            };

            List<Reward> rewards = RewardsGenerator.Generate(parms);
            if (rewards == null || rewards.Count == 0)
            {
                return false;
            }

            List<Thing> generatedThings = new List<Thing>();
            for (int i = 0; i < rewards.Count; i++)
            {
                if (rewards[i] is Reward_Items rewardItems && rewardItems.items != null)
                {
                    for (int j = 0; j < rewardItems.items.Count; j++)
                    {
                        Thing t = rewardItems.items[j];
                        if (t != null && !t.Destroyed)
                        {
                            generatedThings.Add(t);
                        }
                    }
                }
            }

            if (generatedThings.Count == 0)
            {
                return false;
            }

            AddItemRewardChoice(quest, choicePart, receivingMap, generatedThings, rewardSignal);
            return true;
        }
        catch (Exception ex)
        {
            ContractUtility.DebugLog($"Vanilla civilian reward generation fallback triggered: {ex.Message}");
            return false;
        }
    }

    private static List<Thing> BuildCivilianFallbackBundle(float rewardBudget, int variantIndex)
    {
        switch (variantIndex % 3)
        {
            case 0:
                return MakeResourceStacks(ThingDefOf.Silver, rewardBudget);
            case 1:
                ThingDef med = ThingDefOf.MedicineIndustrial ?? ThingDefOf.Silver;
                return MakeResourceStacks(med, rewardBudget);
            default:
                ThingDef comp = ThingDefOf.ComponentIndustrial ?? ThingDefOf.Silver;
                return MakeResourceStacks(comp, rewardBudget);
        }
    }

    private static void AddItemRewardChoice(
        Quest quest,
        QuestPart_Choice choicePart,
        Map receivingMap,
        List<Thing> things,
        string rewardSignal)
    {
        QuestPart_Choice.Choice choice = new QuestPart_Choice.Choice();

        Reward_Items rewardItems = new Reward_Items();
        rewardItems.items.AddRange(things);
        choice.rewards.Add(rewardItems);

        QuestPart_DropPods dropPods = new QuestPart_DropPods
        {
            inSignal = rewardSignal,
            mapParent = receivingMap?.Parent,
            useTradeDropSpot = true,
            canRetargetAnyMap = true,
            sendStandardLetter = true,
            Things = things
        };

        quest.AddPart(dropPods);
        choice.questParts.Add(dropPods);
        choicePart.choices.Add(choice);
    }
}
