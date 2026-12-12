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
using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Map-wide Belko Protocol administration panel (Section 18.3).
/// Displays all implanted prisoners on the current map (distinguishing Phase I contract
/// prisoners from ordinary implanted prisoners), implant/boundary/medical status,
/// vanilla interaction modes (including Hemogen Farm), individual & bulk labor controls,
/// Prisoner Area controls, and the configurable 24-hour map-wide prisoner schedule.
public class MainTabWindow_BelkoPrisoners : MainTabWindow
{
    private Vector2 scrollPos = Vector2.zero;
    private readonly List<Pawn> implantedPrisoners = new List<Pawn>();

    public override Vector2 RequestedTabSize => new Vector2(1050f, 640f);

    public override void DoWindowContents(Rect inRect)
    {
        Map map = Find.CurrentMap;
        if (map == null || !map.IsPlayerHome)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(inRect, "Select a player settlement map to manage Belko Protocol prisoners.");
            Text.Anchor = TextAnchor.UpperLeft;
            return;
        }

        MapComponent_BelkoPrisonerManager mgr = map.GetComponent<MapComponent_BelkoPrisonerManager>();
        if (mgr == null)
        {
            return;
        }

        CollectImplantedPrisoners(map);

        float curY = inRect.y;

        // Header & Prisoner Area Controls
        Rect headerRect = new Rect(inRect.x, curY, inRect.width, 32f);
        DrawHeaderControls(headerRect, map, mgr);
        curY += 38f;

        // Map-wide 24-hour Prisoner Schedule Strip
        Rect scheduleRect = new Rect(inRect.x, curY, inRect.width, 44f);
        DrawScheduleStrip(scheduleRect, mgr);
        curY += 50f;

        // Bulk Labor Bar
        Rect bulkRect = new Rect(inRect.x, curY, inRect.width, 28f);
        DrawBulkControls(bulkRect, mgr);
        curY += 34f;

        // Table Header
        Rect tableHeaderRect = new Rect(inRect.x, curY, inRect.width - 16f, 26f);
        DrawTableHeader(tableHeaderRect);
        curY += 28f;

        // Scrollable Prisoner Rows
        Rect listOuter = new Rect(inRect.x, curY, inRect.width, inRect.yMax - curY);
        if (implantedPrisoners.Count == 0)
        {
            Text.Anchor = TextAnchor.MiddleCenter;
            GUI.color = ColoredText.SubtleGrayColor;
            Widgets.Label(listOuter, "No Belko-implanted prisoners on this map.");
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return;
        }

        float rowHeight = 32f;
        Rect viewRect = new Rect(0f, 0f, listOuter.width - 16f, implantedPrisoners.Count * rowHeight + 4f);
        Widgets.BeginScrollView(listOuter, ref scrollPos, viewRect);

        for (int i = 0; i < implantedPrisoners.Count; i++)
        {
            Pawn p = implantedPrisoners[i];
            Rect rowRect = new Rect(0f, i * rowHeight, viewRect.width, rowHeight);
            if (i % 2 == 1)
            {
                Widgets.DrawAltRect(rowRect);
            }

            DrawPrisonerRow(rowRect, p, mgr);
        }

