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
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Configurable 24-hour map-wide prisoner schedule.
/// Default schedule (Section 12.6):
///   00:00-06:00 Sleep
///   06:00-08:00 Anything
///   08:00-12:00 Work
///   12:00-14:00 Anything
///   14:00-18:00 Work
///   18:00-22:00 Recreation (Joy)
///   22:00-24:00 Sleep
public class LaborScheduler : IExposable
{
    private List<TimeAssignmentDef> hours = new List<TimeAssignmentDef>(24);

    public LaborScheduler()
    {
        ResetToDefaults();
    }

    public void EnsureInitialized()
    {
        if (hours == null || hours.Count != 24)
        {
            ResetToDefaults();
        }
    }

    public void ResetToDefaults()
    {
        hours ??= new List<TimeAssignmentDef>(24);
        hours.Clear();

        for (int h = 0; h < 24; h++)
        {
            if (h < 6 || h >= 22)
            {
                hours.Add(TimeAssignmentDefOf.Sleep);
            }
            else if ((h >= 8 && h < 12) || (h >= 14 && h < 18))
            {
                hours.Add(TimeAssignmentDefOf.Work);
            }
            else if (h >= 18 && h < 22)
            {
                hours.Add(TimeAssignmentDefOf.Joy);
            }
            else
            {
                hours.Add(TimeAssignmentDefOf.Anything);
            }
        }
    }

    public TimeAssignmentDef GetAssignment(int hour)
    {
        EnsureInitialized();
        if (hour < 0 || hour >= 24)
        {
            return TimeAssignmentDefOf.Anything;
        }

        return hours[hour] ?? TimeAssignmentDefOf.Anything;
    }

    public TimeAssignmentDef GetCurrentAssignment(Map map)
    {
        if (map == null)
        {
            return TimeAssignmentDefOf.Anything;
        }

        int hour = GenLocalDate.HourOfDay(map);
        return GetAssignment(hour);
    }

    public void SetAssignment(int hour, TimeAssignmentDef assignment)
    {
        EnsureInitialized();
        if (hour < 0 || hour >= 24 || assignment == null)
        {
            return;
        }

        hours[hour] = assignment;
    }

    public TimeAssignmentDef CycleAssignment(int hour)
    {
        TimeAssignmentDef cur = GetAssignment(hour);
        TimeAssignmentDef next;
        if (cur == TimeAssignmentDefOf.Sleep)
        {
            next = TimeAssignmentDefOf.Anything;
        }
        else if (cur == TimeAssignmentDefOf.Anything)
        {
            next = TimeAssignmentDefOf.Work;
        }
        else if (cur == TimeAssignmentDefOf.Work)
        {
            next = TimeAssignmentDefOf.Joy;
        }
        else
        {
            next = TimeAssignmentDefOf.Sleep;
        }

        SetAssignment(hour, next);
        return next;
    }

    public void ExposeData()
    {
        Scribe_Collections.Look(ref hours, "hours", LookMode.Def);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            EnsureInitialized();
        }
    }
}
