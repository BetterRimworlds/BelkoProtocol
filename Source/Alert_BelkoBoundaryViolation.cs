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
using RimWorld.Planet;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Negative critical alert identifying Belko-implanted prisoners currently violating
/// their authorized Prisoner Area boundary across all maps (Section 10.5).
/// Selecting the alert locates or cycles through affected prisoners.
public class Alert_BelkoBoundaryViolation : Alert_Critical
{
    private readonly List<GlobalTargetInfo> culpritTargets = new List<GlobalTargetInfo>();
    private readonly List<Pawn> violatingPawns = new List<Pawn>();

    public Alert_BelkoBoundaryViolation()
    {
        defaultLabel = "Belko boundary violation";
        defaultPriority = AlertPriority.Critical;
    }

    public override string GetLabel()
    {
        RefreshCulprits();
        if (violatingPawns.Count <= 1)
        {
            return "Belko_Alert_BoundaryViolationLabel".Translate();
        }

        return "Belko_Alert_BoundaryViolationLabelPlural".Translate(violatingPawns.Count);
    }

    public override TaggedString GetExplanation()
    {
        RefreshCulprits();
        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"{violatingPawns.Count} implanted {(violatingPawns.Count == 1 ? "prisoner is" : "prisoners are")} outside the authorized Belko Prisoner Area:");
        sb.AppendLine();

        for (int i = 0; i < violatingPawns.Count; i++)
        {
            Pawn p = violatingPawns[i];
            if (p == null)
            {
                continue;
            }

            HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(p);
            string stateLabel = comp?.GetHumanReadableState() ?? "Violation";
            string mapLabel = p.Map?.Parent?.LabelCap ?? "Unknown map";
            sb.AppendLine($"  • {p.LabelShort} — {stateLabel} ({mapLabel})");
        }

        sb.AppendLine();
        sb.Append("Retrieve violating prisoners or expand the Prisoner Area before neurological incapacitation or terminal enforcement occurs.");
        return sb.ToString();
    }

    public override AlertReport GetReport()
    {
        RefreshCulprits();
        if (culpritTargets.Count == 0)
        {
            return AlertReport.Inactive;
        }

        return AlertReport.CulpritsAre(culpritTargets);
    }

    private void RefreshCulprits()
    {
        culpritTargets.Clear();
        violatingPawns.Clear();

        List<Map> maps = Find.Maps;
        if (maps == null)
        {
            return;
        }

        for (int m = 0; m < maps.Count; m++)
        {
            Map map = maps[m];
            if (map == null || !map.IsPlayerHome)
            {
                continue;
            }

            MapComponent_BelkoPrisonerManager mgr = map.GetComponent<MapComponent_BelkoPrisonerManager>();
            if (mgr == null)
            {
                continue;
            }

            List<Pawn> violators = mgr.GetViolatingPrisonersCached();
            for (int i = 0; i < violators.Count; i++)
            {
                Pawn p = violators[i];
                if (p != null && p.Spawned && !p.Dead)
                {
                    violatingPawns.Add(p);
                    culpritTargets.Add(p);
                }
            }
        }
    }
}
