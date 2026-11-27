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
using RimWorld;
using Verse;
using Verse.AI;
using Verse.AI.Group;

namespace BetterRimworlds.BelkoProtocol;

public class LordJob_BelkoCivilianExtraction : LordJob
{
    private Faction faction;
    private IntVec3 rallySpot;
    private int waitTicks;
    public string sponsorName;

    public LordJob_BelkoCivilianExtraction()
    {
    }

    public LordJob_BelkoCivilianExtraction(
        Faction faction,
        IntVec3 rallySpot,
        int waitTicks,
        string sponsorName)
    {
        this.faction = faction;
        this.rallySpot = rallySpot;
        this.waitTicks = waitTicks;
        this.sponsorName = sponsorName;
    }

    public override StateGraph CreateGraph()
    {
        StateGraph graph = new StateGraph();

        LordToil_Travel travelToil = new LordToil_Travel(rallySpot);
        graph.AddToil(travelToil);

        LordToil_BelkoExtractionWait waitToil = new LordToil_BelkoExtractionWait(rallySpot);
        graph.AddToil(waitToil);

        LordToil_ExitMap exitToil = new LordToil_ExitMap(LocomotionUrgency.Walk);
        graph.AddToil(exitToil);

        // Arrived at rally point -> wait to receive prisoners.
        Transition arrivedTransition = new Transition(travelToil, waitToil);
        arrivedTransition.AddTrigger(new Trigger_Memo("TravelArrived"));
        graph.AddTransition(arrivedTransition);

        // Leave once all surviving contract prisoners have been handed over or contract ended.
        Transition completedTransition = new Transition(waitToil, exitToil);
        completedTransition.AddTrigger(new Trigger_Custom(_ => ShouldDepart()));
        graph.AddTransition(completedTransition);

        // Also leave if wait timeout elapses.
        Transition timeoutTransition = new Transition(waitToil, exitToil);
        timeoutTransition.AddTrigger(new Trigger_TicksPassed(waitTicks > 0 ? waitTicks : 3 * GenDate.TicksPerDay));
        graph.AddTransition(timeoutTransition);

        // Leave if faction becomes hostile.
        Transition hostileTransition = new Transition(travelToil, exitToil);
        hostileTransition.AddSource(waitToil);
        hostileTransition.AddTrigger(new Trigger_BecamePlayerEnemy());
        graph.AddTransition(hostileTransition);

        return graph;
    }

    private static bool ShouldDepart()
    {
        QuestPart_BelkoPrisonerContract contract = ContractUtility.GetActiveContract();
        if (contract == null || contract.Phase != BelkoContractPhase.Retrieving)
        {
            return true;
        }

        return contract.AllSurvivingPrisonersReturned();
    }

    public override void ExposeData()
    {
        Scribe_References.Look(ref faction, "faction");
        Scribe_Values.Look(ref rallySpot, "rallySpot");
        Scribe_Values.Look(ref waitTicks, "waitTicks", 3 * GenDate.TicksPerDay);
        Scribe_Values.Look(ref sponsorName, "sponsorName");
    }
}
