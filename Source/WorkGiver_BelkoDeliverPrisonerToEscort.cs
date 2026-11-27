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

/// Warden WorkGiver that automatically escorts/carries surviving contract prisoners
/// (conscious, injured, downed, or unconscious) to the waiting civilian extraction escort.
public class WorkGiver_BelkoDeliverPrisonerToEscort : WorkGiver_Scanner
{
    public override ThingRequest PotentialWorkThingRequest => ThingRequest.ForGroup(ThingRequestGroup.Pawn);

    public override PathEndMode PathEndMode => PathEndMode.ClosestTouch;

    public override bool ShouldSkip(Pawn pawn, bool forced = false)
    {
        if (pawn?.Map == null)
        {
            return true;
        }

        QuestPart_BelkoPrisonerContract contract = ContractUtility.GetActiveContract();
        if (contract == null ||
            contract.Phase != BelkoContractPhase.Retrieving ||
            contract.IsImperial)
        {
            return true;
        }

        return CivilianExtraction.FindActiveEscortPawn(pawn.Map) == null;
    }

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        if (t is not Pawn prisoner || !prisoner.IsPrisonerOfColony || prisoner.Dead)
        {
            return false;
        }

        if (!ContractUtility.TryGetActiveContract(prisoner, out QuestPart_BelkoPrisonerContract contract))
        {
            return false;
        }

        if (contract.Phase != BelkoContractPhase.Retrieving || contract.IsImperial)
        {
            return false;
        }

        if (contract.IsPrisonerReturned(prisoner))
        {
            return false;
        }

        Pawn escort = CivilianExtraction.FindActiveEscortPawn(pawn.Map);
        if (escort == null)
        {
            return false;
        }

        return pawn.CanReserve(prisoner, ignoreOtherReservations: forced) &&
               pawn.CanReach(escort, PathEndMode.Touch, Danger.Some);
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        Pawn prisoner = t as Pawn;
        Pawn escort = CivilianExtraction.FindActiveEscortPawn(pawn.Map);
        if (prisoner == null || escort == null)
        {
            return null;
        }

        Job job = JobMaker.MakeJob(BelkoDefOf.Belko_EscortPrisonerToExtraction, prisoner, escort);
        job.count = 1;
        return job;
    }
}
