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

using LudeonTK;
using RimWorld;
using RimWorld.QuestGen;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Persistent GameComponent responsible for global Belko contract exclusivity and
/// rare 1-to-3 RimWorld year (60–180 days) contract offer scheduling.
public class GameComponent_BelkoContractScheduler : GameComponent
{
    private const int CheckIntervalTicks = GenDate.TicksPerHour; // 2500 ticks (~1 in-game hour)

    private int nextOfferTick = -1;
    private Quest pendingOfferQuest;
    private Quest activeContractQuest;

    public GameComponent_BelkoContractScheduler(Game game)
    {
    }

    public int NextOfferTick => nextOfferTick;

    public override void StartedNewGame()
    {
        base.StartedNewGame();
        EnsureInitialSchedule();
    }

    public override void LoadedGame()
    {
        base.LoadedGame();
        EnsureInitialSchedule();
        MigratePhase1ContractPrisonersToPhase2();
    }

    /// Safe one-time migration for existing Phase I saves: installs sponsor-supplied
    /// Belko implants (in transport-safe state) on any active contract prisoners that
    /// predate Phase II, and ensures their map has a valid Prisoner Area before arming.
    /// Never regenerates pawns, duplicates implants, or alters contract parameters.
    private static void MigratePhase1ContractPrisonersToPhase2()
    {
        QuestPart_BelkoPrisonerContract active = ContractUtility.GetActiveContract();
        if (active == null || !active.IsActiveContractState || active.prisoners == null)
        {
            return;
        }

        int migrated = 0;
        for (int i = 0; i < active.prisoners.Count; i++)
        {
            Pawn p = active.prisoners[i];
            if (p == null || p.Dead || p.Destroyed || active.IsPrisonerReturned(p))
            {
                continue;
            }

            if (!BelkoImplantUtility.HasImplant(p))
            {
                BelkoImplantUtility.EnsureContractImplant(p, startSuspended: true);
                migrated++;
            }

            if (p.Spawned && p.Map != null && p.Map.IsPlayerHome)
            {
                BelkoBoundaryUtility.GetOrCreatePrisonerArea(p.Map);
            }
        }

        if (migrated > 0)
        {
            ContractUtility.DebugLog(
                $"Migrated {migrated} existing Phase I contract prisoner(s) to Phase II Belko implants.");
        }
    }

    private void EnsureInitialSchedule()
    {
        if (nextOfferTick <= 0 && pendingOfferQuest == null && activeContractQuest == null)
        {
            ScheduleNextOffer();
        }
    }

    private void ScheduleNextOffer(int fromTick = -1)
    {
        int baseTick = fromTick > 0 ? fromTick : Find.TickManager.TicksGame;
        int days = Rand.RangeInclusive(
            ContractUtility.MinOfferIntervalDays,
            ContractUtility.MaxOfferIntervalDays);
        nextOfferTick = baseTick + days * GenDate.TicksPerDay;

        ContractUtility.DebugLog($"Scheduled next Belko contract offer in {days} days (tick {nextOfferTick}).");
    }

    public QuestPart_BelkoPrisonerContract GetActiveContractPart()
    {
        if (activeContractQuest == null)
        {
            return null;
        }

        if (activeContractQuest.Historical || activeContractQuest.State != QuestState.Ongoing)
        {
            return null;
        }

        QuestPart_BelkoPrisonerContract part = ContractUtility.GetContractPart(activeContractQuest);
        return (part != null && part.IsActiveContractState) ? part : null;
    }

    public bool CanAcceptContract(Quest quest)
    {
        QuestPart_BelkoPrisonerContract active = GetActiveContractPart();
        if (active == null)
        {
            return true;
        }

        return active.quest == quest;
    }

    public void NotifyContractAccepted(Quest quest)
    {
        if (quest == null)
        {
            return;
        }

        activeContractQuest = quest;
        if (pendingOfferQuest == quest)
        {
            pendingOfferQuest = null;
        }
    }

