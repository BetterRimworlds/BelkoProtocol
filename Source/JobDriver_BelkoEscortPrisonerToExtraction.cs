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

/// JobDriver for carrying a contract prisoner (conscious, injured, downed, or unconscious)
/// to the waiting civilian extraction escort and completing the handover.
public class JobDriver_BelkoEscortPrisonerToExtraction : JobDriver
{
    private Pawn Prisoner => (Pawn)job.targetA.Thing;
    private Pawn Escort => (Pawn)job.targetB.Thing;

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(Prisoner, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOnDestroyedOrNull(TargetIndex.B);
        this.FailOn(() => Prisoner.Dead || !Prisoner.IsPrisonerOfColony);
        this.FailOn(() => Escort.Dead || !Escort.Spawned);

        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch)
            .FailOnSomeonePhysicallyInteracting(TargetIndex.A);

        yield return Toils_Haul.StartCarryThing(TargetIndex.A);

        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.Touch);

        Toil handover = ToilMaker.MakeToil("BelkoHandoverPrisoner");
        handover.initAction = () =>
        {
            Pawn prisoner = Prisoner;
            if (prisoner == null || prisoner.Dead)
            {
                return;
            }

            if (pawn.carryTracker.CarriedThing == prisoner)
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Direct, out _);
            }

            if (ContractUtility.TryGetActiveContract(prisoner, out QuestPart_BelkoPrisonerContract contract))
            {
                contract.HandOverPrisonerToCivilianEscort(prisoner);
            }
        };
        handover.defaultCompleteMode = ToilCompleteMode.Instant;
        yield return handover;
    }
}
