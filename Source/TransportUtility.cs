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

/// Central utility for determining when a Belko-implanted prisoner is participating
/// in authorized transportation (delivery, retrieval, warden carrying, manual incapacitation,
/// surgery, caravan transit, or map transfer).
/// Hostile extraction (e.g., pirate liberation raiders) is NEVER treated as authorized transport.
public static class TransportUtility
{
    public static bool IsTransportSuspended(Pawn pawn)
    {
        if (pawn == null || pawn.Dead)
        {
            return true;
        }

        // Unspawned pawns (in drop pods, shuttles, caravans, world pawns, or containers)
        // are inherently in transit or off-map.
        if (!pawn.Spawned || pawn.Map == null)
        {
            return true;
        }

        // Only enforce on player home maps where Prisoner Areas have active jurisdiction.
        if (!pawn.Map.IsPlayerHome)
        {
            return true;
        }

        // Being physically carried by an authorized player-faction pawn (warden/doctor rescue).
        // Hostile raiders carrying a prisoner do NOT qualify!
        if (pawn.CarriedBy != null)
        {
            if (pawn.CarriedBy.Faction == Faction.OfPlayer)
            {
                return true;
            }

            return false;
        }

        // Active medical surgery bill in progress on this pawn.
        if (pawn.CurJobDef == JobDefOf.LayDown && pawn.InBed() && pawn.BillStack != null && pawn.BillStack.Count > 0)
        {
            if (pawn.health?.hediffSet?.HasHediff(HediffDefOf.Anesthetic) == true)
            {
                return true;
            }
        }

        // Active Phase I contract delivery phase automatically suspends enforcement.
        // During retrieval, implants stay armed until a warden picks the prisoner up
        // (CarriedBy check above) or they are despawned/loaded, preventing mass escapes.
        if (ContractUtility.TryGetActiveContract(pawn, out QuestPart_BelkoPrisonerContract contract))
        {
            if (contract.Phase == BelkoContractPhase.AwaitingDelivery ||
                contract.Phase == BelkoContractPhase.Delivering)
            {
                return true;
            }
        }

        HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(pawn);
        if (comp != null)
        {
            if (comp.IsManuallyIncapacitated)
            {
                return true;
            }

            int now = Find.TickManager?.TicksGame ?? 0;
            if (comp.transportSuspendedUntilTick > now)
            {
                return true;
            }
        }

        return false;
    }

    public static void SuspendForContractRetrieval(QuestPart_BelkoPrisonerContract contract)
    {
        if (contract?.prisoners == null)
        {
            return;
        }

        for (int i = 0; i < contract.prisoners.Count; i++)
        {
            Pawn p = contract.prisoners[i];
            if (p == null || p.Dead)
            {
                continue;
            }

            // Clear temporary suppression so wardens can escort or haul prisoners cleanly,
            // while keeping implants armed until a warden actually carries them out.
            BelkoImplantUtility.ClearNeurologicalIncapacitation(p);
        }
    }
}
