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
using UnityEngine;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Per-map coordinator for Belko Protocol Phase II:
/// - Owns and auto-creates/auto-regenerates the map's Area_BelkoPrisoners.
/// - Stores individual prisoner labor permissions and the map-wide prisoner schedule.
/// - Maintains lightweight caches for boundary violations and area validity.
/// - Renders optional Prisoner Area overlay and violation cell highlights.
public class MapComponent_BelkoPrisonerManager : MapComponent
{
    private const int MaintenanceIntervalTicks = 240;
    private const int ShrinkWarningCooldownTicks = 120;

    private Area_Allowed prisonerArea;
    private Dictionary<Pawn, LaborSettings> laborSettingsByPawn = new Dictionary<Pawn, LaborSettings>();
    private List<Pawn> tmpScribePawnKeys;
    private List<LaborSettings> tmpScribeLaborValues;

    private LaborScheduler schedule = new LaborScheduler();

    // Non-serialized runtime state & caches
    private bool isInitializingArea;
    private bool showOverlay;
    private int lastShrinkWarningTick = -1000;
    private readonly List<Pawn> cachedViolatingPrisoners = new List<Pawn>();
    private int lastViolationCacheTick = -1;
    private int nextLaborTraceTick;

    public MapComponent_BelkoPrisonerManager(Map map) : base(map)
    {
    }

    public override void FinalizeInit()
    {
        base.FinalizeInit();
        MigrateLegacyPrisonerAreas();
        BelkoForbidPatchManager.SyncPatchState();
    }

    public LaborScheduler Schedule
    {
        get
        {
            schedule ??= new LaborScheduler();
            schedule.EnsureInitialized();
            return schedule;
        }
    }

    public bool ShowOverlay
    {
        get => showOverlay;
        set => showOverlay = value;
    }

    public Area_Allowed PrisonerArea
    {
        get
        {
            if (prisonerArea is Area_BelkoPrisoners)
            {
                MigrateLegacyPrisonerAreas();
            }

            if (prisonerArea != null && map?.areaManager != null && map.areaManager.AllAreas.Contains(prisonerArea))
            {
                return prisonerArea;
            }

            prisonerArea = FindExistingPrisonerArea();
            return prisonerArea;
        }
    }

