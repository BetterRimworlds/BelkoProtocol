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

/// Phase II Patch 6: Automatically transitions an installed Belko implant to Dormant when
/// an ordinary implanted prisoner is recruited, released, or otherwise ceases to be a
/// prisoner of the player faction (Section 6.4).
[HarmonyPatch]
internal static class Patch_Pawn_GuestTracker_SetGuestStatus
{
    private static readonly FieldInfo PawnField =
        AccessTools.Field(typeof(Pawn_GuestTracker), "pawn");

    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(
            typeof(Pawn_GuestTracker),
            nameof(Pawn_GuestTracker.SetGuestStatus),
            new[] { typeof(Faction), typeof(GuestStatus) });
    }

    private static void Postfix(Pawn_GuestTracker __instance)
    {
        Pawn pawn = PawnField?.GetValue(__instance) as Pawn;
        if (pawn == null || pawn.IsPrisonerOfColony)
        {
            return;
        }

        HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(pawn);
        if (comp != null && comp.state != BelkoImplantState.Dormant)
        {
            comp.SetDormant();
            BelkoImplantUtility.ClearNeurologicalIncapacitation(pawn);
        }
    }
}
