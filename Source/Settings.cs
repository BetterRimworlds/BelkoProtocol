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

    // Initial balancing weights for pirate liberation raid counts (0, 1, 2, 3 raids).
    // Default distribution: 60% / 30% / 8% / 2%.
    public int liberationRaidWeight0 = 60;
    public int liberationRaidWeight1 = 30;
    public int liberationRaidWeight2 = 8;
    public int liberationRaidWeight3 = 2;

    public override void ExposeData()
    {
        Scribe_Values.Look(ref debugMode, "brw.BetterRimworlds.BelkoProtocol.debugMode", false);
        Scribe_Values.Look(ref liberationRaidWeight0, "brw.BetterRimworlds.BelkoProtocol.raidWeight0", 60);
        Scribe_Values.Look(ref liberationRaidWeight1, "brw.BetterRimworlds.BelkoProtocol.raidWeight1", 30);
        Scribe_Values.Look(ref liberationRaidWeight2, "brw.BetterRimworlds.BelkoProtocol.raidWeight2", 8);
        Scribe_Values.Look(ref liberationRaidWeight3, "brw.BetterRimworlds.BelkoProtocol.raidWeight3", 2);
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
        Listing_Standard listing = new Listing_Standard();
        listing.Begin(inRect);

        listing.CheckboxLabeled("Belko_Settings_DebugMode".Translate(), ref debugMode);
        listing.GapLine();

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
        }

        listing.End();

        BelkoProtocol.Settings = this;
    }
}
