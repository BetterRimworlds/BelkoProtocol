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
using System.Linq;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using UnityEngine;
using Verse;
using Verse.AI.Group;

namespace BetterRimworlds.BelkoProtocol;

/// Core persistent state machine for a Belko penal colony incarceration contract.
/// Manages prisoner delivery, custody tracking, mortality tolerance, violation detection,
/// scheduled pirate liberation raids, prisoner retrieval, and one-time reward dispatch.
public class QuestPart_BelkoPrisonerContract : QuestPartActivable
{
    public const int RetrievalWaitDays = 3;
    private const int CivilianDeliveryBatchSize = 12;
    private const int DeliveryBatchDelayTicks = 180;
    private const int ContractFailureGoodwillPenalty = -15;
    private const int CivilianEscortRespawnDelayTicks = 6 * GenDate.TicksPerHour;
    private const int MaxCivilianEscortReplacements = 3;
    private const int MinReplacementRetrievalWindowTicks = GenDate.TicksPerDay;

    public BelkoContractPhase phase = BelkoContractPhase.PendingAcceptance;

    // Sponsor & receiving colony
    public Faction sponsorFaction;
    public Settlement sponsorSettlement;
    public string sponsorDisplayName;
    public bool isImperial;
    public MapParent receivingMapParent;

    // Immutable contract parameters (persisted at quest creation)
    public int tierIndex;
    public int advertisedMaxPrisoners;
    public int actualPrisonerCount;
    public int hardenedCriminalCount;
    public int durationDays;
    public int permittedDeaths;

    // Timing
    public int arrivalTick = -1;
    public int expirationTick = -1;
    public int retrievalStartTick = -1;
    public int retrievalDeadlineTick = -1;

    // Tracked prisoners
    public List<Pawn> prisoners = new List<Pawn>();
    public List<Pawn> hardenedPrisoners = new List<Pawn>();
    public List<Pawn> deliveredPrisoners = new List<Pawn>();
    public List<Pawn> deadPrisoners = new List<Pawn>();
    public List<Pawn> returnedPrisoners = new List<Pawn>();

    // Mortality & violation tracking
    public int recordedDeaths;
    public string violationReason;

    // Liberation raid schedule (persisted at quest creation)
    public List<float> plannedRaidFractions = new List<float>();
    public List<int> scheduledRaidTicks = new List<int>();
    public int executedRaidCount;

    // Signals & tags
    public string prisonerQuestTag;
    public string deliveryShuttleTag;
    public string retrievalShuttleTag;
    public string rewardSignal;

    // Delivery & retrieval transport state
    private int nextDeliveryIndex;
    private int nextDeliveryBatchTick = -1;
    private List<TransportShip> deliveryShuttles = new List<TransportShip>();
    private List<TransportShip> retrievalShuttles = new List<TransportShip>();
    private int lastCivilianEscortDispatchTick = -1;
    private int nextCivilianEscortRetryTick = -1;
    private int civilianEscortReplacementCount;

    // One-time reward guard
    public bool rewardGranted;

    public BelkoContractPhase Phase => phase;
    public bool IsImperial => isImperial;

    public bool IsActiveContractState =>
        phase == BelkoContractPhase.AwaitingDelivery ||
        phase == BelkoContractPhase.Delivering ||
        phase == BelkoContractPhase.Incarcerating ||
        phase == BelkoContractPhase.Retrieving;

    public Map ReceivingMap
    {
        get
        {
            if (receivingMapParent != null && receivingMapParent.HasMap)
            {
                return receivingMapParent.Map;
            }

            return ContractUtility.FindEligibleReceivingMap() ?? Find.AnyPlayerHomeMap;
        }
    }

    public override IEnumerable<Faction> InvolvedFactions
    {
        get
        {
            foreach (Faction f in base.InvolvedFactions)
            {
                yield return f;
            }

            if (sponsorFaction != null)
            {
                yield return sponsorFaction;
            }
        }
    }

    public override IEnumerable<GlobalTargetInfo> QuestLookTargets
    {
        get
        {
            foreach (GlobalTargetInfo t in base.QuestLookTargets)
            {
                yield return t;
            }

            if (sponsorSettlement != null && !sponsorSettlement.Destroyed)
            {
                yield return sponsorSettlement;
            }

            if (receivingMapParent != null && receivingMapParent.HasMap)
            {
                yield return receivingMapParent;
            }
        }
    }

    public override bool QuestPartReserves(Pawn p)
    {
        return p != null && prisoners != null && prisoners.Contains(p);
    }

    public override bool QuestPartReserves(Faction f)
    {
        return f != null && f == sponsorFaction;
    }

    public override bool QuestPartReserves(TransportShip ship)
    {
        if (ship == null) return false;
        if (deliveryShuttles != null && deliveryShuttles.Contains(ship)) return true;
        if (retrievalShuttles != null && retrievalShuttles.Contains(ship)) return true;
        return false;
    }

    public bool IsTrackedPrisoner(Pawn pawn)
    {
        if (pawn == null || prisoners == null || !IsActiveContractState)
        {
            return false;
        }

        if (returnedPrisoners != null && returnedPrisoners.Contains(pawn))
        {
            return false;
        }

        return prisoners.Contains(pawn);
    }

    public bool IsPrisonerReturned(Pawn pawn)
    {
        return pawn != null && returnedPrisoners != null && returnedPrisoners.Contains(pawn);
    }