        Widgets.EndScrollView();
    }

    private void CollectImplantedPrisoners(Map map)
    {
        implantedPrisoners.Clear();
        List<Pawn> prisoners = map.mapPawns?.PrisonersOfColonySpawned;
        if (prisoners == null)
        {
            return;
        }

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null && !p.Dead && BelkoImplantUtility.HasImplant(p))
            {
                implantedPrisoners.Add(p);
            }
        }
    }

    private void DrawHeaderControls(Rect rect, Map map, MapComponent_BelkoPrisonerManager mgr)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(rect.x, rect.y, 300f, rect.height), $"Belko Prisoners ({implantedPrisoners.Count})");
        Text.Font = GameFont.Small;

        float x = rect.xMax;

        // Regenerate default area
        x -= 130f;
        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 126f, 28f), "Reset Area"))
        {
            mgr.RegenerateDefaultPrisonerArea();
            Messages.Message("Regenerated default Belko Prisoner Area from prison rooms.", MessageTypeDefOf.NeutralEvent, historical: false);
        }

        // Shrink area
        x -= 110f;
        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 106f, 28f), "Shrink Area"))
        {
            Area_Allowed area = mgr.EnsurePrisonerArea();
            if (area != null)
            {
                Designator_AreaAllowed.selectedArea = area;
                Find.DesignatorManager.Select(new Designator_AreaAllowedClear());
                Close();
            }
        }

        // Expand area
        x -= 110f;
        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 106f, 28f), "Expand Area"))
        {
            Area_Allowed area = mgr.EnsurePrisonerArea();
            if (area != null)
            {
                Designator_AreaAllowed.selectedArea = area;
                Find.DesignatorManager.Select(new Designator_AreaAllowedExpand());
                Close();
            }
        }

        // Toggle overlay
        x -= 136f;
        bool overlay = mgr.ShowOverlay;
        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 132f, 28f), overlay ? "Overlay: ON" : "Overlay: OFF"))
        {
            mgr.EnsurePrisonerArea();
            mgr.ShowOverlay = !overlay;
        }
    }

    private void DrawScheduleStrip(Rect rect, MapComponent_BelkoPrisonerManager mgr)
    {
        Text.Font = GameFont.Tiny;
        Widgets.Label(new Rect(rect.x, rect.y, 160f, 18f), "Map Prisoner Schedule (click hour to cycle):");

        if (Widgets.ButtonText(new Rect(rect.xMax - 110f, rect.y, 110f, 18f), "Default Schedule"))
        {
            mgr.Schedule.ResetToDefaults();
        }

        float cellWidth = rect.width / 24f;
        int currentHour = GenLocalDate.HourOfDay(Find.CurrentMap);

        for (int h = 0; h < 24; h++)
        {
            Rect cell = new Rect(rect.x + h * cellWidth, rect.y + 20f, cellWidth - 1f, 22f);
            TimeAssignmentDef ta = mgr.Schedule.GetAssignment(h);
            Widgets.DrawBoxSolid(cell, ta.color);

            if (h == currentHour)
            {
                Widgets.DrawBox(cell, 2);
            }

            Text.Anchor = TextAnchor.MiddleCenter;
            Widgets.Label(cell, h.ToString());
            Text.Anchor = TextAnchor.UpperLeft;

            if (Widgets.ButtonInvisible(cell))
            {
                mgr.Schedule.CycleAssignment(h);
            }

            TooltipHandler.TipRegion(cell, $"{h:00}:00 — {ta.LabelCap}");
        }

        Text.Font = GameFont.Small;
    }

    private void DrawBulkControls(Rect rect, MapComponent_BelkoPrisonerManager mgr)
    {
        float x = rect.x;
        Text.Anchor = TextAnchor.MiddleLeft;
        Widgets.Label(new Rect(x, rect.y, 85f, rect.height), "Bulk Labor:");
        Text.Anchor = TextAnchor.UpperLeft;
        x += 88f;

        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 84f, 24f), "Enable All"))
        {
            mgr.ApplyBulkLaborEnabled(true);
        }
        x += 88f;

        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 84f, 24f), "Disable All"))
        {
            mgr.ApplyBulkLaborEnabled(false);
        }
        x += 96f;

        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 130f, 24f), "Pollution: High"))
        {
            mgr.ApplyBulkLaborCategoryPriority(BelkoLaborCategory.PollutionCleanup, BelkoLaborPriority.High);
            mgr.ApplyBulkLaborCategoryPriority(BelkoLaborCategory.Hauling, BelkoLaborPriority.Normal);
        }
        x += 136f;

        if (Widgets.ButtonText(new Rect(x, rect.y + 2f, 118f, 24f), "All Normal"))
        {
            for (int i = 0; i < LaborUtility.AllCategories.Length; i++)
            {
                mgr.ApplyBulkLaborCategoryPriority(LaborUtility.AllCategories[i], BelkoLaborPriority.Normal);
            }
        }
    }

    private void DrawTableHeader(Rect rect)
    {
        Text.Font = GameFont.Tiny;
        GUI.color = ColoredText.SubtleGrayColor;
        float x = rect.x;

        Widgets.Label(new Rect(x, rect.y, 130f, rect.height), "Prisoner"); x += 130f;
        Widgets.Label(new Rect(x, rect.y, 70f, rect.height), "Type"); x += 70f;
        Widgets.Label(new Rect(x, rect.y, 110f, rect.height), "Implant"); x += 110f;
        Widgets.Label(new Rect(x, rect.y, 85f, rect.height), "Boundary"); x += 85f;
        Widgets.Label(new Rect(x, rect.y, 150f, rect.height), "Activity"); x += 150f;
        Widgets.Label(new Rect(x, rect.y, 130f, rect.height), "Interaction"); x += 130f;
        Widgets.Label(new Rect(x, rect.y, 44f, rect.height), "Work"); x += 44f;

        for (int i = 0; i < LaborUtility.AllCategories.Length; i++)
        {
            Widgets.Label(new Rect(x, rect.y, 48f, rect.height),
                LaborSettings.GetCategoryShortLabel(LaborUtility.AllCategories[i]));
            x += 48f;
        }

        GUI.color = Color.white;
        Text.Font = GameFont.Small;
        Widgets.DrawLineHorizontal(rect.x, rect.yMax - 1f, rect.width);
    }

    private void DrawPrisonerRow(Rect rect, Pawn p, MapComponent_BelkoPrisonerManager mgr)
    {
        Text.Font = GameFont.Tiny;
        Text.Anchor = TextAnchor.MiddleLeft;

        HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(p);
        LaborSettings labor = mgr.GetOrCreateLaborSettings(p);
        bool isContract = ContractUtility.IsContractPrisoner(p);
        bool inArea = BelkoBoundaryUtility.IsInAuthorizedArea(p);

        float x = rect.x;

        // Name (click to select & jump)
        Rect nameRect = new Rect(x, rect.y, 128f, rect.height);
        if (Widgets.ButtonInvisible(nameRect))
        {
            CameraJumper.TryJumpAndSelect(p);
        }
        Widgets.Label(nameRect, p.LabelShortCap);
        x += 130f;

        // Contract vs Ordinary badge
        GUI.color = isContract ? new Color(0.95f, 0.80f, 0.30f) : ColoredText.SubtleGrayColor;
        Widgets.Label(new Rect(x, rect.y, 68f, rect.height), isContract ? "Contract" : "Ordinary");
        GUI.color = Color.white;
        x += 70f;

        // Implant status
        Widgets.Label(new Rect(x, rect.y, 108f, rect.height), comp?.GetHumanReadableState() ?? "Unknown");
        x += 110f;

        // Boundary status
        bool violating = comp != null && comp.IsViolatingBoundary;
        GUI.color = violating
            ? Color.red
            : (inArea ? new Color(0.45f, 0.95f, 0.50f) : new Color(0.95f, 0.75f, 0.25f));
        Widgets.Label(new Rect(x, rect.y, 83f, rect.height), violating ? "VIOLATION" : (inArea ? "Authorized" : "Outside"));
        GUI.color = Color.white;
        x += 85f;

        // Current Activity / Medical note
        string activity = p.Downed
            ? "Downed / Medical"
            : (p.GetJobReport() ?? "Idle");
        Widgets.Label(new Rect(x, rect.y, 148f, rect.height), activity.Truncate(145f));
        x += 150f;

        // Vanilla Interaction Mode (+ Hemogen Farm indicator)
        string interaction = p.guest?.ExclusiveInteractionMode?.LabelCap.ToString() ?? "Maintain";
        if (BiotechIntegration.IsBiotechActive &&
            p.guest != null &&
            PrisonerInteractionModeDefOf.HemogenFarm != null &&
            p.guest.IsInteractionEnabled(PrisonerInteractionModeDefOf.HemogenFarm))
        {
            interaction += " + Hemogen";
        }
        Widgets.Label(new Rect(x, rect.y, 128f, rect.height), interaction.Truncate(125f));
        x += 130f;

        // Labor enabled toggle
        Widgets.Checkbox(new Vector2(x + 8f, rect.y + 4f), ref labor.laborEnabled, 22f);
        x += 44f;

        // Per-category priority buttons
        Text.Anchor = TextAnchor.MiddleCenter;
        for (int i = 0; i < LaborUtility.AllCategories.Length; i++)
        {
            BelkoLaborCategory cat = LaborUtility.AllCategories[i];
            BelkoLaborPriority prio = labor.GetPriority(cat);
            Rect btnRect = new Rect(x + 2f, rect.y + 4f, 44f, 24f);
            GUI.color = Dialog_BelkoPrisonerLabor.GetPriorityColor(prio);
            if (Widgets.ButtonText(btnRect, LaborSettings.GetPriorityShortLabel(prio)))
            {
                labor.CyclePriority(cat);
            }
            GUI.color = Color.white;
            x += 48f;
        }

        Text.Anchor = TextAnchor.UpperLeft;
        Text.Font = GameFont.Small;
    }
}
