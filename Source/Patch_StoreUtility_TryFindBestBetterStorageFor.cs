/*
 * This file is part of BelkoProtocol, a Better Rimworlds Project.
 *
 * Copyright © 2026 Theodore R. Smith
 * Author: Theodore R. Smith <hopeseekr@gmail.com>
 *   GPG Fingerprint: D8EA 6E4D 5952 159D 7759  2BB4 EEB6 CE72 F441 EC41
 *   https://github.com/BetterRimworlds/BelkoProtocol/
 *
 * This file is licensed under the CC BY-ND License.
 *
 * =============================================================================
 * BELKO PROTOCOL PHASE II HARMONY PATCHES — SCOPE & COMPATIBILITY NOTES
 * =============================================================================
 * Every patch below is applied per-type inside try/catch in BelkoProtocol.cs.
 * All patches are strictly scoped to Belko-implanted prisoners and Area_BelkoPrisoners.
 * Ordinary non-implanted prisoners remain 100% subject to vanilla confinement.
 * =============================================================================
 */

using System.Reflection;
using System.Text;
using HarmonyLib;
using RimWorld;
using Verse;
using Verse.AI;

namespace BetterRimworlds.BelkoProtocol;

/// Phase II Patch 9: Allows armed Belko-implanted prisoners performing authorized hauling
/// (such as toxic wastepack hauling) to resolve colony storage destinations using
/// Faction.OfPlayer while preserving genuine prisoner status (pawn.IsPrisonerOfColony == true).
/// ForbidUtility.InAllowedArea ensures only storage inside Area_BelkoPrisoners is eligible.
[HarmonyPatch]
internal static class Patch_StoreUtility_TryFindBestBetterStorageFor
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(StoreUtility),
            nameof(StoreUtility.TryFindBestBetterStorageFor),
            new[]
            {
                typeof(Thing),
                typeof(Pawn),
                typeof(Map),
                typeof(StoragePriority),
                typeof(Faction),
                typeof(IntVec3).MakeByRefType(),
                typeof(IHaulDestination).MakeByRefType(),
                typeof(bool)
            });
    }

    private static void Prefix(Pawn carrier, ref Faction faction)
    {
        if (carrier != null &&
            carrier.IsPrisonerOfColony &&
            BelkoImplantUtility.IsArmed(carrier) &&
            faction != Faction.OfPlayer)
        {
            faction = Faction.OfPlayer;
        }
    }
}
