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

/// Core-compatible civilian prisoner retrieval infrastructure.
/// Dispatches an allied extraction escort from the sponsoring settlement to a colony rally point.
/// Wardens automatically escort/carry conscious, injured, downed, and unconscious contract prisoners
/// to the escort, and the player can also hand over ready prisoners via an escort gizmo.
public static class CivilianExtraction
{
    public static bool TrySpawnExtractionEscort(
        Map map,
        Faction sponsorFaction,
        string sponsorName,
        int waitTicks,
        out Lord escortLord,
        out List<Pawn> escortPawns)
    {
        escortLord = null;
        escortPawns = new List<Pawn>();

        if (map == null || sponsorFaction == null)
        {
            return false;
        }

        if (!RCellFinder.TryFindRandomPawnEntryCell(
                out IntVec3 entryCell,
                map,
                CellFinder.EdgeRoadChance_Friendly))
        {
            return false;
        }

        if (!RCellFinder.TryFindRandomSpotJustOutsideColony(entryCell, map, out IntVec3 rallySpot))
        {
            rallySpot = DropCellFinder.TradeDropSpot(map);
        }

        PawnKindDef guardKind = ResolveEscortKind(sponsorFaction);
        int escortCount = 4;

        for (int i = 0; i < escortCount; i++)
        {
            PawnGenerationRequest req = new PawnGenerationRequest(
                kind: guardKind,
                faction: sponsorFaction,
                context: PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: false,
                developmentalStages: DevelopmentalStage.Adult);

            Pawn guard = PawnGenerator.GeneratePawn(req);
            if (guard != null)
            {
                IntVec3 spawnCell = CellFinder.RandomClosewalkCellNear(entryCell, map, 4);
                GenSpawn.Spawn(guard, spawnCell, map, Rot4.Random);
                escortPawns.Add(guard);
            }
        }

        if (escortPawns.Count == 0)
        {
            return false;
        }

        escortLord = LordMaker.MakeNewLord(
            sponsorFaction,
            new LordJob_BelkoCivilianExtraction(sponsorFaction, rallySpot, waitTicks, sponsorName),
            map,
            escortPawns);

        return true;
    }

    private static PawnKindDef ResolveEscortKind(Faction faction)
    {
        PawnKindDef townGuard = DefDatabase<PawnKindDef>.GetNamedSilentFail("Town_Guard");
        if (townGuard != null)
        {
            return townGuard;
        }

        if (faction?.def?.basicMemberKind != null)
        {
            return faction.def.basicMemberKind;
        }

        return PawnKindDefOf.SpaceRefugee ?? PawnKindDefOf.Colonist;
    }

    /// Finds an active, spawned civilian extraction escort pawn on the map.
    public static Pawn FindActiveEscortPawn(Map map)
    {
        if (map?.lordManager == null)
        {
            return null;
        }

        List<Lord> lords = map.lordManager.lords;
        for (int i = 0; i < lords.Count; i++)
        {
            Lord lord = lords[i];
            if (lord?.LordJob is LordJob_BelkoCivilianExtraction &&
                lord.CurLordToil is LordToil_BelkoExtractionWait)
            {
                for (int j = 0; j < lord.ownedPawns.Count; j++)
                {
                    Pawn p = lord.ownedPawns[j];
                    if (p != null && p.Spawned && !p.Dead && !p.Downed)
                    {
                        return p;
                    }
                }
            }
        }

        return null;
    }

    public static bool IsEscortWaitingOrArriving(Map map)
    {
        if (map?.lordManager == null)
        {
            return false;
        }

        List<Lord> lords = map.lordManager.lords;
        for (int i = 0; i < lords.Count; i++)
        {
            Lord lord = lords[i];
            if (lord?.LordJob is LordJob_BelkoCivilianExtraction &&
                lord.CurLordToil is not LordToil_ExitMap &&
                lord.ownedPawns != null &&
                lord.ownedPawns.Any(p => p != null && p.Spawned && !p.Dead && !p.Downed))
            {
                return true;
            }
        }

        return false;
    }
}
