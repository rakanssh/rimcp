using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using RiMCP.Command;
using Verse;

namespace RiMCP.Read
{
    // An Odyssey gravship as its pilot console shows it, what a launch would leave behind, what a
    // destination costs and is refused for, and where a flight is.
    internal static class GravshipStatus
    {
        private const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Static;
        private static readonly MethodInfo ConfirmationDescriptions = typeof(SettlementProximityGoodwillUtility).GetMethod("GetConfirmationDescriptions", Private);
        private static readonly MethodInfo ConfirmationEffects = typeof(SettlementProximityGoodwillUtility).GetMethod("GetConfirmationEffects", Private);
        internal static readonly FieldInfo LandingMarker = typeof(WorldComponent_GravshipController).GetField("landingMarker", BindingFlags.NonPublic | BindingFlags.Instance);

        public static List<Building_GravEngine> Engines(Map map)
        {
            return map == null ? new List<Building_GravEngine>() : map.listerThings.AllThings.OfType<Building_GravEngine>().Where(engine => engine.Spawned && engine.Faction == Faction.OfPlayer).ToList();
        }

        public static List<CompPilotConsole> Consoles(Building_GravEngine engine)
        {
            return engine.GravshipComponents.OfType<CompPilotConsole>().ToList();
        }

        // CompPilotConsole.GetMaxLaunchDistance.
        public static int MaxDistance(Building_GravEngine engine, PlanetLayer layer)
        {
            return (int)Math.Floor(engine.MaxLaunchDistance / layer.Def.rangeDistanceFactor);
        }

