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

/// Individual prisoner dialog for configuring authorized Belko labor permissions and priorities.
/// Completely independent of vanilla prisoner interaction modes (including Hemogen Farm).
public class Dialog_BelkoPrisonerLabor : Window
{
    private readonly Pawn pawn;

    public override Vector2 InitialSize => new Vector2(440f, 430f);

    public Dialog_BelkoPrisonerLabor(Pawn pawn)
    {
        this.pawn = pawn;
        doCloseX = true;
        closeOnClickedOutside = true;
        absorbInputAroundWindow = true;
    }

    public override void DoWindowContents(Rect inRect)
    {
        if (pawn == null || pawn.Dead || !pawn.Spawned || pawn.Map == null || !BelkoImplantUtility.HasImplant(pawn))
        {
            Close();
            return;
        }

        MapComponent_BelkoPrisonerManager mgr = pawn.Map.GetComponent<MapComponent_BelkoPrisonerManager>();
        if (mgr == null)
        {
            Close();
            return;
        }

        LaborSettings settings = mgr.GetOrCreateLaborSettings(pawn);

        Listing_Standard listing = new Listing_Standard();
        listing.Begin(inRect);

        Text.Font = GameFont.Medium;
        listing.Label($"Belko Labor — {pawn.LabelShortCap}");
        Text.Font = GameFont.Small;

        string population = ContractUtility.IsContractPrisoner(pawn)
            ? "Phase I contract prisoner"
            : "Ordinary colony prisoner";
        GUI.color = ColoredText.SubtleGrayColor;
        listing.Label($"{population} • Independent of prisoner interaction mode");
        GUI.color = Color.white;
        listing.GapLine();

        listing.CheckboxLabeled("Labor enabled", ref settings.laborEnabled);
        listing.Gap(6f);

        for (int i = 0; i < LaborUtility.AllCategories.Length; i++)
        {
            BelkoLaborCategory cat = LaborUtility.AllCategories[i];
            Rect row = listing.GetRect(30f);
            Rect labelRect = new Rect(row.x, row.y, row.width - 130f, row.height);
            Rect btnRect = new Rect(row.xMax - 120f, row.y + 2f, 120f, row.height - 4f);

            TextAnchor prevAnchor = Text.Anchor;
            Text.Anchor = TextAnchor.MiddleLeft;
            Widgets.Label(labelRect, LaborSettings.GetCategoryLabel(cat));
            Text.Anchor = prevAnchor;

            BelkoLaborPriority prio = settings.GetPriority(cat);
            Color prevColor = GUI.color;
            GUI.color = GetPriorityColor(prio);
            if (Widgets.ButtonText(btnRect, prio.ToString()))
            {
                settings.CyclePriority(cat);
            }
            GUI.color = prevColor;

            listing.Gap(2f);
        }

        listing.GapLine();

        Rect footer = listing.GetRect(32f);
        Rect adminBtn = new Rect(footer.x, footer.y, 210f, 30f);
        Rect closeBtn = new Rect(footer.xMax - 100f, footer.y, 100f, 30f);

        if (Widgets.ButtonText(adminBtn, "Open Map Administration"))
        {
            Close();
            if (BelkoDefOf.BRW_BelkoPrisoners != null)
            {
                Find.MainTabsRoot.SetCurrentTab(BelkoDefOf.BRW_BelkoPrisoners);
            }
        }

        if (Widgets.ButtonText(closeBtn, "Close"))
        {
            Close();
        }

        listing.End();
    }

    internal static Color GetPriorityColor(BelkoLaborPriority prio)
    {
        return prio switch
        {
            BelkoLaborPriority.High => new Color(0.45f, 0.95f, 0.50f),
            BelkoLaborPriority.Normal => Color.white,
            BelkoLaborPriority.Low => new Color(0.75f, 0.80f, 0.95f),
            _ => new Color(0.55f, 0.55f, 0.55f)
        };
    }
}
