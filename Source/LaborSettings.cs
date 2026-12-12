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

using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Per-prisoner labor permissions and priorities, completely independent of RimWorld's
/// vanilla prisoner interaction modes (including Hemogen Farm).
public class LaborSettings : IExposable
{
    public bool laborEnabled = true;

    public BelkoLaborPriority cleaning = BelkoLaborPriority.Normal;
    public BelkoLaborPriority pollutionCleanup = BelkoLaborPriority.High;
    public BelkoLaborPriority hauling = BelkoLaborPriority.Normal;
    public BelkoLaborPriority growing = BelkoLaborPriority.Normal;
    public BelkoLaborPriority plantCutting = BelkoLaborPriority.Normal;
    public BelkoLaborPriority basicLabor = BelkoLaborPriority.Low;

    public BelkoLaborPriority GetPriority(BelkoLaborCategory category)
    {
        return category switch
        {
            BelkoLaborCategory.Cleaning => cleaning,
            BelkoLaborCategory.PollutionCleanup => pollutionCleanup,
            BelkoLaborCategory.Hauling => hauling,
            BelkoLaborCategory.Growing => growing,
            BelkoLaborCategory.PlantCutting => plantCutting,
            BelkoLaborCategory.BasicLabor => basicLabor,
            _ => BelkoLaborPriority.Disabled
        };
    }

    public void SetPriority(BelkoLaborCategory category, BelkoLaborPriority priority)
    {
        switch (category)
        {
            case BelkoLaborCategory.Cleaning:
                cleaning = priority;
                break;
            case BelkoLaborCategory.PollutionCleanup:
                pollutionCleanup = priority;
                break;
            case BelkoLaborCategory.Hauling:
                hauling = priority;
                break;
            case BelkoLaborCategory.Growing:
                growing = priority;
                break;
            case BelkoLaborCategory.PlantCutting:
                plantCutting = priority;
                break;
            case BelkoLaborCategory.BasicLabor:
                basicLabor = priority;
                break;
        }
    }

    public BelkoLaborPriority CyclePriority(BelkoLaborCategory category)
    {
        BelkoLaborPriority current = GetPriority(category);
        BelkoLaborPriority next = current switch
        {
            BelkoLaborPriority.Disabled => BelkoLaborPriority.Low,
            BelkoLaborPriority.Low => BelkoLaborPriority.Normal,
            BelkoLaborPriority.Normal => BelkoLaborPriority.High,
            _ => BelkoLaborPriority.Disabled
        };
        SetPriority(category, next);
        return next;
    }

    public void ExposeData()
    {
        Scribe_Values.Look(ref laborEnabled, "laborEnabled", true);
        Scribe_Values.Look(ref cleaning, "cleaning", BelkoLaborPriority.Normal);
        Scribe_Values.Look(ref pollutionCleanup, "pollutionCleanup", BelkoLaborPriority.High);
        Scribe_Values.Look(ref hauling, "hauling", BelkoLaborPriority.Normal);
        Scribe_Values.Look(ref growing, "growing", BelkoLaborPriority.Normal);
        Scribe_Values.Look(ref plantCutting, "plantCutting", BelkoLaborPriority.Normal);
        Scribe_Values.Look(ref basicLabor, "basicLabor", BelkoLaborPriority.Low);
    }

    public static string GetCategoryLabel(BelkoLaborCategory category)
    {
        return category switch
        {
            BelkoLaborCategory.Cleaning => "Cleaning",
            BelkoLaborCategory.PollutionCleanup => "Pollution cleanup",
            BelkoLaborCategory.Hauling => "Hauling",
            BelkoLaborCategory.Growing => "Growing",
            BelkoLaborCategory.PlantCutting => "Plant cutting",
            BelkoLaborCategory.BasicLabor => "Basic labor",
            _ => category.ToString()
        };
    }

    public static string GetCategoryShortLabel(BelkoLaborCategory category)
    {
        return category switch
        {
            BelkoLaborCategory.Cleaning => "Clean",
            BelkoLaborCategory.PollutionCleanup => "Pollut.",
            BelkoLaborCategory.Hauling => "Haul",
            BelkoLaborCategory.Growing => "Grow",
            BelkoLaborCategory.PlantCutting => "Cut",
            BelkoLaborCategory.BasicLabor => "Basic",
            _ => category.ToString()
        };
    }

    public static string GetPriorityShortLabel(BelkoLaborPriority priority)
    {
        return priority switch
        {
            BelkoLaborPriority.Disabled => "-",
            BelkoLaborPriority.Low => "L",
            BelkoLaborPriority.Normal => "N",
            BelkoLaborPriority.High => "H",
            _ => "-"
        };
    }
}