        public static Dictionary<string, object> Describe(Building_GravEngine engine, ReadDetail detail)
        {
            Map map = engine.Map;
            List<CompPilotConsole> consoles = Consoles(engine);
            CompPilotConsole console = consoles.FirstOrDefault();
            AcceptanceReport ready = console == null ? new AcceptanceReport("CannotLaunchNoPilotConsole".CanTranslate() ? "CannotLaunchNoPilotConsole".Translate().ToString() : "No pilot console is linked to the grav engine.") : console.CanUseNow();
            int cooldown = engine.cooldownCompleteTick - Find.TickManager.TicksGame;
            List<string> blocked = engine.GravshipComponents.OfType<CompGravshipThruster>().Where(thruster => thruster.Blocked).Select(thruster => ReadUtil.ThingId(thruster.parent)).ToList();
            List<GravshipComponentTypeDef> missing = engine.MissingComponents;
            return Dto.Obj(
                Dto.Field("engine", SummaryDto.Thing(engine)),
                Dto.Field("name", engine.RenamableLabel),
                Dto.Field("canLaunch", ready.Accepted),
                Dto.Field("whyNot", ready.Accepted ? null : (ready.Reason ?? "").StripTags()),
                Dto.Field("consoles", consoles.Select(each => (object)Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(each.parent)),
                    Dto.Field("position", ReadUtil.Cell(each.parent.Position)),
                    Dto.Field("usable", each.CanUseNow().Accepted ? (object)true : null),
                    Dto.Field("why", each.CanUseNow().Accepted ? null : (each.CanUseNow().Reason ?? "").StripTags()))).ToArray()),
                Dto.Field("fuel", Dto.Obj(
                    Dto.Field("chemfuel", (float)Math.Round(engine.TotalFuel, 1)),
                    Dto.Field("max", (float)Math.Round(engine.MaxFuel, 1)),
                    Dto.Field("perTile", (float)Math.Round(engine.FuelPerTile, 2)))),
                Dto.Field("rangeTiles", map == null ? null : (object)MaxDistance(engine, map.Tile.Layer)),
                Dto.Field("fuelRangeTiles", map == null ? null : (object)GravshipUtility.MaxDistForFuel(engine.TotalFuel, map.Tile.Layer, map.Tile.Layer, 10f, engine.FuelUseageFactor)),
                Dto.Field("cooldownHours", cooldown > 0 ? (object)(float)Math.Round(cooldown / 2500f, 1) : null),
                Dto.Field("thrustersBlocked", blocked.Count == 0 ? null : blocked.ToArray()),
                Dto.Field("missingComponents", missing == null || missing.Count == 0 ? null : missing.Select(def => (object)def.LabelCap.ToString()).ToArray()),
                Dto.Field("signalJammer", engine.HasSignalJammer ? (object)true : null),
                Dto.Field("substructureCells", engine.ValidSubstructure.Count),
                Dto.Field("hasGravAnchor", map != null && map.listerThings.AnyThingWithDef(ThingDefOf.GravAnchor) ? (object)true : null),
                Dto.Field("crew", console == null ? null : Crew(engine, console)),
                Dto.Field("leftBehind", LeftBehind(engine)));
        }

        // Who may pilot: the launch ritual's pilot and copilot are colonists the role accepts, who can reach the console's
        // interaction cell (RitualBehaviorWorker_GravshipLaunch.PawnCanFillRole); a navigator also
        // needs Intellectual (CompPilotConsole.ValidateNavigator).
        private static object Crew(Building_GravEngine engine, CompPilotConsole console)
        {
            List<object> pilots = new List<object>();
            // The pilot role's own check (RitualRoleColonist.AppliesToPawn): no child with Biotech,
            // Intellectual not disabled, a free colonist.
            RitualBehaviorDef behavior = DefDatabase<RitualBehaviorDef>.GetNamedSilentFail("GravshipLaunch");
            RitualRole pilotRole = behavior == null || behavior.roles == null ? null : behavior.roles.FirstOrDefault(role => role.id == "pilot");
            foreach (Pawn pawn in engine.Map.mapPawns.FreeColonistsSpawned)
            {
                string roleReason = null;
                bool roleRefuses = pilotRole != null && !pilotRole.AppliesToPawn(pawn, out roleReason, new TargetInfo(console.parent));
                string why = roleRefuses ? (string.IsNullOrEmpty(roleReason) ? "cannot be the pilot" : roleReason.StripTags())
                    : pawn.Downed || !pawn.health.capacities.CapableOf(PawnCapacityDefOf.Moving) ? "incapable"
                    : pawn.skills == null || pawn.skills.GetSkill(SkillDefOf.Intellectual).TotallyDisabled ? "incapable of Intellectual"
                    : !pawn.CanReach(console.parent, Verse.AI.PathEndMode.InteractionCell, Danger.Deadly) ? "cannot reach the console"
                    : null;
                pilots.Add(Dto.Obj(
                    Dto.Field("pawn", AgentLog.Name(pawn)),
                    Dto.Field("id", ReadUtil.ThingId(pawn)),
                    Dto.Field("intellectual", pawn.skills == null ? null : (object)pawn.skills.GetSkill(SkillDefOf.Intellectual).Level),
                    Dto.Field("canPilot", why == null),
                    Dto.Field("why", why)));
            }
            return pilots.ToArray();
        }

        // What GravshipUtility.PreLaunchConfirmation warns of.
        public static object LeftBehind(Building_GravEngine engine)
        {
            List<string> people = new List<string>();
            List<string> animals = new List<string>();
            List<string> kidnapped = new List<string>();
            foreach (Pawn pawn in engine.Map.mapPawns.AllPawns)
            {
                if (pawn.Faction == Faction.OfPlayer && (!engine.ValidSubstructureAt(pawn.PositionHeld) || pawn.ParentHolder is ActiveTransporterInfo))
                {
                    (pawn.RaceProps.Humanlike ? people : animals).Add(AgentLog.Name(pawn));
                }
                if (GravshipUtility.ConsideredKidnapped(engine, pawn))
                {
                    kidnapped.Add(AgentLog.Name(pawn));
                }
            }
            foreach (Pawn prisoner in engine.Map.mapPawns.PrisonersOfColony)
            {
                if (!engine.ValidSubstructureAt(prisoner.PositionHeld) && !people.Contains(AgentLog.Name(prisoner)))
                {
                    people.Add(AgentLog.Name(prisoner));
                }
            }
            List<string> buildings = new List<string>();
            foreach (IntVec3 cell in engine.AllConnectedSubstructure)
            {
                Building edifice = cell.GetEdifice(engine.Map);
                if (edifice != null && edifice.def.Size != IntVec2.One && !engine.OnValidSubstructure(edifice) && !buildings.Contains(edifice.LabelShort))
                {
                    buildings.Add(edifice.LabelShort);
                }
            }
            HashSet<string> substructure = new HashSet<string>();
            foreach (IntVec3 cell in engine.Map.AllCells)
            {
                TerrainDef foundation = engine.Map.terrainGrid.FoundationAt(cell);
                if (foundation == null || !foundation.IsSubstructure)
                {
                    continue;
                }
                if (!GravshipUtility.InsideFootprint(cell, engine.Map))
                {
                    substructure.Add("SubstructureOutsideFootprint".Translate());
                }
                if (!engine.ValidSubstructureAt(cell))
                {
                    substructure.Add("DisconnectedSubstructure".Translate());
                }
                RoofDef roof = engine.Map.roofGrid.RoofAt(cell);
                if (roof != null && roof.isThickRoof)
                {
                    substructure.Add("SubstructureUnderRockRoof".Translate());
                }
            }
            if (people.Count + animals.Count + kidnapped.Count + buildings.Count + substructure.Count == 0)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("people", people.Count == 0 ? null : people.ToArray()),
                Dto.Field("animals", animals.Count == 0 ? null : animals.ToArray()),
                Dto.Field("kidnapped", kidnapped.Count == 0 ? null : kidnapped.ToArray()),
                Dto.Field("buildings", buildings.Count == 0 ? null : buildings.ToArray()),
                Dto.Field("substructure", substructure.Count == 0 ? null : substructure.Select(each => (object)each.StripTags()).ToArray()),
                Dto.Field("note", "The game lists these in the confirmation it asks after the launch ritual (when the map has no grav anchor); people and animals off the substructure then stay behind."));
        }

        // The tile picker's validator in CompPilotConsole.StartChoosingDestination_NewTemp, in its
        // order, and the confirmation SettlementProximityGoodwillUtility.CheckConfirmSettle would ask.
        public static Dictionary<string, object> Destination(Building_GravEngine engine, PlanetTile tile, out string refusal)
        {
            refusal = null;
            PlanetTile from = engine.Map.Tile;
            float cost;
            int distance;
            bool path = GravshipUtility.TryGetPathFuelCost(from, tile, out cost, out distance, 10f, engine.FuelUseageFactor);
            MapParent target = Find.World.worldObjects.MapParentAt(tile);
            WorldObject wo;
            StringBuilder why = new StringBuilder();
            if (!path)
            {
                refusal = "CannotLaunchDestination".Translate();
            }
            else if (!engine.HasSignalJammer && Find.WorldObjects.TryGetWorldObjectAt<MapParent>(tile, out MapParent jammed) && jammed.RequiresSignalJammerToReach)
            {
                refusal = "TransportPodDestinationRequiresSignalJammer".Translate();
            }
            else if (cost > engine.TotalFuel)
            {
                refusal = "CannotLaunchNotEnoughFuel".Translate().CapitalizeFirst();
            }
            else if (distance > MaxDistance(engine, tile.Layer))
            {
                refusal = "TransportPodDestinationBeyondMaximumRange".Translate();
            }
            else if (tile == engine.Map.Tile && !engine.Map.listerThings.AnyThingWithDef(ThingDefOf.GravAnchor))
            {
                refusal = "CannotLandOnSameTile".Translate();
            }
            else if ((target == null || !target.HasMap) && !TileFinder.IsValidTileForNewSettlement(tile, why, forGravship: true))
            {
                refusal = why.ToString();
            }
            wo = Find.WorldObjects.ObjectsAt(tile).FirstOrDefault();
            List<string> asks = new List<string>();
            if (refusal == null && ConfirmationDescriptions != null)
            {
                try
                {
                    asks.AddRange(((IEnumerable<TaggedString>)ConfirmationDescriptions.Invoke(null, new object[] { tile, engine })).Select(text => text.ToString().StripTags()));
                    if (asks.Count > 0 && ConfirmationEffects != null)
                    {
                        asks.AddRange(((IEnumerable<string>)ConfirmationEffects.Invoke(null, new object[] { tile, true })).Select(text => text.StripTags()));
                    }
                }
                catch (Exception)
                {
                }
            }
            return Dto.Obj(
                Dto.Field("tile", tile.tileId + "," + tile.Layer.LayerID),
                Dto.Field("biome", tile.Tile == null || tile.Tile.PrimaryBiome == null ? null : tile.Tile.PrimaryBiome.label),
                Dto.Field("worldObject", wo == null ? null : wo.LabelCap.ToString()),
                Dto.Field("hasMap", target != null && target.HasMap ? (object)true : null),
                Dto.Field("distanceTiles", path ? (object)distance : null),
                Dto.Field("fuelCost", path ? (object)(float)Math.Round(cost, 1) : null),
                Dto.Field("fuelAfter", path ? (object)(float)Math.Round(engine.TotalFuel - cost, 1) : null),
                Dto.Field("refused", refusal == null ? null : refusal.StripTags()),
                Dto.Field("gameWillAsk", asks.Count == 0 ? null : asks.ToArray()));
        }

        // Destinations the tile picker would accept, found outward from the gravship's tile over the
        // world grid: a few at each distance up to its range, each checked as Destination checks it.
        public static object[] Suggest(Building_GravEngine engine, int count)
        {
            PlanetTile start = engine.Map.Tile;
            int range = Math.Min(MaxDistance(engine, start.Layer), GravshipUtility.MaxDistForFuel(engine.TotalFuel, start.Layer, start.Layer, 10f, engine.FuelUseageFactor));
            Dictionary<PlanetTile, int> seen = new Dictionary<PlanetTile, int> { { start, 0 } };
            Queue<PlanetTile> queue = new Queue<PlanetTile>();
            queue.Enqueue(start);
            List<PlanetTile> neighbours = new List<PlanetTile>();
            List<PlanetTile> ring = new List<PlanetTile>();
            while (queue.Count > 0 && seen.Count < 4000)
            {
                PlanetTile tile = queue.Dequeue();
                int depth = seen[tile];
                if (depth >= Math.Min(range, 30))
                {
                    continue;
                }
                neighbours.Clear();
                Find.WorldGrid.GetTileNeighbors(tile, neighbours);
                foreach (PlanetTile next in neighbours)
                {
                    if (!seen.ContainsKey(next))
                    {
                        seen[next] = depth + 1;
                        queue.Enqueue(next);
                    }
                }
            }
            List<object> found = new List<object>();
            int checks = 0;
            foreach (IGrouping<int, PlanetTile> distance in seen.Where(pair => pair.Value >= 2).GroupBy(pair => pair.Value, pair => pair.Key).OrderBy(group => group.Key))
            {
                foreach (PlanetTile tile in distance.Take(3))
                {
                    if (found.Count >= count || checks++ > 60)
                    {
                        return found.ToArray();
                    }
                    string refusal;
                    Dictionary<string, object> destination = Destination(engine, tile, out refusal);
                    if (refusal == null)
                    {
                        found.Add(destination);
                        break;
                    }
                }
            }
            return found.ToArray();
        }

        // Where a flight is: idle, in the launch ritual, choosing a destination, taking off,
        // travelling, or placing the landing.
        public static Dictionary<string, object> Flight()
        {
            if (Current.Game == null || Find.World == null)
            {
                return null;
            }
            WorldComponent_GravshipController controller = Find.GravshipController;
            Gravship ship = Find.CurrentGravship;
            if (controller == null)
            {
                return null;
            }
            string phase = controller.LandingAreaConfirmationInProgress ? "placingLanding"
                : WorldComponent_GravshipController.CutsceneInProgress ? "cutscene"
                : controller.IsGravshipTravelling || ship != null ? "travelling"
                : Find.TilePicker != null && Find.TilePicker.Active && Find.TilePicker.ForGravship ? "choosingDestination"
                : null;
            if (phase == null)
            {
                return null;
            }
            Dictionary<string, object> flight = Dto.Obj(
                Dto.Field("phase", phase),
                Dto.Field("destination", ship != null && ship.destinationTile.Valid ? ship.destinationTile.tileId + "," + ship.destinationTile.Layer.LayerID : null));
            if (phase == "placingLanding")
            {
                flight["landing"] = Landing(controller);
            }
            return flight;
        }

        private static readonly MethodInfo IsValidCell = typeof(Designator_MoveGravship).GetMethod("IsValidCell", Private);

        // Designator_MoveGravship.ValidGravshipLocation at a root cell, with the marker's rotation:
        // every ship cell valid (Designator_MoveGravship.IsValidCell), and one on land.
        public static AcceptanceReport CheckLanding(GravshipLandingMarker marker, Map map, IntVec3 root)
        {
            bool land = false;
            foreach (IntVec3 offset in marker.GravshipCells)
            {
                IntVec3 cell = root + offset;
                if (!land && cell.InBounds(map) && cell.GetTerrain(map) != TerrainDefOf.Space)
                {
                    land = true;
                }
                AcceptanceReport report = (AcceptanceReport)IsValidCell.Invoke(null, new object[] { cell, map });
                if (!report.Accepted)
                {
                    return report;
                }
            }
            return land ? AcceptanceReport.WasAccepted : new AcceptanceReport("GravshipMustBeConnectedToLand".Translate());
        }

        // Valid roots at the marker's rotation, nearest the given cell first, on a coarse grid.
        public static List<IntVec3> LandingSpots(GravshipLandingMarker marker, Map map, IntVec3 near, int count)
        {
            List<IntVec3> spots = new List<IntVec3>();
            List<IntVec3> candidates = new List<IntVec3>();
            for (int x = 0; x < map.Size.x; x += 6)
            {
                for (int z = 0; z < map.Size.z; z += 6)
                {
                    candidates.Add(new IntVec3(x, 0, z));
                }
            }
            foreach (IntVec3 root in candidates.OrderBy(cell => cell.DistanceToSquared(near)))
            {
                if (CheckLanding(marker, map, root).Accepted)
                {
                    spots.Add(root);
                    if (spots.Count >= count)
                    {
                        break;
                    }
                }
            }
            return spots;
        }

        public static object Landing(WorldComponent_GravshipController controller)
        {
            GravshipLandingMarker marker = LandingMarker == null ? null : LandingMarker.GetValue(controller) as GravshipLandingMarker;
            if (marker == null)
            {
                return null;
            }
            Map map = marker.Spawned ? marker.Map : controller.landingMap;
            AcceptanceReport valid = marker.Spawned ? CheckLanding(marker, map, marker.Position) : new AcceptanceReport("GravshipLandingMarkerNotPlaced".Translate());
            return Dto.Obj(
                Dto.Field("mapId", map == null ? null : map.uniqueID.ToString()),
                Dto.Field("placed", marker.Spawned),
                Dto.Field("root", marker.Spawned ? ReadUtil.Cell(marker.Position) : null),
                Dto.Field("rotation", BuildPlacement.RotationName(marker.GravshipRotation)),
                Dto.Field("size", marker.gravship.Bounds.Size.x + "x" + marker.gravship.Bounds.Size.z),
                Dto.Field("valid", valid.Accepted),
                Dto.Field("why", valid.Accepted ? null : (valid.Reason ?? "").StripTags()),
                Dto.Field("canAbort", controller.landingMap != null ? (object)true : null),
                Dto.Field("validSpots", valid.Accepted || map == null ? null : LandingSpots(marker, map, marker.Spawned ? marker.Position : map.Center, 5).Select(cell => (object)ReadUtil.Cell(cell)).ToArray()),
                Dto.Field("how", "land_gravship with x and z (the ship's root cell) and rotation moves the landing area as the Move button does, with its checks; confirm=true lands; abort asks the game's abort question."));
        }
    }
}
