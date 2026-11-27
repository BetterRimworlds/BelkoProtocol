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

public class LordJob_BelkoLiberationRaid : LordJob
{
    private Faction faction;

    public override bool GuiltyOnDowned => true;

    public LordJob_BelkoLiberationRaid()
    {
    }

    public LordJob_BelkoLiberationRaid(Faction faction)
    {
        this.faction = faction;
    }

    public override StateGraph CreateGraph()
    {
        StateGraph graph = new StateGraph();

        LordToil_BelkoAssaultToPrison assaultToil = new LordToil_BelkoAssaultToPrison();
        graph.AddToil(assaultToil);

        LordToil_ExitMap exitToil = new LordToil_ExitMap(LocomotionUrgency.Jog, canDig: true);
        graph.AddToil(exitToil);

        LordToil_PanicFlee fleeToil = new LordToil_PanicFlee();
        graph.AddToil(fleeToil);

        // Fall back if raiders suffer heavy casualties.
        Transition fleeTransition = new Transition(assaultToil, fleeToil);
        fleeTransition.AddTrigger(new Trigger_FractionPawnsLost(0.5f));
        graph.AddTransition(fleeTransition);

        // Depart once no active contract prisoners remain on the map.
        Transition missionDoneTransition = new Transition(assaultToil, exitToil);
        missionDoneTransition.AddTrigger(new Trigger_Custom(_ => !AnyContractPrisonersOnMap(Map)));
        graph.AddTransition(missionDoneTransition);

        return graph;
    }

    private static bool AnyContractPrisonersOnMap(Map map)
    {
        if (map == null)
        {
            return false;
        }

        QuestPart_BelkoPrisonerContract contract = ContractUtility.GetActiveContract();
        if (contract == null || !contract.IsActiveContractState)
        {
            return false;
        }

        List<Pawn> prisoners = contract.GetLivingPrisonersOnMap(map);
        return prisoners.Count > 0;
    }

    public override void ExposeData()
    {
        Scribe_References.Look(ref faction, "faction");
    }
}
