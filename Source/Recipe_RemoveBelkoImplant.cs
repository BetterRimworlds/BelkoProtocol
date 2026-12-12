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
using RimWorld;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Medical operation worker for removing a Belko implant.
/// Safely terminates enforcement, restores conventional prisoner confinement, returns a
/// reusable implant item for domestic implants, and enforces Phase I contract ownership
/// (preventing sponsor-implant farming and detecting unauthorized removal).
public class Recipe_RemoveBelkoImplant : Recipe_RemoveImplant
{
    public override void ApplyOnPawn(
        Pawn pawn,
        BodyPartRecord part,
        Pawn billDoer,
        List<Thing> ingredients,
        Bill bill)
    {
        if (pawn == null)
        {
            return;
        }

        HediffWithComps hediff = BelkoImplantUtility.GetImplantHediff(pawn);
        HediffComp_BelkoImplant comp = hediff?.TryGetComp<HediffComp_BelkoImplant>();
        bool wasContractSupplied = comp != null && comp.isContractSupplied;
        bool wasMedicallyNecessary = BelkoImplantUtility.IsMedicallyNecessaryToRemove(pawn);

        // Suspend enforcement before vanilla surgery executes so removal never triggers violations.
        comp?.SetDormant();
        BelkoImplantUtility.ClearNeurologicalIncapacitation(pawn);

        if (wasContractSupplied)
        {
            // Run standard surgery failure/skill checks, but do NOT drop a reusable item for
            // sponsor-supplied contract implants (prevents farming contracts for free implants).
            if (billDoer != null)
            {
                if (CheckSurgeryFail(billDoer, pawn, ingredients, part, bill))
                {
                    return;
                }

                TaleRecorder.RecordTale(TaleDefOf.DidSurgery, billDoer, pawn);
            }

            if (hediff != null)
            {
                pawn.health.RemoveHediff(hediff);
            }

            // Detect unauthorized removal from an active Phase I contract prisoner.
            if (!wasMedicallyNecessary &&
                ContractUtility.TryGetActiveContract(pawn, out QuestPart_BelkoPrisonerContract contract) &&
                !contract.IsPrisonerReturned(pawn))
            {
                contract.NotifyExplicitViolation(
                    pawn,
                    $"Sponsor-supplied Belko implant was removed from contract prisoner {pawn.LabelShort} without medical necessity.");
            }
            else if (wasMedicallyNecessary)
            {
                Messages.Message(
                    $"Removed Belko implant from {pawn.LabelShort} due to medical necessity. No reusable device was recovered from the sponsor-owned unit.",
                    pawn,
                    MessageTypeDefOf.NeutralEvent);
            }

            return;
        }

        // Domestic implant: use full vanilla Recipe_RemoveImplant (spawns reusable BRW_BelkoImplant).
        base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);
    }
}
