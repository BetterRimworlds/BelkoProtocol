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
using System.Text;
using RimWorld;
using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Persistent operational controller attached to the permanent BRW_BelkoImplant Hediff.
/// Stores implant state, boundary-violation tracking, manual incapacitation, and
/// authorized transportation suspension without ever adding/removing the implant Hediff.
public class HediffComp_BelkoImplant : HediffComp
{
    private const int BoundaryCheckIntervalTicks = 30; // 0.5 game seconds, staggered per pawn

    public BelkoImplantState state = BelkoImplantState.Dormant;
    public bool isContractSupplied;

    // Boundary violation tracking
    public int violationStartTick = -1;
    public bool violationNotified;
    public bool terminalExecuted;

    // Temporary manual incapacitation & authorized transportation suspension
    public int manualIncapacitationUntilTick = -1;
    public int transportSuspendedUntilTick = -1;

    // Tracks if the player recently shrank the Prisoner Area directly out from under this pawn
    public int areaShrinkAttributionTick = -1;

    public bool IsViolatingBoundary => violationStartTick >= 0;

    public bool IsManuallyIncapacitated =>
        manualIncapacitationUntilTick > 0 &&
        Find.TickManager != null &&
        Find.TickManager.TicksGame < manualIncapacitationUntilTick;

    public override string CompLabelInBracketsExtra
    {
        get
        {
            if (IsManuallyIncapacitated)
            {
                return "Manual Hold";
            }

            return state switch
            {
                BelkoImplantState.Dormant => "Dormant",
                BelkoImplantState.Armed => IsViolatingBoundary ? "Boundary Warning" : "Armed",
                BelkoImplantState.Incapacitating => "Incapacitating",
                BelkoImplantState.TerminalViolation => "Terminal",
                BelkoImplantState.TransportSuspension => "Transport",
                _ => null
            };
        }
    }

