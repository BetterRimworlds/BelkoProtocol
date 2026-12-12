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

using RimWorld;
using Verse;
using Verse.AI;

namespace BetterRimworlds.BelkoProtocol;

[DefOf]
public static class BelkoDefOf
{
    // Phase I
    public static QuestScriptDef Belko_PenalColony;
    public static DutyDef Belko_LiberatePrisoners;
    public static DutyDef Belko_CivilianExtractionEscort;
    public static JobDef Belko_EscortPrisonerToExtraction;

    // Phase II
    public static HediffDef BRW_BelkoImplant;
    public static HediffDef BRW_BelkoIncapacitation;
    public static RecipeDef BRW_InstallBelkoImplant;
    public static RecipeDef BRW_RemoveBelkoImplant;
    public static ResearchProjectDef BRW_BelkoProtocol;
    public static ThoughtDef BRW_BelkoOutdoorFreedom;
    public static ThoughtDef BRW_BelkoReducedSentenceHardLabor;
    public static ThoughtDef BRW_BelkoCleanedPollution;
    public static MainButtonDef BRW_BelkoPrisoners;

    static BelkoDefOf()
    {
        DefOfHelper.EnsureInitializedInCtor(typeof(BelkoDefOf));
    }
}
