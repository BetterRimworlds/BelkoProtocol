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

namespace BetterRimworlds.BelkoProtocol;

/// Central helper for querying, installing, and managing Belko implants on pawns.
public static class BelkoImplantUtility
{
    public static HediffWithComps GetImplantHediff(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null || BelkoDefOf.BRW_BelkoImplant == null)
        {
            return null;
        }

        return pawn.health.hediffSet.GetFirstHediffOfDef(BelkoDefOf.BRW_BelkoImplant) as HediffWithComps;
    }

    public static HediffComp_BelkoImplant GetImplantComp(Pawn pawn)
    {
        HediffWithComps hediff = GetImplantHediff(pawn);
        return hediff?.TryGetComp<HediffComp_BelkoImplant>();
    }

    public static bool HasImplant(Pawn pawn)
    {
        return GetImplantHediff(pawn) != null;
    }

    /// Returns true if the pawn is a genuine colony prisoner with an operational Belko implant
    /// (Armed or currently Incapacitating).
    public static bool IsOperational(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || !pawn.IsPrisonerOfColony)
        {
            return false;
        }

        HediffComp_BelkoImplant comp = GetImplantComp(pawn);
        if (comp == null)
        {
            return false;
        }

        return comp.state == BelkoImplantState.Armed ||
               comp.state == BelkoImplantState.Incapacitating;
    }

    /// Returns true if the pawn is a genuine colony prisoner with an actively armed Belko implant.
    public static bool IsArmed(Pawn pawn)
    {
        if (pawn == null || pawn.Dead || !pawn.IsPrisonerOfColony)
        {
            return false;
        }

        HediffComp_BelkoImplant comp = GetImplantComp(pawn);
        return comp != null && comp.state == BelkoImplantState.Armed && !comp.IsManuallyIncapacitated;
    }

    /// Idempotently installs a sponsor-supplied Belko implant into a Phase I contract prisoner.
    /// Never duplicates implants and never removes or replaces the Head body part.
    public static HediffComp_BelkoImplant EnsureContractImplant(Pawn pawn, bool startSuspended = true)
    {
        if (pawn?.health?.hediffSet == null || BelkoDefOf.BRW_BelkoImplant == null)
        {
            return null;
        }

        HediffComp_BelkoImplant existing = GetImplantComp(pawn);
        if (existing != null)
        {
            existing.isContractSupplied = true;
            if (startSuspended && existing.state == BelkoImplantState.Dormant)
            {
                existing.BeginTransportSuspension();
            }
            return existing;
        }

        BodyPartRecord head = pawn.health.hediffSet
            .GetNotMissingParts(BodyPartHeight.Undefined, BodyPartDepth.Undefined, null, null)
            .FirstOrDefault(part => part.def == BodyPartDefOf.Head);
        if (head == null)
        {
            return null;
        }

        Hediff hediff = HediffMaker.MakeHediff(BelkoDefOf.BRW_BelkoImplant, pawn, head);
        pawn.health.AddHediff(hediff, head);

        HediffComp_BelkoImplant comp = (hediff as HediffWithComps)?.TryGetComp<HediffComp_BelkoImplant>();
        if (comp != null)
        {
            comp.isContractSupplied = true;
            if (startSuspended)
            {
                comp.BeginTransportSuspension();
            }
            else if (pawn.IsPrisonerOfColony)
            {
                comp.SetArmed();
            }
            else
            {
                comp.SetDormant();
            }
        }

        return comp;
    }

    /// Applies or refreshes non-lethal Belko neurological incapacitation.
    public static void ApplyNeurologicalIncapacitation(Pawn pawn, float severity = 1.0f)
    {
        if (pawn?.health?.hediffSet == null || BelkoDefOf.BRW_BelkoIncapacitation == null)
        {
            return;
        }

        Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(BelkoDefOf.BRW_BelkoIncapacitation);
        if (existing != null)
        {
            if (existing.Severity < severity)
            {
                existing.Severity = severity;
            }
            return;
        }

        Hediff incap = HediffMaker.MakeHediff(BelkoDefOf.BRW_BelkoIncapacitation, pawn);
        incap.Severity = severity;
        pawn.health.AddHediff(incap);
    }

    /// Removes temporary Belko neurological incapacitation cleanly.
    public static void ClearNeurologicalIncapacitation(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null || BelkoDefOf.BRW_BelkoIncapacitation == null)
        {
            return;
        }

        Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(BelkoDefOf.BRW_BelkoIncapacitation);
        if (existing != null)
        {
            pawn.health.RemoveHediff(existing);
        }
    }

    /// Drops a fleeing Belko-implanted prisoner into a multi-day catatonic breakdown
    /// to prevent map-edge escape. Returns true if a new breakdown was applied.
    public static bool ApplyMapEdgeCatatonicBreakdown(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null || pawn.Dead)
        {
            return false;
        }

        HediffDef catatonicDef = HediffDefOf.CatatonicBreakdown
            ?? DefDatabase<HediffDef>.GetNamedSilentFail("CatatonicBreakdown");

        bool newlyApplied = false;
        if (catatonicDef != null)
        {
            Hediff existing = pawn.health.hediffSet.GetFirstHediffOfDef(catatonicDef);
            if (existing == null)
            {
                Hediff breakdown = HediffMaker.MakeHediff(catatonicDef, pawn);
                HediffComp_Disappears disappears = breakdown.TryGetComp<HediffComp_Disappears>();
                if (disappears != null && disappears.ticksToDisappear < 2 * GenDate.TicksPerDay)
                {
                    disappears.ticksToDisappear = Rand.RangeInclusive(2 * GenDate.TicksPerDay, 5 * GenDate.TicksPerDay);
                }

                pawn.health.AddHediff(breakdown);
                newlyApplied = true;
            }
        }
        else if (!pawn.Downed)
        {
            ApplyNeurologicalIncapacitation(pawn, 1.0f);
            newlyApplied = true;
        }

        pawn.jobs?.EndCurrentJob(JobCondition.InterruptForced);
        if (pawn.InMentalState)
        {
            pawn.mindState?.mentalStateHandler?.Reset();
        }

        if (newlyApplied)
        {
            if (pawn.Spawned && pawn.Map != null && pawn.Position.InBounds(pawn.Map))
            {
                FleckMaker.ThrowMicroSparks(pawn.DrawPos, pawn.Map);
                FleckMaker.ThrowSmoke(pawn.DrawPos, pawn.Map, 0.8f);
            }

            Messages.Message(
                "Belko_Message_MapEdgeCatatonicShutdown".Translate(pawn.LabelShort),
                pawn,
                MessageTypeDefOf.NegativeEvent);
        }

        return newlyApplied;
    }

    /// Determines whether removing a contract prisoner's Belko implant is genuinely medically
    /// necessary to preserve the prisoner's life (e.g., severe life-threatening brain injury/disease).
    public static bool IsMedicallyNecessaryToRemove(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null)
        {
            return false;
        }

        BodyPartRecord brain = pawn.health.hediffSet.GetBrain();
        if (brain == null)
        {
            return false;
        }

        float brainHealthPct = pawn.health.hediffSet.GetPartHealth(brain) / brain.def.GetMaxHealth(pawn);
        if (brainHealthPct <= 0.35f)
        {
            return true;
        }

        List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
        for (int i = 0; i < hediffs.Count; i++)
        {
            Hediff h = hediffs[i];
            if (h != null &&
                h.Part == brain &&
                h.def != BelkoDefOf.BRW_BelkoImplant &&
                h.def.isBad &&
                (h.def.lethalSeverity > 0f || h.Bleeding))
            {
                return true;
            }
        }

        return false;
    }
}