    public override string CompTipStringExtra
    {
        get
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine($"Status: {GetHumanReadableState()}");
            sb.AppendLine(isContractSupplied
                ? "Origin: Sponsor-supplied (contract property)"
                : "Origin: Colony-manufactured");

            int now = Find.TickManager?.TicksGame ?? 0;
            if (IsManuallyIncapacitated)
            {
                int rem = Mathf.Max(0, manualIncapacitationUntilTick - now);
                sb.AppendLine($"Manual incapacitation remaining: {rem.ToStringTicksToPeriod()}");
            }
            else if (transportSuspendedUntilTick > now)
            {
                int rem = transportSuspendedUntilTick - now;
                sb.AppendLine($"Transport suspension remaining: {rem.ToStringTicksToPeriod()}");
            }

            return sb.ToString().TrimEnd();
        }
    }

    public string GetHumanReadableState()
    {
        if (IsManuallyIncapacitated)
        {
            return "Temporary incapacitation";
        }

        return state switch
        {
            BelkoImplantState.Dormant => "Dormant",
            BelkoImplantState.Armed => IsViolatingBoundary ? "Armed (boundary warning)" : "Armed",
            BelkoImplantState.Incapacitating => "Incapacitating",
            BelkoImplantState.TerminalViolation => "Terminal violation",
            BelkoImplantState.TransportSuspension => "Transport suspension",
            _ => state.ToString()
        };
    }

    public void SetDormant()
    {
        state = BelkoImplantState.Dormant;
        ClearViolation();
        CancelManualIncapacitation();
        transportSuspendedUntilTick = -1;
    }

    public void SetArmed()
    {
        state = BelkoImplantState.Armed;
        transportSuspendedUntilTick = -1;
        ClearViolation();
        BelkoForbidPatchManager.EnsurePatched();
    }

    public void BeginTransportSuspension(int durationTicks = -1)
    {
        state = BelkoImplantState.TransportSuspension;
        ClearViolation();
        // Without a timer, the boundary check re-arms once transport has ended
        // and the prisoner is inside the area. Do not create an indefinite hold.
        transportSuspendedUntilTick = durationTicks > 0 && Find.TickManager != null
            ? Find.TickManager.TicksGame + durationTicks
            : -1;
    }

    public void ClearViolation()
    {
        violationStartTick = -1;
        violationNotified = false;
        terminalExecuted = false;
        if (state == BelkoImplantState.Incapacitating)
        {
            state = BelkoImplantState.Armed;
            BelkoForbidPatchManager.EnsurePatched();
        }
    }

    public void TriggerManualIncapacitation(int durationTicks)
    {
        if (Pawn == null || Pawn.Dead || Find.TickManager == null)
        {
            return;
        }

        int now = Find.TickManager.TicksGame;
        manualIncapacitationUntilTick = now + Mathf.Max(GenDate.TicksPerHour / 4, durationTicks);
        ClearViolation();
        state = BelkoImplantState.TransportSuspension;

        Pawn.jobs?.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);
        BelkoImplantUtility.ApplyNeurologicalIncapacitation(Pawn, 1.0f);
    }

    public void CancelManualIncapacitation()
    {
        manualIncapacitationUntilTick = -1;
        if (Pawn != null && !Pawn.Dead)
        {
            BelkoImplantUtility.ClearNeurologicalIncapacitation(Pawn);
            if (state == BelkoImplantState.TransportSuspension &&
                !TransportUtility.IsTransportSuspended(Pawn))
            {
                state = Pawn.IsPrisonerOfColony ? BelkoImplantState.Armed : BelkoImplantState.Dormant;
                if (state == BelkoImplantState.Armed)
                {
                    BelkoForbidPatchManager.EnsurePatched();
                }
            }
        }
    }

    public void MarkAreaShrunkAroundPawn(int tick)
    {
        areaShrinkAttributionTick = tick;
    }

    public override void CompPostTick(ref float severityAdjustment)
    {
        base.CompPostTick(ref severityAdjustment);

        Pawn pawn = Pawn;
        if (pawn == null || pawn.Dead)
        {
            return;
        }

        int now = Find.TickManager.TicksGame;
        if ((now + pawn.thingIDNumber) % BoundaryCheckIntervalTicks != 0)
        {
            return;
        }

        BelkoBoundaryUtility.EvaluatePawnBoundary(pawn, this);

        // Preserve medical-rest interruptions and stop labor if health drops below work requirements.
        if (state == BelkoImplantState.Armed &&
            pawn.Spawned &&
            !pawn.Downed &&
            pawn.IsPrisonerOfColony &&
            pawn.CurJob != null &&
            pawn.CurJobDef != JobDefOf.LayDown &&
            pawn.CurJobDef != JobDefOf.Ingest &&
            (HealthAIUtility.ShouldSeekMedicalRest(pawn) ||
             (LaborUtility.IsLaborWorkGiver(pawn.CurJob.workGiverDef) &&
              !LaborUtility.MeetsLaborHealthThresholds(pawn, out _))))
        {
            pawn.jobs?.EndCurrentJob(Verse.AI.JobCondition.InterruptForced);
        }
    }

    public override void Notify_PawnDied(DamageInfo? dinfo, Hediff culprit = null)
    {
        base.Notify_PawnDied(dinfo, culprit);
        ClearViolation();
        manualIncapacitationUntilTick = -1;
        state = BelkoImplantState.Dormant;
    }

    public override IEnumerable<Gizmo> CompGetGizmos()
    {
        Pawn pawn = Pawn;
        if (pawn == null || !pawn.Spawned || pawn.Dead || !pawn.IsPrisonerOfColony)
        {
            yield break;
        }

        Map map = pawn.Map;
        if (map == null || !map.IsPlayerHome)
        {
            yield break;
        }

        // 1. View / Expand Prisoner Area
        yield return new Command_Action
        {
            defaultLabel = "Belko_Gizmo_ViewAreaLabel".Translate(),
            defaultDesc = "Belko_Gizmo_ViewAreaDesc".Translate(),
            icon = TexCommand.ToggleVent,
            action = () =>
            {
                Area_Allowed area = BelkoBoundaryUtility.GetOrCreatePrisonerArea(map);
                if (area != null)
                {
                    Designator_AreaAllowed.selectedArea = area;
                    Find.DesignatorManager.Select(new Designator_AreaAllowedExpand());
                }
            }
        };

        // 2. Temporarily incapacitate / cancel incapacitation
        int hours = BelkoProtocol.Settings?.manualIncapacitationHours ?? 1;
        if (IsManuallyIncapacitated)
        {
            yield return new Command_Action
            {
                defaultLabel = "Belko_Gizmo_CancelIncapLabel".Translate(),
                defaultDesc = "Belko_Gizmo_CancelIncapDesc".Translate(),
                icon = TexCommand.ForbidOff,
                action = CancelManualIncapacitation
            };
        }
        else
        {
            yield return new Command_Action
            {
                defaultLabel = "Belko_Gizmo_TempIncapLabel".Translate(),
                defaultDesc = "Belko_Gizmo_TempIncapDesc".Translate(hours),
                icon = TexCommand.PauseCaravan,
                action = () => TriggerManualIncapacitation(hours * GenDate.TicksPerHour)
            };
        }

        // 3. Configure individual labor permissions
        yield return new Command_Action
        {
            defaultLabel = "Belko_Gizmo_LaborLabel".Translate(),
            defaultDesc = "Belko_Gizmo_LaborDesc".Translate(),
            icon = TexCommand.RearmTrap,
            action = () => Find.WindowStack.Add(new Dialog_BelkoPrisonerLabor(pawn))
        };

        // 4. Open Map-wide Belko Administration window
        yield return new Command_Action
        {
            defaultLabel = "Belko_Gizmo_AdminLabel".Translate(),
            defaultDesc = "Belko_Gizmo_AdminDesc".Translate(),
            icon = TexCommand.GatherSpotActive,
            action = () =>
            {
                if (BelkoDefOf.BRW_BelkoPrisoners != null)
                {
                    Find.MainTabsRoot.SetCurrentTab(BelkoDefOf.BRW_BelkoPrisoners);
                }
            }
        };
    }

    public override void CompExposeData()
    {
        base.CompExposeData();

        Scribe_Values.Look(ref state, "belkoState", BelkoImplantState.Dormant);
        Scribe_Values.Look(ref isContractSupplied, "isContractSupplied", false);
        Scribe_Values.Look(ref violationStartTick, "violationStartTick", -1);
        Scribe_Values.Look(ref violationNotified, "violationNotified", false);
        Scribe_Values.Look(ref terminalExecuted, "terminalExecuted", false);
        Scribe_Values.Look(ref manualIncapacitationUntilTick, "manualIncapacitationUntilTick", -1);
        Scribe_Values.Look(ref transportSuspendedUntilTick, "transportSuspendedUntilTick", -1);
        // Ignore the obsolete manualTransportSuspension flag in old saves: automatic
        // delivery and surgery set it without ever clearing it.
        Scribe_Values.Look(ref areaShrinkAttributionTick, "areaShrinkAttributionTick", -1);
    }
}
