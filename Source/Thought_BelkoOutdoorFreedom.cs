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

namespace BetterRimworlds.BelkoProtocol;

/// Situational thought subclass that reads the configurable mood bonus from mod settings
/// (default +15).
public class Thought_BelkoOutdoorFreedom : Thought_Situational
{
    public override float MoodOffset()
    {
        if (BelkoProtocol.Settings != null)
        {
            return BelkoProtocol.Settings.outdoorFreedomMoodBonus;
        }

        return base.MoodOffset();
    }
}
