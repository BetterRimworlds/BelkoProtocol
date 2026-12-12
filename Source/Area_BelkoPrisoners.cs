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
using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Legacy Area subclass retained strictly for loading pre-fix saves without errors.
/// New Prisoner Areas are created as plain vanilla <see cref="Area_Allowed"/> instances
/// so disabling BelkoProtocol never breaks <see cref="AreaManager.ExposeData"/>.
/// Any legacy <see cref="Area_BelkoPrisoners"/> loaded from an older save is migrated
/// to a vanilla <see cref="Area_Allowed"/> on map load by
/// <see cref="MapComponent_BelkoPrisonerManager"/>.
public class Area_BelkoPrisoners : Area_Allowed
{
    public static readonly Color DefaultAreaColor = new Color(0.20f, 0.78f, 0.32f);

    public Area_BelkoPrisoners()
    {
    }

    public Area_BelkoPrisoners(AreaManager areaManager)
        : base(areaManager, "Belko_PrisonerAreaLabel".Translate())
    {
        SetColor(DefaultAreaColor);
    }

    public override string Label => "Belko_PrisonerAreaLabel".Translate();

    public override int ListPriority => 9000;

    public override bool AssignableAsAllowed() => true;
}