    private Area_Allowed FindExistingPrisonerArea()
    {
        if (map?.areaManager?.AllAreas == null)
        {
            return null;
        }

        List<Area> all = map.areaManager.AllAreas;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is Area_BelkoPrisoners)
            {
                MigrateLegacyPrisonerAreas();
                if (prisonerArea != null && map.areaManager.AllAreas.Contains(prisonerArea))
                {
                    return prisonerArea;
                }
                break;
            }
        }

        string expectedLabel = "Belko_PrisonerAreaLabel".Translate();
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is Area_Allowed allowed && allowed.Label == expectedLabel)
            {
                return allowed;
            }
        }

        return null;
    }

    /// Converts any legacy <see cref="Area_BelkoPrisoners"/> instances in this map's
    /// <see cref="AreaManager"/> into plain vanilla <see cref="Area_Allowed"/> areas so
    /// saves remain safe if BelkoProtocol is later disabled.
    private void MigrateLegacyPrisonerAreas()
    {
        if (isInitializingArea || map?.areaManager?.AllAreas == null)
        {
            return;
        }

        List<Area> all = map.areaManager.AllAreas;
        List<Area_BelkoPrisoners> legacyAreas = null;
        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] is Area_BelkoPrisoners legacy)
            {
                legacyAreas ??= new List<Area_BelkoPrisoners>();
                legacyAreas.Add(legacy);
            }
        }

        if (legacyAreas == null)
        {
            return;
        }

        isInitializingArea = true;
        try
        {
            for (int i = 0; i < legacyAreas.Count; i++)
            {
                Area_BelkoPrisoners legacy = legacyAreas[i];
                Area_Allowed migrated = CreateVanillaPrisonerArea(legacy.Label, legacy.Color);

                foreach (IntVec3 cell in legacy.ActiveCells)
                {
                    if (cell.InBounds(map))
                    {
                        migrated[cell] = true;
                    }
                }

                int index = all.IndexOf(legacy);
                if (index >= 0)
                {
                    all[index] = migrated;
                }
                else
                {
                    all.Add(migrated);
                }

                List<Pawn> mapPawns = map.mapPawns?.AllPawns;
                if (mapPawns != null)
                {
                    for (int p = 0; p < mapPawns.Count; p++)
                    {
                        Pawn pawn = mapPawns[p];
                        if (pawn?.playerSettings != null &&
                            ReferenceEquals(pawn.playerSettings.AreaRestrictionInPawnCurrentMap, legacy))
                        {
                            pawn.playerSettings.AreaRestrictionInPawnCurrentMap = migrated;
                        }
                    }
                }

                if (ReferenceEquals(Designator_AreaAllowed.selectedArea, legacy))
                {
                    Designator_AreaAllowed.selectedArea = migrated;
                }

                if (ReferenceEquals(prisonerArea, legacy) || prisonerArea == null)
                {
                    prisonerArea = migrated;
                }
            }

            ContractUtility.DebugLog(
                $"Migrated {legacyAreas.Count} legacy Area_BelkoPrisoners instance(s) on map {map.uniqueID} to vanilla Area_Allowed.");
        }
        finally
        {
            isInitializingArea = false;
        }
    }

    private Area_Allowed CreateVanillaPrisonerArea(string label, Color color)
    {
        string safeLabel = label.NullOrEmpty() ? "Belko_PrisonerAreaLabel".Translate().ToString() : label;
        Area_Allowed created = new Area_Allowed(map.areaManager, safeLabel);
        created.SetColor(color);
        return created;
    }

    /// Ensures a valid Prisoner Area (plain vanilla <see cref="Area_Allowed"/>) exists on
    /// this map, creating and populating it from legitimate prison accommodation and prison
    /// hospitals if missing. Guarded against recursive initialization.
    public Area_Allowed EnsurePrisonerArea()
    {
        if (map == null || !map.IsPlayerHome || map.areaManager == null)
        {
            return null;
        }

        Area_Allowed existing = PrisonerArea;
        if (existing != null)
        {
            return existing;
        }

        if (isInitializingArea)
        {
            return null;
        }

        isInitializingArea = true;
        try
        {
            Area_Allowed created = CreateVanillaPrisonerArea(
                "Belko_PrisonerAreaLabel".Translate(),
                Area_BelkoPrisoners.DefaultAreaColor);
            map.areaManager.AllAreas.Add(created);
            prisonerArea = created;
            PopulateDefaultPrisonerArea(created);
            return created;
        }
        finally
        {
            isInitializingArea = false;
        }
    }

    /// Populates the given Prisoner Area from actual prison beds, prison barracks,
    /// prison bedrooms, and prison hospital rooms (plus their bordering doors).
    /// Never relies on fixed distances from beds.
    public void PopulateDefaultPrisonerArea(Area_Allowed area)
    {
        if (area == null || map == null)
        {
            return;
        }

        HashSet<Room> prisonRooms = new HashSet<Room>();
        List<Building_Bed> beds = map.listerBuildings?.AllBuildingsColonistOfClass<Building_Bed>() as List<Building_Bed>;
        if (beds != null)
        {
            for (int i = 0; i < beds.Count; i++)
            {
                Building_Bed bed = beds[i];
                if (bed == null || !bed.Spawned || !bed.ForPrisoners)
                {
                    continue;
                }

                Room room = bed.GetRoom();
                if (room != null && !room.PsychologicallyOutdoors && !room.TouchesMapEdge)
                {
                    prisonRooms.Add(room);
                }
                else
                {
                    // Fallback if a prison bed is placed outdoors: include its footprint cells only.
                    foreach (IntVec3 cell in bed.OccupiedRect())
                    {
                        if (cell.InBounds(map))
                        {
                            area[cell] = true;
                        }
                    }
                }
            }
        }
        else if (map.listerBuildings != null)
        {
            foreach (Building_Bed bed in map.listerBuildings.AllBuildingsColonistOfClass<Building_Bed>())
            {
                if (bed == null || !bed.Spawned || !bed.ForPrisoners)
                {
                    continue;
                }

                Room room = bed.GetRoom();
                if (room != null && !room.PsychologicallyOutdoors && !room.TouchesMapEdge)
                {
                    prisonRooms.Add(room);
                }
            }
        }

        foreach (Room room in prisonRooms)
        {
            foreach (IntVec3 cell in room.Cells)
            {
                if (cell.InBounds(map))
                {
                    area[cell] = true;
                }
            }

            foreach (IntVec3 border in room.BorderCells)
            {
                if (border.InBounds(map) && border.GetDoor(map) != null)
                {
                    area[border] = true;
                }
            }
        }
    }

    public void RegenerateDefaultPrisonerArea()
    {
        Area_Allowed area = EnsurePrisonerArea();
        if (area == null)
        {
            return;
        }

        area.Clear();
        PopulateDefaultPrisonerArea(area);
    }

    /// Called by Area_BelkoPrisoners.Set whenever a cell is added or removed.
    /// Warns the player if shrinking places an armed implanted prisoner outside the area
    /// and records shrink attribution for Section 17 contractual accountability.
    public void NotifyPrisonerAreaCellChanged(IntVec3 cell, bool added)
    {
        if (isInitializingArea || added || map == null)
        {
            return;
        }

        List<Pawn> prisoners = map.mapPawns?.PrisonersOfColonySpawned;
        if (prisoners == null || prisoners.Count == 0)
        {
            return;
        }

        int now = Find.TickManager?.TicksGame ?? 0;
        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p == null || p.Dead || p.Position != cell)
            {
                continue;
            }

            HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(p);
            if (comp != null && (comp.state == BelkoImplantState.Armed || comp.state == BelkoImplantState.Incapacitating))
            {
                comp.MarkAreaShrunkAroundPawn(now);

                if (now - lastShrinkWarningTick >= ShrinkWarningCooldownTicks)
                {
                    lastShrinkWarningTick = now;
                    Messages.Message(
                        "Belko_Warning_AreaShrunkOnPrisoner".Translate(p.LabelShort),
                        p,
                        MessageTypeDefOf.CautionInput,
                        historical: false);
                }
            }
        }
    }

    public void NotifyAreaDeleted(Area deleted)
    {
        if (deleted == null || isInitializingArea)
        {
            return;
        }

        if (ReferenceEquals(prisonerArea, deleted) || deleted is Area_BelkoPrisoners)
        {
            if (ReferenceEquals(prisonerArea, deleted))
            {
                prisonerArea = null;
            }

            if (HasAnyOperationalImplantedPrisoners())
            {
                EnsurePrisonerArea();
            }
        }
    }

    public bool HasAnyOperationalImplantedPrisoners()
    {
        List<Pawn> prisoners = map?.mapPawns?.PrisonersOfColonySpawned;
        if (prisoners == null)
        {
            return false;
        }

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null && !p.Dead && BelkoImplantUtility.HasImplant(p))
            {
                return true;
            }
        }

        return false;
    }

    // =========================================================================
    // Individual & Bulk Labor Settings
    // =========================================================================

    public LaborSettings GetOrCreateLaborSettings(Pawn pawn)
    {
        if (pawn == null)
        {
            return null;
        }

        if (!laborSettingsByPawn.TryGetValue(pawn, out LaborSettings settings) || settings == null)
        {
            settings = new LaborSettings();
            laborSettingsByPawn[pawn] = settings;
        }

        return settings;
    }

    public void ApplyBulkLaborEnabled(bool enabled)
    {
        List<Pawn> prisoners = map?.mapPawns?.PrisonersOfColonySpawned;
        if (prisoners == null)
        {
            return;
        }

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null && !p.Dead && BelkoImplantUtility.HasImplant(p))
            {
                GetOrCreateLaborSettings(p).laborEnabled = enabled;
            }
        }
    }

    public void ApplyBulkLaborCategoryPriority(BelkoLaborCategory category, BelkoLaborPriority priority)
    {
        List<Pawn> prisoners = map?.mapPawns?.PrisonersOfColonySpawned;
        if (prisoners == null)
        {
            return;
        }

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p != null && !p.Dead && BelkoImplantUtility.HasImplant(p))
            {
                GetOrCreateLaborSettings(p).SetPriority(category, priority);
            }
        }
    }

    // =========================================================================
    // Cached Boundary Violations (for Alert_BelkoBoundaryViolation & Overlay)
    // =========================================================================

    public List<Pawn> GetViolatingPrisonersCached()
    {
        int now = Find.TickManager?.TicksGame ?? 0;
        if (lastViolationCacheTick != now && (now - lastViolationCacheTick >= 30 || lastViolationCacheTick < 0))
        {
            RefreshViolationCache(now);
        }

        return cachedViolatingPrisoners;
    }

    private void RefreshViolationCache(int now)
    {
        lastViolationCacheTick = now;
        cachedViolatingPrisoners.Clear();

        List<Pawn> prisoners = map?.mapPawns?.PrisonersOfColonySpawned;
        if (prisoners == null)
        {
            return;
        }

        for (int i = 0; i < prisoners.Count; i++)
        {
            Pawn p = prisoners[i];
            if (p == null || p.Dead)
            {
                continue;
            }

            HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(p);
            if (comp != null && comp.IsViolatingBoundary)
            {
                cachedViolatingPrisoners.Add(p);
            }
        }
    }

    // =========================================================================
    // Tick & Visual Overlay
    // =========================================================================

    public override void MapComponentTick()
    {
        base.MapComponentTick();

        int now = Find.TickManager.TicksGame;
        if (BelkoProtocol.Settings?.debugMode == true && map.IsPlayerHome && now >= nextLaborTraceTick)
        {
            nextLaborTraceTick = now + LaborTrace.IntervalTicks;
            List<Pawn> prisoners = map.mapPawns.PrisonersOfColonySpawned;
            int implanted = 0;
            int armed = 0;
            foreach (Pawn pawn in prisoners)
            {
                if (BelkoImplantUtility.HasImplant(pawn)) implanted++;
                if (BelkoImplantUtility.IsArmed(pawn)) armed++;
            }

            LaborTrace.Write(
                $"Labor trace heartbeat: map {map.uniqueID}, tick {now}, hour {GenLocalDate.HourOfDay(map)} " +
                $"({Schedule.GetCurrentAssignment(map).defName}), prisoners {prisoners.Count}, implanted {implanted}, armed {armed}.");
        }

        if (now % MaintenanceIntervalTicks != 0)
        {
            return;
        }

        BelkoForbidPatchManager.SyncPatchState();

        if (map.IsPlayerHome && HasAnyOperationalImplantedPrisoners())
        {
            EnsurePrisonerArea();
        }

        // Prune dead/destroyed pawns from labor settings periodically.
        if (now % (MaintenanceIntervalTicks * 10) == 0 && laborSettingsByPawn.Count > 0)
        {
            List<Pawn> toRemove = null;
            foreach (KeyValuePair<Pawn, LaborSettings> kvp in laborSettingsByPawn)
            {
                if (kvp.Key == null || kvp.Key.Destroyed || kvp.Key.Dead || !kvp.Key.IsPrisonerOfColony)
                {
                    toRemove ??= new List<Pawn>();
                    toRemove.Add(kvp.Key);
                }
            }

            if (toRemove != null)
            {
                for (int i = 0; i < toRemove.Count; i++)
                {
                    laborSettingsByPawn.Remove(toRemove[i]);
                }
            }
        }
    }

    public override void MapComponentUpdate()
    {
        base.MapComponentUpdate();

        if (Find.CurrentMap != map)
        {
            return;
        }

        if (showOverlay)
        {
            PrisonerArea?.MarkForDraw();
        }

        List<Pawn> violators = GetViolatingPrisonersCached();
        if (violators.Count > 0)
        {
            PrisonerArea?.MarkForDraw();
            for (int i = 0; i < violators.Count; i++)
            {
                Pawn p = violators[i];
                if (p != null && p.Spawned && !p.Dead)
                {
                    HediffComp_BelkoImplant comp = BelkoImplantUtility.GetImplantComp(p);
                    Color highlight = (comp != null && comp.state == BelkoImplantState.Incapacitating)
                        ? Color.red
                        : new Color(1.0f, 0.65f, 0.0f);
                    GenDraw.DrawRadiusRing(p.Position, 1.5f, highlight);
                }
            }
        }
    }

    public override void ExposeData()
    {
        base.ExposeData();

        Scribe_References.Look(ref prisonerArea, "prisonerArea");
        Scribe_Deep.Look(ref schedule, "schedule");

        if (Scribe.mode == LoadSaveMode.Saving)
        {
            // Clean null/destroyed entries before serializing.
            List<Pawn> invalid = null;
            foreach (Pawn k in laborSettingsByPawn.Keys)
            {
                if (k == null || k.Destroyed)
                {
                    invalid ??= new List<Pawn>();
                    invalid.Add(k);
                }
            }
            if (invalid != null)
            {
                for (int i = 0; i < invalid.Count; i++)
                {
                    laborSettingsByPawn.Remove(invalid[i]);
                }
            }
        }

        Scribe_Collections.Look(
            ref laborSettingsByPawn,
            "laborSettingsByPawn",
            LookMode.Reference,
            LookMode.Deep,
            ref tmpScribePawnKeys,
            ref tmpScribeLaborValues);

        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            laborSettingsByPawn ??= new Dictionary<Pawn, LaborSettings>();
            schedule ??= new LaborScheduler();
            schedule.EnsureInitialized();
        }
    }
}