    public List<Pawn> GetLivingPrisonersOnMap(Map map)
    {
        List<Pawn> result = new List<Pawn>();
        if (map == null || prisoners == null)
        {
            return result;
        }

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null &&
                !p.Dead &&
                !p.Destroyed &&
                p.Spawned &&
                p.Map == map &&
                !IsPrisonerReturned(p))
            {
                result.Add(p);
            }
        }

        return result;
    }

    public List<Pawn> GetSurvivingUnreturnedPrisoners()
    {
        List<Pawn> result = new List<Pawn>();
        if (prisoners == null)
        {
            return result;
        }

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null &&
                !p.Dead &&
                !p.Destroyed &&
                !returnedPrisoners.Contains(p))
            {
                result.Add(p);
            }
        }

        return result;
    }

    public bool AllSurvivingPrisonersReturned()
    {
        return GetSurvivingUnreturnedPrisoners().Count == 0;
    }

    // =========================================================================
    // Active Quest Description (Section 19: Post-Delivery Live Summary)
    // =========================================================================

    public override string DescriptionPart
    {
        get
        {
            if (phase == BelkoContractPhase.PendingAcceptance)
            {
                return null;
            }

            StringBuilder sb = new StringBuilder();

            if (phase == BelkoContractPhase.AwaitingDelivery || phase == BelkoContractPhase.Delivering)
            {
                sb.AppendLine($"Contract status: Prisoner delivery in progress ({deliveredPrisoners.Count} arrived).");
                sb.AppendLine($"Sentence duration: {durationDays} days (begins upon final arrival).");
                return sb.ToString().TrimEnd();
            }

            int totalDelivered = actualPrisonerCount;
            int returnedCount = returnedPrisoners.Count;
            int survivingRemaining = GetSurvivingUnreturnedPrisoners().Count;
            int requiredSurvivors = Mathf.Max(0, totalDelivered - permittedDeaths);

            sb.AppendLine($"Delivered prisoners: {totalDelivered}");
            sb.AppendLine($"Remaining prisoners in custody: {survivingRemaining}");
            sb.AppendLine($"Prisoner deaths: {recordedDeaths} / {permittedDeaths} permitted");
            sb.AppendLine($"Required surviving prisoners: {requiredSurvivors}");

            if (phase == BelkoContractPhase.Incarcerating && expirationTick > 0)
            {
                int ticksLeft = Mathf.Max(0, expirationTick - Find.TickManager.TicksGame);
                sb.AppendLine($"Remaining sentence: {ticksLeft.ToStringTicksToPeriod()}");
                sb.AppendLine("Retrieval status: Pending sentence completion.");
            }
            else if (phase == BelkoContractPhase.Retrieving)
            {
                int ticksLeft = Mathf.Max(0, retrievalDeadlineTick - Find.TickManager.TicksGame);
                sb.AppendLine($"Retrieval status: In progress ({returnedCount} / {returnedCount + survivingRemaining} returned).");
                sb.AppendLine($"Extraction window remaining: {ticksLeft.ToStringTicksToPeriod()}");
            }
            else if (phase == BelkoContractPhase.Completed)
            {
                sb.AppendLine($"Retrieval status: Completed ({returnedCount} surviving prisoners returned).");
            }
            else if (phase == BelkoContractPhase.Failed)
            {
                sb.AppendLine($"Contract status: Failed ({violationReason}).");
            }

            return sb.ToString().TrimEnd();
        }
    }

    // =========================================================================
    // Lifecycle: Enable (Acceptance) & Tick
    // =========================================================================

    protected override void Enable(SignalArgs receivedArgs)
    {
        base.Enable(receivedArgs);

        if (phase != BelkoContractPhase.PendingAcceptance)
        {
            return;
        }

        // Target the currently focused player home map at the moment the quest is initiated,
        // matching normal RimWorld quest behavior when multiple colonies exist.
        Map focusedMap = Find.CurrentMap;
        if (ContractUtility.IsEligibleReceivingMap(focusedMap) && focusedMap.Parent != null)
        {
            UpdateReceivingMapParent(focusedMap.Parent);
        }
        else if (receivingMapParent == null || !receivingMapParent.HasMap)
        {
            Map fallbackMap = ContractUtility.FindEligibleReceivingMap();
            if (fallbackMap?.Parent != null)
            {
                UpdateReceivingMapParent(fallbackMap.Parent);
            }
        }

        GameComponent_BelkoContractScheduler scheduler =
            Current.Game?.GetComponent<GameComponent_BelkoContractScheduler>();
        scheduler?.NotifyContractAccepted(quest);

        phase = BelkoContractPhase.Delivering;
        nextDeliveryIndex = 0;
        nextDeliveryBatchTick = Find.TickManager.TicksGame;

        PreparePrisonersForIncarceration();
        DispatchNextDeliveryBatch();
    }

    private void UpdateReceivingMapParent(MapParent newMapParent)
    {
        if (newMapParent == null || receivingMapParent == newMapParent)
        {
            return;
        }

        receivingMapParent = newMapParent;

        if (quest == null)
        {
            return;
        }

        List<QuestPart> parts = quest.PartsListForReading;
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i] is QuestPart_DropPods dropPods)
            {
                dropPods.mapParent = newMapParent;
            }
        }
    }

    private void PreparePrisonersForIncarceration()
    {
        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p == null || p.Dead || p.Destroyed)
            {
                continue;
            }

            // Guarantee genuine RimWorld prisoner status.
            p.guest?.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            if (p.guest != null)
            {
                p.guest.Recruitable = false;
                p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.MaintainOnly);
            }

            if (!prisonerQuestTag.NullOrEmpty())
            {
                QuestUtility.AddQuestTag(p, prisonerQuestTag);
            }

            // Guarantee sponsor-supplied Belko implant in transport-safe state prior to delivery.
            BelkoImplantUtility.EnsureContractImplant(p, startSuspended: true);
        }
    }

    public override void QuestPartTick()
    {
        base.QuestPartTick();

        int now = Find.TickManager.TicksGame;

        if (phase == BelkoContractPhase.Delivering)
        {
            if (nextDeliveryIndex < prisoners.Count && now >= nextDeliveryBatchTick)
            {
                DispatchNextDeliveryBatch();
            }

            if (now % 60 == 0)
            {
                CheckDeliveryCompletion();
            }

            return;
        }

        if (phase == BelkoContractPhase.Incarcerating)
        {
            if (now % 120 == 0)
            {
                VerifyScheduledLiberationRaids(now);

                if (expirationTick > 0 && now >= expirationTick)
                {
                    BeginRetrieval();
                }
            }

            return;
        }

        if (phase == BelkoContractPhase.Retrieving)
        {
            if (now % 120 == 0)
            {
                CheckRetrievalProgress(now);
            }
        }
    }

    // =========================================================================
    // Prisoner Delivery (Section 11)
    // =========================================================================

    private void DispatchNextDeliveryBatch()
    {
        Map map = ReceivingMap;
        if (map == null || nextDeliveryIndex >= prisoners.Count)
        {
            return;
        }

        bool useShuttles = isImperial && RoyaltyIntegration.CanUseRoyaltyShuttles();
        int batchSize = useShuttles
            ? RoyaltyIntegration.MaxPrisonersPerShuttle
            : CivilianDeliveryBatchSize;

        List<Pawn> batch = new List<Pawn>();
        while (nextDeliveryIndex < prisoners.Count && batch.Count < batchSize)
        {
            Pawn p = prisoners[nextDeliveryIndex++];
            if (p == null || p.Dead || p.Destroyed)
            {
                continue;
            }

            // Remove from WorldPawns before placing into transport so RimWorld doesn't duplicate them.
            if (Find.WorldPawns != null && Find.WorldPawns.Contains(p))
            {
                Find.WorldPawns.RemovePawn(p);
            }

            // Ensure genuine prisoner status right before transport.
            p.guest?.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
            if (p.guest != null)
            {
                p.guest.Recruitable = false;
                p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.MaintainOnly);
            }

            batch.Add(p);
        }

        if (batch.Count == 0)
        {
            return;
        }

        if (useShuttles)
        {
            TransportShip ship = RoyaltyIntegration.DispatchDeliveryShuttle(
                map,
                sponsorFaction,
                batch,
                deliveryShuttleTag);

            if (ship != null)
            {
                deliveryShuttles.Add(ship);
            }
            else
            {
                DropPrisonersByPods(map, batch);
            }
        }
        else
        {
            DropPrisonersByPods(map, batch);
        }

        if (nextDeliveryIndex < prisoners.Count)
        {
            nextDeliveryBatchTick = Find.TickManager.TicksGame + DeliveryBatchDelayTicks;
        }
    }

    private void DropPrisonersByPods(Map map, List<Pawn> batch)
    {
        IntVec3 dropSpot = DropCellFinder.TradeDropSpot(map);
        if (!dropSpot.IsValid)
        {
            dropSpot = CellFinder.RandomClosewalkCellNear(map.Center, map, 12);
        }

        DropPodUtility.DropThingsNear(
            dropSpot,
            map,
            batch.Cast<Thing>(),
            openDelay: 110,
            canInstaDropDuringInit: false,
            leaveSlag: false,
            canRoofPunch: true,
            forbid: false,
            allowFogged: true,
            faction: sponsorFaction);
    }

    private void CheckDeliveryCompletion()
    {
        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p == null)
            {
                continue;
            }

            if (p.Spawned && !deliveredPrisoners.Contains(p))
            {
                // Reinforce genuine prisoner status upon touchdown.
                if (!p.IsPrisonerOfColony && !p.Dead)
                {
                    p.guest?.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
                    if (p.guest != null)
                    {
                        p.guest.Recruitable = false;
                        p.guest.SetExclusiveInteraction(PrisonerInteractionModeDefOf.MaintainOnly);
                    }
                }

                deliveredPrisoners.Add(p);
            }
        }

        if (nextDeliveryIndex < prisoners.Count)
        {
            return;
        }

        // Wait until all non-dead prisoners have spawned out of pods/shuttles.
        bool allLanded = true;
        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null && !p.Dead && !p.Destroyed && !deliveredPrisoners.Contains(p))
            {
                allLanded = false;
                break;
            }
        }

        if (!allLanded)
        {
            return;
        }

        // Final delivery has arrived — start the immutable contractual sentence timer!
        phase = BelkoContractPhase.Incarcerating;
        arrivalTick = Find.TickManager.TicksGame;
        expirationTick = arrivalTick + durationDays * GenDate.TicksPerDay;
        actualPrisonerCount = deliveredPrisoners.Count;
        permittedDeaths = ContractUtility.CalculatePermittedDeaths(actualPrisonerCount);

        // Phase II: Ensure the receiving map has a valid Prisoner Area before implants arm.
        Map map = ReceivingMap;
        if (map != null && map.IsPlayerHome)
        {
            BelkoBoundaryUtility.GetOrCreatePrisonerArea(map);
        }

        // Convert persisted relative raid offsets into absolute ticks within the sentence window.
        scheduledRaidTicks.Clear();
        int totalTicks = durationDays * GenDate.TicksPerDay;
        for (int i = 0; i < plannedRaidFractions.Count; i++)
        {
            int tick = arrivalTick + Mathf.RoundToInt(totalTicks * Mathf.Clamp(plannedRaidFractions[i], 0.12f, 0.88f));
            scheduledRaidTicks.Add(tick);
        }
        scheduledRaidTicks.Sort();

        int requiredSurvivors = Mathf.Max(0, actualPrisonerCount - permittedDeaths);
        string sponsorLabel = isImperial
            ? "the Imperial Ministry of Corrections"
            : sponsorDisplayName;

        string arrivalLabel = isImperial
            ? "Imperial prisoners delivered"
            : $"Prisoners delivered from {sponsorDisplayName}";

        string arrivalText =
            $"All {actualPrisonerCount} contract prisoners from {sponsorLabel} have arrived at your settlement.\n\n" +
            $"Your {durationDays}-day incarceration sentence has officially begun.\n\n" +
            $"• Actual delivered population: {actualPrisonerCount}\n" +
            $"• Permitted mortality allowance (10%): {permittedDeaths}\n" +
            $"• Required surviving prisoners: {requiredSurvivors}\n\n" +
            $"Escort all prisoners — including any injured or unconscious inmates — to secure prison beds.";

        Pawn lookTarget = deliveredPrisoners.FirstOrDefault(p => p != null && p.Spawned);
        Find.LetterStack.ReceiveLetter(arrivalLabel, arrivalText, LetterDefOf.NeutralEvent, lookTarget, sponsorFaction);
    }

    // =========================================================================
    // Scheduled Pirate Liberation Raids (Section 15)
    // =========================================================================

    private void VerifyScheduledLiberationRaids(int now)
    {
        if (scheduledRaidTicks == null || executedRaidCount >= scheduledRaidTicks.Count)
        {
            return;
        }

        while (executedRaidCount < scheduledRaidTicks.Count && now >= scheduledRaidTicks[executedRaidCount])
        {
            executedRaidCount++;
            Map map = ReceivingMap;
            if (map != null)
            {
                LiberationRaid.TrySpawnLiberationRaid(map, this);
            }
        }
    }

    // =========================================================================
    // Mortality & Violation Detection (Sections 14 & 17)
    // =========================================================================

    public override void Notify_PawnKilled(Pawn pawn, DamageInfo? dinfo)
    {
        base.Notify_PawnKilled(pawn, dinfo);

        if (!IsActiveContractState || pawn == null || !prisoners.Contains(pawn))
        {
            return;
        }

        if (returnedPrisoners.Contains(pawn) || deadPrisoners.Contains(pawn))
        {
            return;
        }

        deadPrisoners.Add(pawn);

        // Distinguish deliberate executions and fatal organ harvesting from ordinary deaths.
        if (dinfo.HasValue)
        {
            DamageDef dmgDef = dinfo.Value.Def;
            if (dmgDef == DamageDefOf.ExecutionCut)
            {
                FailContract(
                    $"Contract prisoner {pawn.LabelShort} was deliberately executed.",
                    pawn);
                return;
            }

            if (dmgDef == DamageDefOf.SurgicalCut)
            {
                FailContract(
                    $"Contract prisoner {pawn.LabelShort} died from fatal organ harvesting or unauthorized surgery.",
                    pawn);
                return;
            }
        }

        recordedDeaths++;

        if (recordedDeaths > permittedDeaths)
        {
            FailContract(
                $"Prisoner mortality ({recordedDeaths}) exceeded the contractual allowance of {permittedDeaths} permitted deaths.",
                pawn);
            return;
        }

        Messages.Message(
            $"Contract prisoner {pawn.LabelShort} died ({recordedDeaths}/{permittedDeaths} permitted deaths).",
            pawn,
            MessageTypeDefOf.NeutralEvent);
    }

    public override void Notify_QuestSignalReceived(Signal signal)
    {
        base.Notify_QuestSignalReceived(signal);

        if (!IsActiveContractState || signal.tag.NullOrEmpty())
        {
            return;
        }

        // Check Imperial retrieval shuttle signals first.
        if (!retrievalShuttleTag.NullOrEmpty() && signal.tag.StartsWith(retrievalShuttleTag + "."))
        {
            HandleRetrievalShuttleSignal(signal);
            return;
        }

        // Check prisoner-specific signals.
        if (prisonerQuestTag.NullOrEmpty() || !signal.tag.StartsWith(prisonerQuestTag + "."))
        {
            return;
        }

        signal.args.TryGetArg("SUBJECT", out Pawn subject);
        if (subject == null || !prisoners.Contains(subject) || returnedPrisoners.Contains(subject))
        {
            return;
        }

        string suffix = signal.tag.Substring(prisonerQuestTag.Length + 1);
        switch (suffix)
        {
            case "Recruited":
                FailContract($"Contract prisoner {subject.LabelShort} was recruited.", subject);
                break;

            case "Enslaved":
                FailContract($"Contract prisoner {subject.LabelShort} was enslaved.", subject);
                break;

            case "RanWild":
                FailContract($"Contract prisoner {subject.LabelShort} ran wild and left custody.", subject);
                break;

            case "LeftBehind":
                FailContract($"Contract prisoner {subject.LabelShort} was abandoned.", subject);
                break;

            case "LeftMap":
                if (!IsPawnInsideRetrievalShuttle(subject))
                {
                    FailContract($"Contract prisoner {subject.LabelShort} permanently escaped custody.", subject);
                }
                break;

            case "ChangedFaction":
            case "ChangedHostFaction":
                if (phase != BelkoContractPhase.Retrieving &&
                    !subject.IsPrisonerOfColony &&
                    !subject.Dead &&
                    !IsPawnInsideRetrievalShuttle(subject))
                {
                    FailContract($"Contract prisoner {subject.LabelShort} was released, sold, or transferred without authorization.", subject);
                }
                break;
        }
    }

    /// Called by Harmony patch when a contract prisoner is explicitly released or sold.
    public void NotifyExplicitViolation(Pawn pawn, string reason)
    {
        if (!IsActiveContractState || pawn == null || returnedPrisoners.Contains(pawn))
        {
            return;
        }

        FailContract(reason, pawn);
    }

    private bool IsPawnInsideRetrievalShuttle(Pawn pawn)
    {
        if (pawn == null || retrievalShuttles == null)
        {
            return false;
        }

        for (int i = 0; i < retrievalShuttles.Count; i++)
        {
            TransportShip ship = retrievalShuttles[i];
            if (ship?.TransporterComp?.innerContainer != null &&
                ship.TransporterComp.innerContainer.Contains(pawn))
            {
                return true;
            }
        }

        return false;
    }

    // =========================================================================
    // Prisoner Retrieval & Completion (Section 18)
    // =========================================================================

    private void BeginRetrieval()
    {
        phase = BelkoContractPhase.Retrieving;
        retrievalStartTick = Find.TickManager.TicksGame;
        retrievalDeadlineTick = retrievalStartTick + RetrievalWaitDays * GenDate.TicksPerDay;

        // Phase II: Suspend geographical enforcement automatically for authorized retrieval.
        TransportUtility.SuspendForContractRetrieval(this);

        List<Pawn> surviving = GetSurvivingUnreturnedPrisoners();
        if (surviving.Count == 0)
        {
            CompleteContract();
            return;
        }

        Map map = ReceivingMap;
        if (map == null)
        {
            FailContract("No valid settlement map available for prisoner retrieval.", null);
            return;
        }

        int waitTicks = RetrievalWaitDays * GenDate.TicksPerDay;

        if (isImperial && RoyaltyIntegration.CanUseRoyaltyShuttles())
        {
            DispatchImperialRetrievalShuttles(map, surviving, waitTicks);
        }
        else
        {
            DispatchCivilianRetrievalEscort(map, surviving, waitTicks);
        }
    }

    private void DispatchImperialRetrievalShuttles(Map map, List<Pawn> surviving, int waitTicks)
    {
        retrievalShuttles.Clear();
        int index = 0;
        int shuttleCount = 0;

        while (index < surviving.Count)
        {
            List<Pawn> batch = new List<Pawn>();
            while (index < surviving.Count && batch.Count < RoyaltyIntegration.MaxPrisonersPerShuttle)
            {
                batch.Add(surviving[index++]);
            }

            TransportShip ship = RoyaltyIntegration.DispatchRetrievalShuttle(
                map,
                sponsorFaction,
                batch,
                waitTicks,
                retrievalShuttleTag);

            if (ship != null)
            {
                retrievalShuttles.Add(ship);
                shuttleCount++;
            }
        }

        if (shuttleCount == 0)
        {
            // Safety fallback to civilian escort if shuttle creation somehow failed.
            DispatchCivilianRetrievalEscort(map, surviving, waitTicks);
            return;
        }

        string label = shuttleCount == 1
            ? "Imperial retrieval shuttle arrived"
            : $"{shuttleCount} Imperial retrieval shuttles arrived";

        string text =
            $"The {durationDays}-day Imperial incarceration contract has concluded.\n\n" +
            $"{shuttleCount} Imperial transport {(shuttleCount == 1 ? "shuttle has" : "shuttles have")} been dispatched to retrieve all {surviving.Count} surviving prisoners.\n\n" +
            $"Colonists assigned to hauling will automatically carry the required prisoners aboard, including injured or unconscious inmates. All surviving prisoners must be loaded within {RetrievalWaitDays} days to complete the contract and receive your compensation.";

        Thing lookTarget = retrievalShuttles[0]?.shipThing;
        Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.PositiveEvent, lookTarget, sponsorFaction);
    }

    private bool DispatchCivilianRetrievalEscort(
        Map map,
        List<Pawn> surviving,
        int waitTicks,
        bool isReplacement = false)
    {
        if (!CivilianExtraction.TrySpawnExtractionEscort(
                map,
                sponsorFaction,
                sponsorDisplayName,
                waitTicks,
                out _,
                out List<Pawn> escortPawns))
        {
            ContractUtility.DebugLog("Could not spawn civilian extraction escort at map edge.");
            return false;
        }

        lastCivilianEscortDispatchTick = Find.TickManager.TicksGame;
        nextCivilianEscortRetryTick = -1;

        string waitPeriod = waitTicks.ToStringTicksToPeriod();
        string label = isReplacement
            ? $"Replacement extraction escort from {sponsorDisplayName} arrived"
            : $"Extraction escort from {sponsorDisplayName} arrived";

        string text = isReplacement
            ? $"The previous extraction escort from {sponsorDisplayName} was unable to complete prisoner retrieval.\n\n" +
              $"A replacement correctional escort has arrived to collect all {surviving.Count} remaining surviving prisoners. " +
              $"Your wardens will automatically transfer prisoners — including injured or unconscious inmates — to the escort, " +
              $"or you may select an escort guard and click \"Hand over prisoners\" to transfer all inmates in custody.\n\n" +
              $"The escort will wait for {waitPeriod} before departing."
            : $"The {durationDays}-day incarceration contract with {sponsorDisplayName} has concluded.\n\n" +
              $"An allied correctional escort has arrived to collect all {surviving.Count} surviving prisoners. " +
              $"Your wardens will automatically transfer prisoners — including injured or unconscious inmates — to the escort, " +
              $"or you may select an escort guard and click \"Hand over prisoners\" to transfer all inmates in custody.\n\n" +
              $"The escort will wait for {RetrievalWaitDays} days before departing.";

        Find.LetterStack.ReceiveLetter(
            label,
            text,
            LetterDefOf.PositiveEvent,
            escortPawns.FirstOrDefault(),
            sponsorFaction);

        return true;
    }

    private void HandleRetrievalShuttleSignal(Signal signal)
    {
        if (phase != BelkoContractPhase.Retrieving)
        {
            return;
        }

        string suffix = signal.tag.Substring(retrievalShuttleTag.Length + 1);
        if (suffix == "SentSatisfied" || suffix == "SentUnsatisfied")
        {
            // The vanilla launch signal supplies the actual passengers before
            // the ship transfers them to its departing skyfaller. Complete on
            // the next quest tick, outside that launch/signal processing.
            if (signal.args.TryGetArg("SENT", out List<Thing> sentThings) && sentThings != null)
            {
                for (int i = 0; i < sentThings.Count; i++)
                {
                    if (sentThings[i] is Pawn p && prisoners.Contains(p) && !returnedPrisoners.Contains(p))
                    {
                        returnedPrisoners.Add(p);
                    }
                }
            }
        }
        else if (suffix == "Destroyed" && !AllSurvivingPrisonersReturned())
        {
            FailContract("An Imperial prisoner retrieval shuttle was destroyed before completing extraction.", null);
        }
    }

    private void UpgradePrisonerQuestTag()
    {
        if (quest == null || prisonerQuestTag.NullOrEmpty())
        {
            return;
        }

        string scopedTag = $"Quest{quest.id}.BelkoPrisoner";
        if (prisonerQuestTag == scopedTag)
        {
            return;
        }

        foreach (Pawn p in prisoners)
        {
            if (p == null)
            {
                continue;
            }

            p.questTags?.Remove(prisonerQuestTag);
            QuestUtility.AddQuestTag(p, scopedTag);
        }

        prisonerQuestTag = scopedTag;
    }

    private void UpgradeRetrievalShuttleTag()
    {
        if (quest == null || retrievalShuttleTag.NullOrEmpty())
        {
            return;
        }

        string scopedTag = $"Quest{quest.id}.BelkoRetrievalShuttle";
        if (retrievalShuttleTag == scopedTag)
        {
            return;
        }

        // Non-global RimWorld signals only reach a quest if they start with
        // its Quest{id}. prefix. Retag already-landed shuttles before ticking.
        foreach (TransportShip ship in retrievalShuttles)
        {
            ship.questTags?.Remove(retrievalShuttleTag);
            QuestUtility.AddQuestTag(ship, scopedTag);
            if (ship.shipThing != null)
            {
                ship.shipThing.questTags?.Remove(retrievalShuttleTag);
                QuestUtility.AddQuestTag(ship.shipThing, scopedTag);
            }
        }

        retrievalShuttleTag = scopedTag;
    }

    /// Hands over a single surviving prisoner to the allied civilian extraction escort.
    public bool HandOverPrisonerToCivilianEscort(Pawn prisoner)
    {
        if (phase != BelkoContractPhase.Retrieving ||
            prisoner == null ||
            prisoner.Dead ||
            !prisoners.Contains(prisoner) ||
            returnedPrisoners.Contains(prisoner))
        {
            return false;
        }

        // Mark returned BEFORE despawning so LeftMap signal does not treat handover as an escape!
        deadPrisoners.Remove(prisoner);
        returnedPrisoners.Add(prisoner);

        if (prisoner.Spawned)
        {
            prisoner.DeSpawn(DestroyMode.Vanish);
        }

        if (Find.WorldPawns != null && !Find.WorldPawns.Contains(prisoner))
        {
            Find.WorldPawns.PassToWorld(prisoner, PawnDiscardDecideMode.Decide);
        }

        Messages.Message(
            "Belko_Message_PrisonerHandedOver".Translate(prisoner.LabelShort),
            MessageTypeDefOf.PositiveEvent);

        if (AllSurvivingPrisonersReturned())
        {
            Messages.Message(
                "Belko_Message_AllPrisonersHandedOver".Translate(sponsorDisplayName),
                MessageTypeDefOf.PositiveEvent);
            CompleteContract();
        }

        return true;
    }

    /// Bulk-transfers all surviving contract prisoners in custody on the map to the civilian extraction escort.
    public int HandOverAllReadyPrisonersOnMap(Map map)
    {
        if (phase != BelkoContractPhase.Retrieving || map == null)
        {
            return 0;
        }

        List<Pawn> ready = GetSurvivingUnreturnedPrisoners()
            .Where(p => p != null && p.Spawned && p.Map == map && p.IsPrisonerOfColony && !PrisonBreakUtility.IsPrisonBreaking(p))
            .ToList();

        int count = 0;
        for (int i = 0; i < ready.Count; i++)
        {
            if (HandOverPrisonerToCivilianEscort(ready[i]))
            {
                count++;
            }
        }

        return count;
    }

    private void CheckRetrievalProgress(int now)
    {
        if (isImperial)
        {
            // Check landed shuttles here so ongoing contracts from older saves
            // get autoload too, even if the shuttle is already waiting.
            foreach (TransportShip ship in retrievalShuttles)
            {
                RoyaltyIntegration.EnsureRetrievalAutoload(ship);
            }
        }

        if (AllSurvivingPrisonersReturned())
        {
            CompleteContract();
            return;
        }

        if (retrievalDeadlineTick > 0 && now >= retrievalDeadlineTick)
        {
            int missing = GetSurvivingUnreturnedPrisoners().Count;
            FailContract(
                $"Failed to return {missing} surviving contract {(missing == 1 ? "prisoner" : "prisoners")} before the retrieval deadline expired.",
                null);
            return;
        }

        // For Imperial retrieval, if all shuttles have departed/disposed and surviving prisoners remain, fail.
        if (isImperial &&
            retrievalShuttles.Count > 0 &&
            retrievalShuttles.All(s => s == null || s.Disposed))
        {
            int missing = GetSurvivingUnreturnedPrisoners().Count;
            FailContract(
                $"The retrieval shuttles departed without {missing} surviving contract {(missing == 1 ? "prisoner" : "prisoners")}.",
                null);
            return;
        }

        // For civilian retrieval (or Imperial fallback when no shuttles were dispatched),
        // dispatch a replacement escort if the previous escort was killed, routed, or failed to spawn.
        if (!isImperial || retrievalShuttles.Count == 0)
        {
            EnsureCivilianRetrievalEscort(now);
        }
    }

    private void EnsureCivilianRetrievalEscort(int now)
    {
        Map map = ReceivingMap;
        if (map == null || sponsorFaction == null || sponsorFaction.defeated || sponsorFaction.HostileTo(Faction.OfPlayer))
        {
            return;
        }

        if (CivilianExtraction.IsEscortWaitingOrArriving(map))
        {
            nextCivilianEscortRetryTick = -1;
            return;
        }

        if (civilianEscortReplacementCount >= MaxCivilianEscortReplacements)
        {
            return;
        }

        // For saves loaded after an escort was already lost (before retry tracking existed),
        // dispatch immediately once enough time has passed since retrieval began.
        if (nextCivilianEscortRetryTick < 0)
        {
            if (lastCivilianEscortDispatchTick < 0 &&
                retrievalStartTick > 0 &&
                now - retrievalStartTick >= CivilianEscortRespawnDelayTicks)
            {
                nextCivilianEscortRetryTick = now;
            }
            else
            {
                nextCivilianEscortRetryTick = now + CivilianEscortRespawnDelayTicks;
                Messages.Message(
                    $"The extraction escort from {sponsorDisplayName} was lost. A replacement escort will arrive in several hours.",
                    MessageTypeDefOf.CautionInput);
                return;
            }
        }

        if (now < nextCivilianEscortRetryTick)
        {
            return;
        }

        List<Pawn> surviving = GetSurvivingUnreturnedPrisoners();
        if (surviving.Count == 0)
        {
            return;
        }

        // Guarantee at least 1 day for the replacement escort to arrive and collect prisoners.
        int remainingTicks = retrievalDeadlineTick > 0
            ? retrievalDeadlineTick - now
            : RetrievalWaitDays * GenDate.TicksPerDay;
        if (remainingTicks < MinReplacementRetrievalWindowTicks)
        {
            retrievalDeadlineTick = now + MinReplacementRetrievalWindowTicks;
            remainingTicks = MinReplacementRetrievalWindowTicks;
        }

        if (DispatchCivilianRetrievalEscort(map, surviving, remainingTicks, isReplacement: true))
        {
            civilianEscortReplacementCount++;
        }
        else
        {
            // Map edge was temporarily blocked; retry after the cooldown.
            nextCivilianEscortRetryTick = now + CivilianEscortRespawnDelayTicks;
        }
    }

    private void CompleteContract()
    {
        if (phase == BelkoContractPhase.Completed || phase == BelkoContractPhase.Failed)
        {
            return;
        }

        phase = BelkoContractPhase.Completed;

        // Fire the reward signal strictly once (persisted guard prevents duplication).
        if (!rewardGranted && !rewardSignal.NullOrEmpty())
        {
            rewardGranted = true;
            Find.SignalManager.SendSignal(new Signal(rewardSignal));
        }

        if (quest != null && !quest.Historical)
        {
            quest.End(QuestEndOutcome.Success, sendLetter: true, playSound: true);
        }

        GameComponent_BelkoContractScheduler scheduler =
            Current.Game?.GetComponent<GameComponent_BelkoContractScheduler>();
        scheduler?.NotifyContractEnded(quest);
    }

    private void FailContract(string reason, Pawn subject)
    {
        if (phase == BelkoContractPhase.Completed || phase == BelkoContractPhase.Failed)
        {
            return;
        }

        phase = BelkoContractPhase.Failed;
        violationReason = reason;

        // Apply diplomatic penalty using native RimWorld faction goodwill mechanics.
        if (sponsorFaction != null && !sponsorFaction.IsPlayer && !sponsorFaction.defeated)
        {
            HistoryEventDef reasonDef = DefDatabase<HistoryEventDef>.GetNamedSilentFail("QuestPawnLost");
            sponsorFaction.TryAffectGoodwillWith(
                Faction.OfPlayer,
                ContractFailureGoodwillPenalty,
                canSendMessage: true,
                canSendHostilityLetter: true,
                reason: reasonDef);
        }

        string sponsorLabel = isImperial
            ? "the Imperial Ministry of Corrections"
            : sponsorDisplayName;

        string failText =
            $"Your incarceration contract with {sponsorLabel} has failed.\n\n" +
            $"Reason: {reason}\n\n" +
            $"Your relations with {sponsorFaction?.Name ?? sponsorDisplayName} have suffered by {ContractFailureGoodwillPenalty}.";

        Find.LetterStack.ReceiveLetter(
            "Penal colony contract failed",
            failText,
            LetterDefOf.NegativeEvent,
            subject,
            sponsorFaction);

        if (quest != null && !quest.Historical)
        {
            quest.End(QuestEndOutcome.Fail, sendLetter: false, playSound: true);
        }

        GameComponent_BelkoContractScheduler scheduler =
            Current.Game?.GetComponent<GameComponent_BelkoContractScheduler>();
        scheduler?.NotifyContractEnded(quest);
    }

    public override void Cleanup()
    {
        base.Cleanup();

        // If the quest expired unaccepted, release our pre-generated world pawns so they don't linger forever.
        if (phase == BelkoContractPhase.PendingAcceptance && prisoners != null)
        {
            for (int i = 0; i < prisoners.Count; i++)
            {
                Pawn p = prisoners[i];
                if (p != null && !p.Spawned && Find.WorldPawns != null && Find.WorldPawns.Contains(p))
                {
                    Find.WorldPawns.RemoveAndDiscardPawnViaGC(p);
                }
            }
        }
    }

    // =========================================================================
    // Scribe Persistence (Section 21)
    // =========================================================================

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_Values.Look(ref phase, "phase", BelkoContractPhase.PendingAcceptance);
        Scribe_References.Look(ref sponsorFaction, "sponsorFaction");
        Scribe_References.Look(ref sponsorSettlement, "sponsorSettlement");
        Scribe_Values.Look(ref sponsorDisplayName, "sponsorDisplayName");
        Scribe_Values.Look(ref isImperial, "isImperial", false);
        Scribe_References.Look(ref receivingMapParent, "receivingMapParent");

        Scribe_Values.Look(ref tierIndex, "tierIndex", 0);
        Scribe_Values.Look(ref advertisedMaxPrisoners, "advertisedMaxPrisoners", 5);
        Scribe_Values.Look(ref actualPrisonerCount, "actualPrisonerCount", 1);
        Scribe_Values.Look(ref hardenedCriminalCount, "hardenedCriminalCount", 0);
        Scribe_Values.Look(ref durationDays, "durationDays", 30);
        Scribe_Values.Look(ref permittedDeaths, "permittedDeaths", 0);

        Scribe_Values.Look(ref arrivalTick, "arrivalTick", -1);
        Scribe_Values.Look(ref expirationTick, "expirationTick", -1);
        Scribe_Values.Look(ref retrievalStartTick, "retrievalStartTick", -1);
        Scribe_Values.Look(ref retrievalDeadlineTick, "retrievalDeadlineTick", -1);

        Scribe_Collections.Look(ref prisoners, "prisoners", LookMode.Reference);
        Scribe_Collections.Look(ref hardenedPrisoners, "hardenedPrisoners", LookMode.Reference);
        Scribe_Collections.Look(ref deliveredPrisoners, "deliveredPrisoners", LookMode.Reference);
        Scribe_Collections.Look(ref deadPrisoners, "deadPrisoners", LookMode.Reference);
        Scribe_Collections.Look(ref returnedPrisoners, "returnedPrisoners", LookMode.Reference);

        Scribe_Values.Look(ref recordedDeaths, "recordedDeaths", 0);
        Scribe_Values.Look(ref violationReason, "violationReason");

        Scribe_Collections.Look(ref plannedRaidFractions, "plannedRaidFractions", LookMode.Value);
        Scribe_Collections.Look(ref scheduledRaidTicks, "scheduledRaidTicks", LookMode.Value);
        Scribe_Values.Look(ref executedRaidCount, "executedRaidCount", 0);

        Scribe_Values.Look(ref prisonerQuestTag, "prisonerQuestTag");
        Scribe_Values.Look(ref deliveryShuttleTag, "deliveryShuttleTag");
        Scribe_Values.Look(ref retrievalShuttleTag, "retrievalShuttleTag");
        Scribe_Values.Look(ref rewardSignal, "rewardSignal");

        Scribe_Values.Look(ref nextDeliveryIndex, "nextDeliveryIndex", 0);
        Scribe_Values.Look(ref nextDeliveryBatchTick, "nextDeliveryBatchTick", -1);
        Scribe_Collections.Look(ref deliveryShuttles, "deliveryShuttles", LookMode.Reference);
        Scribe_Collections.Look(ref retrievalShuttles, "retrievalShuttles", LookMode.Reference);
        Scribe_Values.Look(ref lastCivilianEscortDispatchTick, "lastCivilianEscortDispatchTick", -1);
        Scribe_Values.Look(ref nextCivilianEscortRetryTick, "nextCivilianEscortRetryTick", -1);
        Scribe_Values.Look(ref civilianEscortReplacementCount, "civilianEscortReplacementCount", 0);

        Scribe_Values.Look(ref rewardGranted, "rewardGranted", false);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            prisoners ??= new List<Pawn>();
            hardenedPrisoners ??= new List<Pawn>();
            deliveredPrisoners ??= new List<Pawn>();
            deadPrisoners ??= new List<Pawn>();
            returnedPrisoners ??= new List<Pawn>();
            plannedRaidFractions ??= new List<float>();
            scheduledRaidTicks ??= new List<int>();
            deliveryShuttles ??= new List<TransportShip>();
            retrievalShuttles ??= new List<TransportShip>();

            prisoners.RemoveAll(p => p == null);
            hardenedPrisoners.RemoveAll(p => p == null);
            deliveredPrisoners.RemoveAll(p => p == null);
            deadPrisoners.RemoveAll(p => p == null);
            returnedPrisoners.RemoveAll(p => p == null);
            deliveryShuttles.RemoveAll(s => s == null);
            retrievalShuttles.RemoveAll(s => s == null);

            UpgradePrisonerQuestTag();
            UpgradeRetrievalShuttleTag();
        }
    }
}
