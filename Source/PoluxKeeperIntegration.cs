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

/// Optional PoluxKeeper integration with zero mandatory assembly references.
/// Detects PoluxKeeper at runtime and resolves its WorkGiverDefs safely by defName.
public static class PoluxKeeperIntegration
{
    public const string PoluxKeeperPackageId = "HopeSeekr.BetterRimworlds.PoluxKeeper";

    private static bool initialized;
    private static bool isActive;
    private static WorkGiverDef deliverWastepackWorkGiver;
    private static WorkGiverDef harvestPoluxTreesWorkGiver;

    public static bool IsPoluxKeeperActive
    {
        get
        {
            EnsureInitialized();
            return isActive;
        }
    }

    public static WorkGiverDef DeliverWastepackWorkGiver
    {
        get
        {
            EnsureInitialized();
            return deliverWastepackWorkGiver;
        }
    }

    public static WorkGiverDef HarvestPoluxTreesWorkGiver
    {
        get
        {
            EnsureInitialized();
            return harvestPoluxTreesWorkGiver;
        }
    }

    private static void EnsureInitialized()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;
        isActive = ModLister.GetActiveModWithIdentifier(PoluxKeeperPackageId, ignorePostfix: true) != null;
        if (!isActive)
        {
            return;
        }

        deliverWastepackWorkGiver = DefDatabase<WorkGiverDef>.GetNamedSilentFail("PoluxKeeper_DeliverWastepack");
        harvestPoluxTreesWorkGiver = DefDatabase<WorkGiverDef>.GetNamedSilentFail("PoluxKeeper_HarvestTrees");
    }
}