    public void NotifyContractEnded(Quest quest)
    {
        if (quest != null && activeContractQuest == quest)
        {
            activeContractQuest = null;
            ScheduleNextOffer();
        }
        else if (quest != null && pendingOfferQuest == quest)
        {
            pendingOfferQuest = null;
            ScheduleNextOffer();
        }
    }

    public override void GameComponentTick()
    {
        base.GameComponentTick();

        int now = Find.TickManager.TicksGame;
        if (now % CheckIntervalTicks != 0)
        {
            return;
        }

        ReconcileTrackedQuests(now);

        // Enforce global exclusivity: never generate while an active contract or pending offer exists.
        if (activeContractQuest != null || pendingOfferQuest != null)
        {
            return;
        }

        if (nextOfferTick <= 0)
        {
            ScheduleNextOffer(now);
            return;
        }

        if (now < nextOfferTick)
        {
            return;
        }

        // Offer is due: attempt generation. If no eligible sponsor exists yet, defer without
        // resetting the scheduler so we generate as soon as an allied sponsor becomes available.
        TryGenerateOffer();
    }

    private void ReconcileTrackedQuests(int now)
    {
        if (activeContractQuest != null)
        {
            QuestPart_BelkoPrisonerContract part = ContractUtility.GetContractPart(activeContractQuest);
            if (activeContractQuest.Historical || part == null || !part.IsActiveContractState)
            {
                activeContractQuest = null;
                ScheduleNextOffer(now);
            }
        }

        if (pendingOfferQuest != null)
        {
            if (pendingOfferQuest.State == QuestState.Ongoing)
            {
                activeContractQuest = pendingOfferQuest;
                pendingOfferQuest = null;
            }
            else if (pendingOfferQuest.Historical)
            {
                // Unaccepted offer expired or ended -> schedule next offer from expiration.
                pendingOfferQuest = null;
                ScheduleNextOffer(now);
            }
        }
    }

    public Quest TryGenerateOffer(bool ignoreSchedule = false)
    {
        if (!ignoreSchedule && (activeContractQuest != null || pendingOfferQuest != null))
        {
            return null;
        }

        if (ContractUtility.HasActiveContract())
        {
            return null;
        }

        QuestScriptDef scriptDef = BelkoDefOf.Belko_PenalColony;
        if (scriptDef == null)
        {
            return null;
        }

        Map map = ContractUtility.FindEligibleReceivingMap();
        if (map == null)
        {
            return null;
        }

        if (!ContractUtility.TryFindEligibleSponsor(out _, out _, out _))
        {
            return null;
        }

        Slate slate = new Slate();
        slate.Set("map", map);
        slate.Set("points", StorytellerUtility.DefaultThreatPointsNow(map));

        Quest quest = QuestGen.Generate(scriptDef, slate);
        if (quest == null || ContractUtility.GetContractPart(quest) == null)
        {
            return null;
        }

        Find.QuestManager.Add(quest);
        QuestUtility.SendLetterQuestAvailable(quest);
        pendingOfferQuest = quest;

        return quest;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref nextOfferTick, "nextOfferTick", -1);
        Scribe_References.Look(ref pendingOfferQuest, "pendingOfferQuest");
        Scribe_References.Look(ref activeContractQuest, "activeContractQuest");
    }

    [DebugAction("Belko Protocol", "Generate penal colony contract", allowedGameStates = AllowedGameStates.PlayingOnMap)]
    private static void DebugGenerateContract()
    {
        GameComponent_BelkoContractScheduler scheduler =
            Current.Game?.GetComponent<GameComponent_BelkoContractScheduler>();
        if (scheduler == null)
        {
            return;
        }

        Quest q = scheduler.TryGenerateOffer(ignoreSchedule: true);
        if (q != null)
        {
            Messages.Message($"[BelkoProtocol] Generated contract quest: {q.name}", MessageTypeDefOf.PositiveEvent, historical: false);
        }
        else
        {
            Messages.Message(
                "[BelkoProtocol] Could not generate contract (ensure no active contract exists and at least one allied humanlike settlement exists).",
                MessageTypeDefOf.RejectInput,
                historical: false);
        }
    }
}
