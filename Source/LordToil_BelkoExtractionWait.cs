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

public class LordToil_BelkoExtractionWait : LordToil
{
    private IntVec3 rallySpot;

    public LordToil_BelkoExtractionWait(IntVec3 rallySpot)
    {
        this.rallySpot = rallySpot;
    }

    public override void UpdateAllDuties()
    {
        for (int i = 0; i < lord.ownedPawns.Count; i++)
        {
            Pawn p = lord.ownedPawns[i];
            if (p?.mindState != null)
            {
                p.mindState.duty = new PawnDuty(BelkoDefOf.Belko_CivilianExtractionEscort, rallySpot);
            }
        }
    }
}
