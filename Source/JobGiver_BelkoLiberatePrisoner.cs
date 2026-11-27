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

/// AI JobGiver for pirate liberation raiders: advances toward active Belko contract prisoners,
/// triggers prison breaks for conscious prisoners upon reaching them, and extracts downed
/// prisoners off the map.
public class JobGiver_BelkoLiberatePrisoner : ThinkNode_JobGiver
{
    private const float ImmediateCombatRadius = 10f;
    private const float ExtractDownedRadius = 14f;
    private const float LiberateConsciousRadius = 6f;

    protected override Job TryGiveJob(Pawn pawn)
    {
        if (pawn == null || !pawn.Spawned || pawn.Map == null)
        {
            return null;
        }

        QuestPart_BelkoPrisonerContract contract = ContractUtility.GetActiveContract();
        if (contract == null || !contract.IsActiveContractState)
        {
            return null;
        }

        // If an armed colonist or turret is right on top of the raider, let JobGiver_AIFightEnemies handle self-defense.
        if (IsInImmediateCloseCombat(pawn))
        {
            return null;
        }

        List<Pawn> targets = contract.GetLivingPrisonersOnMap(pawn.Map);
        if (targets.Count == 0)
        {
            return null;
        }

        Pawn nearest = FindNearestTarget(pawn, targets);
        if (nearest == null)
        {
            return null;
        }

        float dist = pawn.Position.DistanceTo(nearest.Position);

        // 1. If a contract prisoner is downed nearby, extract/carry them off the map.
        if (nearest.Downed && dist <= ExtractDownedRadius &&
            pawn.CanReserveAndReach(nearest, PathEndMode.OnCell, Danger.Deadly))
        {
            if (RCellFinder.TryFindBestExitSpot(pawn, out IntVec3 exitSpot))
            {
                Job kidnapJob = JobMaker.MakeJob(JobDefOf.Kidnap, nearest, exitSpot);
                kidnapJob.count = 1;
                return kidnapJob;
            }
        }

        // 2. If a conscious, imprisoned contract prisoner is reached, trigger a genuine prison break!
        if (!nearest.Downed && nearest.IsPrisonerOfColony && !PrisonBreakUtility.IsPrisonBreaking(nearest))
        {
            Room raiderRoom = pawn.GetRoom();
            Room prisonerRoom = nearest.GetRoom();
            bool sameRoom = raiderRoom != null && prisonerRoom != null && raiderRoom == prisonerRoom;

            if (dist <= LiberateConsciousRadius || sameRoom)
            {
                PrisonBreakUtility.StartPrisonBreak(nearest);
                // After freeing them, fall through to fight defenders or cover their escape.
                return null;
            }
        }

        // 3. Otherwise, advance toward the prison room / prisoner, bashing doors along the way.
        if (dist > 3f)
        {
            Job gotoJob = JobMaker.MakeJob(JobDefOf.Goto, nearest.Position);
            gotoJob.canBashDoors = true;
            gotoJob.canBashFences = true;
            gotoJob.expiryInterval = 240;
            gotoJob.checkOverrideOnExpire = true;
            gotoJob.locomotionUrgency = LocomotionUrgency.Jog;
            return gotoJob;
        }

        return null;
    }

    private static bool IsInImmediateCloseCombat(Pawn pawn)
    {
        IAttackTarget target = AttackTargetFinder.BestAttackTarget(
            pawn,
            TargetScanFlags.NeedThreat | TargetScanFlags.NeedAutoTargetable | TargetScanFlags.NeedLOSToAll,
            validator: null,
            minDist: 0f,
            maxDist: ImmediateCombatRadius);

        return target != null;
    }

    private static Pawn FindNearestTarget(Pawn raider, List<Pawn> candidates)
    {
        Pawn best = null;
        float bestDistSq = float.MaxValue;

        for (int i = 0; i < candidates.Count; i++)
        {
            Pawn p = candidates[i];
            if (p == null || !p.Spawned || p.Dead)
            {
                continue;
            }

            // Skip prisoners who are already actively fleeing in a prison break unless downed.
            if (!p.Downed && PrisonBreakUtility.IsPrisonBreaking(p))
            {
                continue;
            }

            float distSq = raider.Position.DistanceToSquared(p.Position);
            if (distSq < bestDistSq)
            {
                bestDistSq = distSq;
                best = p;
            }
        }

        return best;
    }
}
