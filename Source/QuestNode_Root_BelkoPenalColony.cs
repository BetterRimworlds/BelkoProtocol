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
using System.Text;
using RimWorld;
using RimWorld.Planet;
using RimWorld.QuestGen;
using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Root QuestNode for generating a Belko Protocol penal colony incarceration contract.
/// Generates and persists all contract parameters, prisoners, raid schedule, and reward
/// choices once at quest creation.
public class QuestNode_Root_BelkoPenalColony : QuestNode
{
    protected override bool TestRunInt(Slate slate)
    {
        if (ContractUtility.HasActiveContract())
        {
            return false;
        }

        Map map = ContractUtility.FindEligibleReceivingMap();
        if (map == null)
        {
            return false;
        }

        return ContractUtility.TryFindEligibleSponsor(out _, out _, out _);
    }

    protected override void RunInt()
    {
        Quest quest = QuestGen.quest;
        Slate slate = QuestGen.slate;

        Map map = slate.Get<Map>("map") ?? ContractUtility.FindEligibleReceivingMap();
        if (map == null)
        {
            return;
        }

        if (!ContractUtility.TryFindEligibleSponsor(
                out Faction sponsorFaction,
                out Settlement sponsorSettlement,
                out bool isImperial))
        {
            return;
        }

        float threatPoints = StorytellerUtility.DefaultThreatPointsNow(map);
        int tierIndex = ContractUtility.SelectContractTier(threatPoints);
        IntRange populationRange = ContractUtility.PrisonerTiers[tierIndex];

        int actualPrisonerCount = populationRange.RandomInRange;
        int advertisedMax = populationRange.max;
        int durationDays = Rand.RangeInclusive(
            ContractUtility.MinContractDurationDays,
            ContractUtility.MaxContractDurationDays);
        int permittedDeaths = ContractUtility.CalculatePermittedDeaths(actualPrisonerCount);

        // Generate all prisoners once and persist them safely in WorldPawns until delivery.
        List<Pawn> prisoners = PrisonerGenerator.GeneratePrisoners(
            actualPrisonerCount,
            sponsorFaction,
            out int hardenedCount,
            out List<Pawn> hardenedPrisoners);

        if (prisoners.Count == 0)
        {
            return;
        }

        actualPrisonerCount = prisoners.Count;
        permittedDeaths = ContractUtility.CalculatePermittedDeaths(actualPrisonerCount);

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null && Find.WorldPawns != null && !Find.WorldPawns.Contains(p))
            {
                Find.WorldPawns.PassToWorld(p, PawnDiscardDecideMode.KeepForever);
            }
        }

        // Generate and persist liberation raid schedule (spread across the sentence window).
        List<float> raidFractions = GenerateRaidScheduleFractions();

        string sponsorDisplayName = sponsorSettlement != null && !sponsorSettlement.Name.NullOrEmpty()
            ? sponsorSettlement.Name
            : (sponsorFaction?.Name ?? "an allied settlement");

        string prisonerTag = $"BelkoContract_{quest.id}_Prisoner";
        string deliveryShuttleTag = $"BelkoContract_{quest.id}_DeliveryShuttle";
        string retrievalShuttleTag = $"BelkoContract_{quest.id}_RetrievalShuttle";
        string rewardSignal = $"Quest{quest.id}.BelkoContractReward";

        // Attach persisted reward choices calculated strictly from advertisedMax & durationDays.
        RewardGenerator.AttachRewardsToQuest(
            quest,
            map,
            sponsorFaction,
            isImperial,
            advertisedMax,
            durationDays,
            rewardSignal);

        // Build and attach the main contract QuestPart.
        QuestPart_BelkoPrisonerContract contractPart = new QuestPart_BelkoPrisonerContract
        {
            inSignalEnable = quest.InitiateSignal,
            phase = BelkoContractPhase.PendingAcceptance,
            sponsorFaction = sponsorFaction,
            sponsorSettlement = sponsorSettlement,
            sponsorDisplayName = sponsorDisplayName,
            isImperial = isImperial,
            receivingMapParent = map.Parent,
            tierIndex = tierIndex,
            advertisedMaxPrisoners = advertisedMax,
            actualPrisonerCount = actualPrisonerCount,
            hardenedCriminalCount = hardenedCount,
            durationDays = durationDays,
            permittedDeaths = permittedDeaths,
            prisoners = prisoners,
            hardenedPrisoners = hardenedPrisoners,
            plannedRaidFractions = raidFractions,
            prisonerQuestTag = prisonerTag,
            deliveryShuttleTag = deliveryShuttleTag,
            retrievalShuttleTag = retrievalShuttleTag,
            rewardSignal = rewardSignal
        };

        quest.AddPart(contractPart);

        // Challenge rating (1..3) reflects population tier without inflating reward budgets.
        quest.challengeRating = tierIndex <= 0 ? 1 : (tierIndex <= 2 ? 2 : 3);

        // Populate procedural title and pre-acceptance description (never disclosing actual count).
        string title = GenerateQuestTitle(isImperial, sponsorDisplayName);
        string description = BuildPreAcceptanceDescription(
            isImperial,
            sponsorDisplayName,
            advertisedMax,
            durationDays);

        slate.Set("resolvedQuestName", title);
        slate.Set("resolvedQuestDescription", description);
        slate.Set("belkoQuestTitle", title);
        slate.Set("belkoQuestDescription", description);

        ContractUtility.DebugLog(
            $"Generated Belko contract quest {quest.id}: sponsor={sponsorDisplayName}, imperial={isImperial}, " +
            $"tier={tierIndex + 1}, max={advertisedMax}, actual={actualPrisonerCount}, hardened={hardenedCount}, " +
            $"days={durationDays}, permittedDeaths={permittedDeaths}, plannedRaids={raidFractions.Count}");
    }

    private static List<float> GenerateRaidScheduleFractions()
    {
        List<float> fractions = new List<float>();
        int raidCount = BelkoProtocol.Settings != null
            ? BelkoProtocol.Settings.RollLiberationRaidCount()
            : 0;

        if (raidCount <= 0)
        {
            return fractions;
        }

        // Spread multiple raids evenly across [0.15, 0.85] of the sentence with randomized jitter.
        float spanStart = 0.15f;
        float spanEnd = 0.85f;
        float segment = (spanEnd - spanStart) / raidCount;

        for (int i = 0; i < raidCount; i++)
        {
            float segStart = spanStart + i * segment;
            float segEnd = segStart + segment;
            float margin = segment * 0.15f;
            float frac = Rand.Range(segStart + margin, segEnd - margin);
            fractions.Add(Mathf.Clamp(frac, 0.12f, 0.88f));
        }

        fractions.Sort();
        return fractions;
    }

    private static string GenerateQuestTitle(bool isImperial, string settlementName)
    {
        if (isImperial)
        {
            string[] imperialTitles =
            {
                "Imperial Penal Colony",
                "Imperial Correctional Charter",
                "Prisoners of the Empire",
                "The Emperor's Prisoners",
                "An Imperial Incarceration Contract",
                "The Imperial Ministry of Corrections"
            };
            return imperialTitles.RandomElement();
        }

        string[] civilianTitles =
        {
            "Prisoner Hosting Contract",
            "The Overcrowded Prison",
            "A Temporary Penal Colony",
            "The Outsourced Prisoners",
            "A Sentence Away From Home",
            $"{settlementName}'s Prisoners"
        };
        return civilianTitles.RandomElement();
    }

    private static string BuildPreAcceptanceDescription(
        bool isImperial,
        string settlementName,
        int advertisedMax,
        int durationDays)
    {
        StringBuilder sb = new StringBuilder();

        sb.AppendLine($"Host up to {advertisedMax} prisoners for {durationDays} days.");
        sb.AppendLine();

        if (isImperial)
        {
            sb.AppendLine(
                $"By decree of the Imperial Ministry of Corrections, your settlement has been selected as a candidate " +
                $"for the temporary incarceration of up to {advertisedMax} Imperial prisoners.");
            sb.AppendLine();
            sb.AppendLine(
                $"The incarceration contract shall remain in effect for {durationDays} days once delivery is complete. " +
                $"Your colony will be responsible for their accommodation, nutrition, medical treatment, and security until the conclusion of their sentences.");
            sb.AppendLine();
            sb.AppendLine(
                "The Empire recognizes the inherent dangers of incarceration on frontier worlds and will tolerate mortality " +
                "not exceeding 10% of the actual delivered population (rounded down). Deliberate executions, fatal organ harvesting, " +
                "recruitment, enslavement, sale, premature release, or permanent escape will immediately void the contract.");
        }
        else
        {
            sb.AppendLine(
                $"The municipal authorities of {settlementName} are experiencing severe overcrowding in their correctional facilities. " +
                $"They are seeking an allied settlement willing to incarcerate up to {advertisedMax} prisoners for {durationDays} days.");
            sb.AppendLine();
            sb.AppendLine(
                "Your colony will be responsible for their accommodation, nutrition, medical treatment, and security until the conclusion of their sentences.");
            sb.AppendLine();
            sb.AppendLine(
                $"{settlementName} recognizes the dangers of frontier incarceration and will tolerate mortality not exceeding 10% " +
                "of the actual delivered population (rounded down). Deliberate executions, fatal organ harvesting, recruitment, " +
                "enslavement, sale, premature release, or permanent escape will immediately void the contract.");
        }

        if (ContractUtility.AreLiberationRaidsAllowed())
        {
            sb.AppendLine();
            sb.AppendLine("Pirate forces may attempt to raid your colony and liberate the prisoners during their incarceration.");
        }

        if (BiotechIntegration.IsBiotechActive)
        {
            sb.AppendLine();
            sb.AppendLine("Routine, nonfatal hemogen extraction is explicitly authorized under this contract.");
        }

        sb.AppendLine();
        if (isImperial)
        {
            sb.Append(
                "Upon expiration of the contract, the Empire will dispatch transport shuttles to retrieve all surviving prisoners. " +
                "Your selected compensation will be awarded once all required surviving prisoners have been returned.");
        }
        else
        {
            sb.Append(
                $"Upon expiration of the contract, {settlementName} will dispatch an extraction escort to retrieve all surviving prisoners. " +
                "Your selected compensation will be awarded once all required surviving prisoners have been returned.");
        }

        return sb.ToString();
    }
}
