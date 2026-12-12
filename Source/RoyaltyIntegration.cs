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

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using RimWorld;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Optional Royalty DLC integration. Safe to call when Royalty is not installed or enabled.
public static class RoyaltyIntegration
{
    public const int MaxPrisonersPerShuttle = 15;

    private static readonly FieldInfo ShuttleAutoloadField = AccessTools.Field(typeof(CompShuttle), "autoload");

    public static bool IsRoyaltyActive => ModsConfig.RoyaltyActive;

    public static Faction GetAlliedEmpireFaction()
    {
        if (!IsRoyaltyActive)
        {
            return null;
        }

        Faction empire = Faction.OfEmpire;
        if (empire == null || empire.defeated || empire.Hidden)
        {
            return null;
        }

        if (empire.PlayerRelationKind != FactionRelationKind.Ally)
        {
            return null;
        }

        return empire;
    }

    public static bool CanUseRoyaltyShuttles()
    {
        if (!IsRoyaltyActive)
        {
            return false;
        }

        TransportShipDef shuttleShipDef = DefDatabase<TransportShipDef>.GetNamedSilentFail("Ship_Shuttle");
        ThingDef shuttleThingDef = DefDatabase<ThingDef>.GetNamedSilentFail("Shuttle");
        return shuttleShipDef != null && shuttleThingDef != null;
    }

    /// Dispatches a Royalty shuttle carrying a batch of prisoners to the target map, unloads them,
    /// and flies away.
    public static TransportShip DispatchDeliveryShuttle(
        Map map,
        Faction empireFaction,
        List<Pawn> batch,
        string questTag)
    {
        if (!CanUseRoyaltyShuttles() || map == null || batch == null || batch.Count == 0)
        {
            return null;
        }

        TransportShipDef shuttleShipDef = DefDatabase<TransportShipDef>.GetNamedSilentFail("Ship_Shuttle");
        ThingDef shuttleThingDef = DefDatabase<ThingDef>.GetNamedSilentFail("Shuttle");
        if (shuttleShipDef == null || shuttleThingDef == null)
        {
            return null;
        }

        Thing shipThing = ThingMaker.MakeThing(shuttleThingDef);
        if (empireFaction != null)
        {
            shipThing.SetFaction(empireFaction);
        }

        CompShuttle compShuttle = shipThing.TryGetComp<CompShuttle>();
        if (compShuttle != null)
        {
            compShuttle.acceptColonists = false;
            compShuttle.acceptColonyPrisoners = false;
            compShuttle.onlyAcceptHealthy = false;
        }

        TransportShip ship = TransportShipMaker.MakeTransportShip(shuttleShipDef, batch, shipThing);
        if (!questTag.NullOrEmpty())
        {
            QuestUtility.AddQuestTag(ship, questTag);
            QuestUtility.AddQuestTag(shipThing, questTag);
        }

        IntVec3 landingSpot = DropCellFinder.GetBestShuttleLandingSpot(map, empireFaction);
        if (!landingSpot.IsValid)
        {
            landingSpot = DropCellFinder.TradeDropSpot(map);
        }

        ShipJob_Arrive arriveJob = (ShipJob_Arrive)ShipJobMaker.MakeShipJob(ShipJobDefOf.Arrive);
        arriveJob.cell = landingSpot;
        arriveJob.mapParent = map.Parent;
        arriveJob.factionForArrival = empireFaction;
        ship.AddJob(arriveJob);

        ShipJob_Unload unloadJob = (ShipJob_Unload)ShipJobMaker.MakeShipJob(ShipJobDefOf.Unload);
        ship.AddJob(unloadJob);

        ShipJob_FlyAway flyAwayJob = (ShipJob_FlyAway)ShipJobMaker.MakeShipJob(ShipJobDefOf.FlyAway);
        ship.AddJob(flyAwayJob);

        ship.Start();
        return ship;
    }

