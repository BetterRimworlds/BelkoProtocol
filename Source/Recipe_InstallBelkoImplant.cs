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

/// Medical operation worker for installing a Belko implant into a humanlike pawn's head.
/// Prevents duplicate implantation, uses standard vanilla surgery mechanics, and arms
/// the implant safely when installed in a colony prisoner.
public class Recipe_InstallBelkoImplant : Recipe_InstallImplant
{
    public override IEnumerable<BodyPartRecord> GetPartsToApplyOn(Pawn pawn, RecipeDef recipe)
    {
        if (pawn == null || BelkoImplantUtility.HasImplant(pawn))
        {
            yield break;
        }

        foreach (BodyPartRecord part in base.GetPartsToApplyOn(pawn, recipe))
        {
            yield return part;
        }
    }

    public override void ApplyOnPawn(
        Pawn pawn,
        BodyPartRecord part,
        Pawn billDoer,
        List<Thing> ingredients,
        Bill bill)
    {
        if (pawn == null || BelkoImplantUtility.HasImplant(pawn))
        {
            return;
        }

        base.ApplyOnPawn(pawn, part, billDoer, ingredients, bill);

        HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(pawn);
        if (comp == null)
        {
            return;
        }

        comp.isContractSupplied = false;

        if (pawn.IsPrisonerOfColony)
        {
            if (pawn.Spawned && pawn.Map != null && pawn.Map.IsPlayerHome)
            {
                Area_Allowed area = BelkoBoundaryUtility.GetOrCreatePrisonerArea(pawn.Map);
                if (area != null && area[pawn.Position])
                {
                    comp.SetArmed();
                }
                else
                {
                    // Suspend briefly after surgery if the medical bed is outside the Prisoner Area
                    // so post-op recovery never triggers boundary enforcement.
                    comp.BeginTransportSuspension();
                }
            }
            else
            {
                comp.BeginTransportSuspension();
            }
        }
        else
        {
            comp.SetDormant();
        }
    }
}
