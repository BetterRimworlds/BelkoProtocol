/*
 * This file is part of BetterRimworlds.BelkoProtocol, a Better Rimworlds Project.
 *
 * Copyright © 2026 Theodore R. Smith
 * Author: Theodore R. Smith <hopeseekr@gmail.com>
 *   GPG Fingerprint: D8EA 6E4D 5952 159D 7759  2BB4 EEB6 CE72 F441 EC41
 *   https://github.com/BetterRimworlds/BetterRimworlds.BelkoProtocol
 *
 * This file is licensed under the MIT License.
 */

using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

public class Settings : ModSettings
{
    public bool debugMode = false;

    // Phase I: Initial balancing weights for pirate liberation raid counts (0, 1, 2, 3 raids).
    // Default distribution: 60% / 30% / 8% / 2%.
    public int liberationRaidWeight0 = 60;
    public int liberationRaidWeight1 = 30;
    public int liberationRaidWeight2 = 8;
    public int liberationRaidWeight3 = 2;

    // Phase II: Implant, confinement, and labor balancing parameters.
    public int outdoorFreedomMoodBonus = 15;
    public int firstStageGraceSeconds = 60;
    public int terminalBoundaryToleranceCells = 5;
    public int manualIncapacitationHours = 1;
    public bool prisonerLaborEnabled = true;
    public bool pollutionCleanupLaborEnabled = true;
    public bool terminalEnforcementEnabled = true;

    private Vector2 scrollPos = Vector2.zero;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref debugMode, "brw.BetterRimworlds.BelkoProtocol.debugMode", false);
        Scribe_Values.Look(ref liberationRaidWeight0, "brw.BetterRimworlds.BelkoProtocol.raidWeight0", 60);
        Scribe_Values.Look(ref liberationRaidWeight1, "brw.BetterRimworlds.BelkoProtocol.raidWeight1", 30);
        Scribe_Values.Look(ref liberationRaidWeight2, "brw.BetterRimworlds.BelkoProtocol.raidWeight2", 8);
        Scribe_Values.Look(ref liberationRaidWeight3, "brw.BetterRimworlds.BelkoProtocol.raidWeight3", 2);

        Scribe_Values.Look(ref outdoorFreedomMoodBonus, "brw.BetterRimworlds.BelkoProtocol.outdoorMood", 15);
        Scribe_Values.Look(ref firstStageGraceSeconds, "brw.BetterRimworlds.BelkoProtocol.graceSeconds", 60);
        Scribe_Values.Look(ref terminalBoundaryToleranceCells, "brw.BetterRimworlds.BelkoProtocol.terminalTolerance", 5);
        Scribe_Values.Look(ref manualIncapacitationHours, "brw.BetterRimworlds.BelkoProtocol.manualIncapHours", 1);
        Scribe_Values.Look(ref prisonerLaborEnabled, "brw.BetterRimworlds.BelkoProtocol.laborEnabled", true);
        Scribe_Values.Look(ref pollutionCleanupLaborEnabled, "brw.BetterRimworlds.BelkoProtocol.pollutionLaborEnabled", true);
        Scribe_Values.Look(ref terminalEnforcementEnabled, "brw.BetterRimworlds.BelkoProtocol.terminalEnabled", true);
    }

    public int RollLiberationRaidCount()
    {
        int w0 = Mathf.Max(0, liberationRaidWeight0);
        int w1 = Mathf.Max(0, liberationRaidWeight1);
        int w2 = Mathf.Max(0, liberationRaidWeight2);
        int w3 = Mathf.Max(0, liberationRaidWeight3);
        int total = w0 + w1 + w2 + w3;
        if (total <= 0)
        {
            return 0;
        }

        int roll = Rand.Range(0, total);
        if (roll < w0) return 0;
        roll -= w0;
        if (roll < w1) return 1;
        roll -= w1;
        if (roll < w2) return 2;
        return 3;
    }

    public void DoSettingsWindowContents(Rect inRect)
    {
        Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, 640f);
        Widgets.BeginScrollView(inRect, ref scrollPos, viewRect);

        Listing_Standard listing = new Listing_Standard();
        listing.Begin(viewRect);

        listing.CheckboxLabeled("Belko_Settings_DebugMode".Translate(), ref debugMode);
        listing.GapLine();

        // Phase II settings
        listing.Label("Belko_Settings_Phase2Header".Translate());
        listing.Gap(4f);

        outdoorFreedomMoodBonus = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_OutdoorMood".Translate()}: +{outdoorFreedomMoodBonus}",
            outdoorFreedomMoodBonus, 0f, 30f));

        firstStageGraceSeconds = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_GraceSeconds".Translate()}: {firstStageGraceSeconds}s",
            firstStageGraceSeconds, 5f, 300f));

        terminalBoundaryToleranceCells = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_TerminalTolerance".Translate()}: {terminalBoundaryToleranceCells}",
            terminalBoundaryToleranceCells, 1f, 30f));

        manualIncapacitationHours = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_ManualIncapHours".Translate()}: {manualIncapacitationHours}h",
            manualIncapacitationHours, 1f, 24f));

        listing.CheckboxLabeled("Belko_Settings_LaborEnabled".Translate(), ref prisonerLaborEnabled);
        listing.CheckboxLabeled("Belko_Settings_PollutionLaborEnabled".Translate(), ref pollutionCleanupLaborEnabled);
        listing.CheckboxLabeled("Belko_Settings_TerminalEnabled".Translate(), ref terminalEnforcementEnabled);

        listing.GapLine();

        // Phase I settings
        listing.Label("Belko_Settings_RaidHeader".Translate());
        listing.Gap(4f);

        liberationRaidWeight0 = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_Raid0".Translate()}: {liberationRaidWeight0}",
            liberationRaidWeight0, 0f, 100f));
        liberationRaidWeight1 = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_Raid1".Translate()}: {liberationRaidWeight1}",
            liberationRaidWeight1, 0f, 100f));
        liberationRaidWeight2 = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_Raid2".Translate()}: {liberationRaidWeight2}",
            liberationRaidWeight2, 0f, 100f));
        liberationRaidWeight3 = Mathf.RoundToInt(listing.SliderLabeled(
            $"{"Belko_Settings_Raid3".Translate()}: {liberationRaidWeight3}",
            liberationRaidWeight3, 0f, 100f));

        listing.Gap(8f);
        if (listing.ButtonText("Belko_Settings_ResetDefaults".Translate()))
        {
            liberationRaidWeight0 = 60;
            liberationRaidWeight1 = 30;
            liberationRaidWeight2 = 8;
            liberationRaidWeight3 = 2;

            outdoorFreedomMoodBonus = 15;
            firstStageGraceSeconds = 60;
            terminalBoundaryToleranceCells = 5;
            manualIncapacitationHours = 1;
            prisonerLaborEnabled = true;
            pollutionCleanupLaborEnabled = true;
            terminalEnforcementEnabled = true;
        }

        listing.End();
        Widgets.EndScrollView();

        BelkoProtocol.Settings = this;
    }
}