    /// Dispatches a Royalty pickup shuttle to retrieve a batch of surviving contract prisoners.
    /// Supports conscious, unconscious, injured, and downed prisoners.
    public static TransportShip DispatchRetrievalShuttle(
        Map map,
        Faction empireFaction,
        List<Pawn> requiredBatch,
        int waitTicks,
        string questTag)
    {
        if (!CanUseRoyaltyShuttles() || map == null || requiredBatch == null || requiredBatch.Count == 0)
        {
            return null;
        }

        TransportShipDef shuttleShipDef = DefDatabase<TransportShipDef>.GetNamedSilentFail("Ship_Shuttle");
        ThingDef shuttleThingDef = DefDatabase<ThingDef>.GetNamedSilentFail("Shuttle");
        if (shuttleShipDef == null || shuttleThingDef == null)
        {
            return null;
        }

        Thing shipThing = ThingMaker.MakeThing(shuttleThingDef);
        if (empireFaction != null)
        {
            shipThing.SetFaction(empireFaction);
        }

        CompShuttle compShuttle = shipThing.TryGetComp<CompShuttle>();
        if (compShuttle != null)
        {
            compShuttle.requiredPawns.Clear();
            compShuttle.requiredPawns.AddRange(requiredBatch);
            compShuttle.acceptColonists = false;
            compShuttle.acceptColonyPrisoners = true;
            compShuttle.onlyAcceptColonists = false;
            compShuttle.onlyAcceptHealthy = false;
            compShuttle.acceptChildren = true;
        }

        // Ensure shuttle mass capacity comfortably holds the batch even with heavy pawns/gear.
        CompTransporter compTransporter = shipThing.TryGetComp<CompTransporter>();
        if (compTransporter != null)
        {
            float neededMass = requiredBatch.Count * 120f;
            if (compTransporter.Props.massCapacity < neededMass)
            {
                compTransporter.massCapacityOverride = neededMass;
            }
        }

        TransportShip ship = TransportShipMaker.MakeTransportShip(shuttleShipDef, null, shipThing);
        if (!questTag.NullOrEmpty())
        {
            QuestUtility.AddQuestTag(ship, questTag);
            QuestUtility.AddQuestTag(shipThing, questTag);
        }

        IntVec3 landingSpot = DropCellFinder.GetBestShuttleLandingSpot(map, empireFaction);
        if (!landingSpot.IsValid)
        {
            landingSpot = DropCellFinder.TradeDropSpot(map);
        }

        ShipJob_Arrive arriveJob = (ShipJob_Arrive)ShipJobMaker.MakeShipJob(ShipJobDefOf.Arrive);
        arriveJob.cell = landingSpot;
        arriveJob.mapParent = map.Parent;
        arriveJob.factionForArrival = empireFaction;
        ship.AddJob(arriveJob);

        ShipJob_WaitTime waitJob = (ShipJob_WaitTime)ShipJobMaker.MakeShipJob(ShipJobDefOf.WaitTime);
        waitJob.duration = waitTicks;
        waitJob.leaveImmediatelyWhenSatisfied = true;
        waitJob.showGizmos = true;
        waitJob.sendAwayIfAllDespawned = new List<Thing>(requiredBatch);
        ship.AddJob(waitJob);

        ShipJob_FlyAway flyAwayJob = (ShipJob_FlyAway)ShipJobMaker.MakeShipJob(ShipJobDefOf.FlyAway);
        flyAwayJob.dropMode = TransportShipDropMode.NonRequired;
        ship.AddJob(flyAwayJob);

        ship.Start();
        return ship;
    }

    internal static void EnsureRetrievalAutoload(TransportShip ship)
    {
        if (ship == null || !ship.ShipExistsAndIsSpawned || !(ship.curJob is ShipJob_WaitTime))
        {
            return;
        }

        CompShuttle shuttle = ship.ShuttleComp;
        CompTransporter transporter = ship.TransporterComp;
        if (shuttle == null || transporter == null)
        {
            return;
        }

        // Imperial-owned shuttles hide the vanilla autoload toggle. Start the
        // transporter group and enable the same flag that the toggle uses, so
        // RimWorld queues hauling for eligible prisoners on the manifest.
        if (!shuttle.Autoload)
        {
            if (ShuttleAutoloadField == null)
            {
                Log.ErrorOnce("[Belko Protocol] Could not enable retrieval shuttle autoload.", 541325);
                return;
            }

            ShuttleAutoloadField.SetValue(shuttle, true);
        }

        if (!transporter.LoadingInProgressOrReadyToLaunch)
        {
            TransporterUtility.InitiateLoading(Gen.YieldSingle(transporter));
        }
    }
}
