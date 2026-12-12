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

/// Phase II Patch 7: Displays concise Belko implant status, geographical authorization,
/// labor status, and transport suspension in the prisoner inspection panel (Section 18.1).
[HarmonyPatch]
internal static class Patch_Pawn_GetInspectString
{
    private static MethodBase TargetMethod()
    {
        return AccessTools.Method(typeof(Pawn), nameof(Pawn.GetInspectString));
    }

    private static void Postfix(Pawn __instance, ref string __result)
    {
        if (__instance == null || !__instance.IsPrisonerOfColony || __instance.Dead)
        {
            return;
        }

        HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(__instance);
        if (comp == null)
        {
            return;
        }

        StringBuilder sb = new StringBuilder(__result ?? string.Empty);
        if (sb.Length > 0 && sb[sb.Length - 1] != '\n')
        {
            sb.AppendLine();
        }

        bool inArea = BelkoBoundaryUtility.IsInAuthorizedArea(__instance);
        bool laborEnabled = LaborUtility.IsEnabled(__instance);

        sb.Append($"Belko implant: {comp.GetHumanReadableState()}");
        sb.Append($" | Location: {(inArea ? "Authorized" : "Outside Prisoner Area")}");
        sb.Append($" | Labor: {(laborEnabled ? "Enabled" : "Disabled")}");

        int now = Find.TickManager?.TicksGame ?? 0;
        if (comp.IsManuallyIncapacitated)
        {
            int rem = comp.manualIncapacitationUntilTick - now;
            sb.AppendLine();
            sb.Append($"Temporary incapacitation: {rem.ToStringTicksToPeriod()} remaining");
        }
        else if (comp.transportSuspendedUntilTick > now)
        {
            int rem = comp.transportSuspendedUntilTick - now;
            sb.AppendLine();
            sb.Append($"Transport suspension: {rem.ToStringTicksToPeriod()} remaining");
        }

        __result = sb.ToString();
    }
}
