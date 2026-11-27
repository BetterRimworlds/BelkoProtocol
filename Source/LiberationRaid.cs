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

/// Spawns and drives genuine pirate liberation raids targeting active Belko contract prisoners.
/// Raiders advance toward the prison, breach doors, trigger prison breaks for conscious prisoners,
/// and extract downed/unconscious prisoners off the map.
public static class LiberationRaid
{
    public static bool TrySpawnLiberationRaid(Map map, QuestPart_BelkoPrisonerContract contract)
    {
        if (map == null || contract == null || !contract.IsActiveContractState)
        {
            return false;
        }

        // Revalidate difficulty eligibility right before executing a scheduled raid.
        if (!ContractUtility.AreLiberationRaidsAllowed())
        {
            ContractUtility.DebugLog("Suppressed liberation raid due to current difficulty settings.");
            return false;
        }

        Faction pirateFaction = ContractUtility.FindEligiblePirateFaction();
        if (pirateFaction == null)
        {
            ContractUtility.DebugLog("Suppressed liberation raid: no eligible hostile pirate faction found.");
            return false;
        }

        if (!RCellFinder.TryFindRandomPawnEntryCell(
                out IntVec3 entryCell,
                map,
                CellFinder.EdgeRoadChance_Hostile))
        {
            return false;
        }

        // Scale raid strength using existing storyteller threat points, never prisoner count.
        float threatPoints = StorytellerUtility.DefaultThreatPointsNow(map);
        if (threatPoints < 50f)
        {
            threatPoints = 50f;
        }

        PawnGroupMakerParms groupParms = new PawnGroupMakerParms
        {
            groupKind = PawnGroupKindDefOf.Combat,
            tile = map.Tile,
            faction = pirateFaction,
            points = threatPoints,
            raidStrategy = RaidStrategyDefOf.ImmediateAttack,
            inhabitants = false
        };

        List<Pawn> raiders = PawnGroupMakerUtility.GeneratePawns(groupParms).ToList();
        if (raiders.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < raiders.Count; i++)
        {
            Pawn raider = raiders[i];
            IntVec3 spawnLoc = CellFinder.RandomClosewalkCellNear(entryCell, map, 6);
            GenSpawn.Spawn(raider, spawnLoc, map, Rot4.Random);
        }

        LordMaker.MakeNewLord(
            pirateFaction,
            new LordJob_BelkoLiberationRaid(pirateFaction),
            map,
            raiders);

        string label = "Pirate liberation raid";
        string text =
            $"A raiding party from {pirateFaction.Name} has arrived on the edge of the map.\n\n" +
            $"They are attempting to breach your prison facilities and liberate prisoners held under your Belko incarceration contract. " +
            $"Stop them before they release or extract the inmates.";

        Find.LetterStack.ReceiveLetter(label, text, LetterDefOf.ThreatBig, raiders[0], pirateFaction);
        return true;
    }
}
