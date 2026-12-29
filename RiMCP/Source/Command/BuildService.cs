using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Buildings: checking where one fits, which changes nothing, and placing blueprints for
    // colonists to build. Both use the game's build tool through BuildPlacement, which works on the
    // map shown in game.
    internal static class BuildService
    {
        private const int MaxPlacements = 50;
        private const int MaxCheckSide = 20;
        private const int MaxAreaSide = 50;
        private const int MaxListedFits = 50;
        private const int MaxListedPerReason = 10;

        public static BridgeResponse CheckPlacement(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            ReadRequest query = context.Request;
            Map map = context.Map;
            if (map != Find.CurrentMap)
            {
                throw new BridgeException(409, "check_placement uses the game's build tool, which works on the map shown in game (map " + Find.CurrentMap.uniqueID + "). Switch to map " + map.uniqueID + " in game first.");
            }
            BuildPlacement building = BuildPlacement.Resolve(query.Get("def"), query.Get("stuff"), query.Get("rotation"), "");
            int? x = query.OptionalInt("x");
            int? z = query.OptionalInt("z");
            if (!x.HasValue || !z.HasValue)
            {
                throw new BridgeException(400, "Give x and z: the position to check, or the south-west corner of an area of positions.");
            }
            int width = Side(query, "width");
            int height = Side(query, "height");

            // Positions nearest the middle of the area come first, so the first fit is the most central.
            IntVec3 centre = new IntVec3(x.Value + width / 2, 0, z.Value + height / 2);
            List<IntVec3> positions = new List<IntVec3>();
            int outside = 0;
            for (int px = x.Value; px < x.Value + width; px++)
            {
                for (int pz = z.Value; pz < z.Value + height; pz++)
                {
                    IntVec3 cell = new IntVec3(px, 0, pz);
                    if (cell.InBounds(map))
                    {
                        positions.Add(cell);
                    }
                    else
                    {
                        outside++;
                    }
                }
            }
            positions = positions.OrderBy(cell => cell.DistanceToSquared(centre)).ThenBy(cell => cell.x).ThenBy(cell => cell.z).ToList();

            string unavailable = building.Unavailable(map);
            List<IntVec3> fits = new List<IntVec3>();
            Dictionary<string, List<IntVec3>> rejected = new Dictionary<string, List<IntVec3>>();
            if (unavailable == null)
            {
                foreach (IntVec3 cell in positions)
                {
                    // The build tool accepts placing a building over its own identical blueprint
                    // (it replaces it), but place_blueprint reports that as already satisfied.
                    Thing existing = cell.Fogged(map) ? null : building.Existing(cell, map);
                    string reason = existing != null
                        ? "Already there: " + ReadUtil.ThingId(existing) + " (" + BuildPlacement.StateOf(existing) + ")."
                        : !cell.Fogged(map) && building.FloorLaid(cell, map) ? "Already there: the floor is laid."
                        : building.CannotPlaceAt(cell);
                    if (reason == null)
                    {
                        fits.Add(cell);
                        continue;
                    }
                    List<IntVec3> cells;
                    if (!rejected.TryGetValue(reason, out cells))
                    {
                        rejected[reason] = cells = new List<IntVec3>();
                    }
                    cells.Add(cell);
                }
            }

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("building", building.Describe()),
                Dto.Field("available", unavailable == null),
                Dto.Field("reason", unavailable),
                Dto.Field("fitsCount", fits.Count),
                Dto.Field("fits", fits.Take(MaxListedFits).Select(Position).ToArray()),
                Dto.Field("rejected", rejected
                    .OrderByDescending(pair => pair.Value.Count)
                    .Select(pair => (object)Dto.Obj(
                        Dto.Field("reason", pair.Key),
                        Dto.Field("count", pair.Value.Count),
                        Dto.Field("positions", pair.Value.Take(MaxListedPerReason).Select(Position).ToArray())))
                    .ToArray()),
                Dto.Field("outsideMap", outside > 0 ? (object)outside : null),
                Dto.Field("blockers", unavailable == null ? Blockers.ToArray(BuildPlacement.BuildBlockers(map, new[] { building })) : null),
                Dto.Field("windPath", WindPath.IsWindTurbine(building.Def) && width == 1 && height == 1 ? WindPath.Describe(map, new IntVec3(x.Value, 0, z.Value), building.Rotation, ((ThingDef)building.Def).size) : null),
                Dto.Field("warnings", width == 1 && height == 1 && !building.IsFloor ? Layout.Warnings(map, building.Def, new IntVec3(x.Value, 0, z.Value), building.Rotation) : null),
                Dto.Field("temperatureControl", width == 1 && height == 1 ? TempControl.Preview(map, building.Def, new IntVec3(x.Value, 0, z.Value), building.Rotation) : null),
                Dto.Field("power", width == 1 && height == 1 ? PowerLink.Preview(map, building.Def, new IntVec3(x.Value, 0, z.Value)) : null)));
        }

        // Each placement is checked and placed in order, so a later one cannot overlap an earlier
        // one. A placement that is already there, as a blueprint, frame or building, is satisfied.
        public static BridgeResponse PlaceBlueprint(BridgeRequest request, RouteMatch route)
        {
            PlaceBlueprintBody body = CommandUtil.ReadBody<PlaceBlueprintBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (body.Placements == null || body.Placements.Length == 0)
            {
                throw new CommandException(400, "Missing required field 'placements'.");
            }
            if (body.Placements.Length > MaxPlacements)
            {
                throw new CommandException(400, "At most " + MaxPlacements + " placements per call.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            Map map = context.Map;

            // Every placement is read before any is placed, so a malformed one changes nothing.
            BuildPlacement[] buildings = new BuildPlacement[body.Placements.Length];
            for (int i = 0; i < buildings.Length; i++)
            {
                PlacementBody placement = body.Placements[i];
                string field = "placements[" + i + "].";
                if (placement == null || !placement.X.HasValue || !placement.Z.HasValue)
                {
                    throw new CommandException(400, "Each placement needs def, x, and z (" + field.TrimEnd('.') + ").");
                }
                buildings[i] = BuildPlacement.Resolve(placement.Def, placement.Stuff, placement.Rotation, field);
                int width = placement.Width ?? 1, height = placement.Height ?? 1;
                if (width < 1 || height < 1 || width > MaxAreaSide || height > MaxAreaSide)
                {
                    throw new CommandException(400, "Fields '" + field + "width' and '" + field + "height' must be 1 to " + MaxAreaSide + ".");
                }
                if ((width > 1 || height > 1) && buildings[i].Def.Size != IntVec2.One)
                {
                    throw new CommandException(400, buildings[i].Def.LabelCap + " covers more than one cell; place it at one position, without " + field + "width or height.");
                }
            }
            if (body.Placements.Sum(placement => (placement.Width ?? 1) * (placement.Height ?? 1)) > MaxAreaSide * MaxAreaSide)
            {
                throw new CommandException(400, "At most " + (MaxAreaSide * MaxAreaSide) + " cells per call.");
            }
            // The material counts only when given: the game's default depends on what the colony has.
            RequestKey key = RequestKey.For("place_blueprint", requestId, map, string.Join(";", buildings.Select((building, i) =>
                building.Def.defName + "," + (string.IsNullOrWhiteSpace(body.Placements[i].Stuff) ? "" : building.Stuff.defName) + "," + BuildPlacement.RotationName(building.Rotation) + "," + body.Placements[i].X + "," + body.Placements[i].Z + "," + (body.Placements[i].Width ?? 1) + "x" + (body.Placements[i].Height ?? 1)).ToArray()));
            return CommandReceipts.Once(context, key, () => Place(buildings, body.Placements, map));
        }

        private static CommandResult Place(BuildPlacement[] buildings, PlacementBody[] placements, Map map)
        {
            List<object> results = new List<object>();
            List<BuildPlacement> placed = new List<BuildPlacement>();
            int applied = 0, satisfied = 0, rejectedCount = 0;
            List<Thing> placedThings = new List<Thing>();
            List<BuildableDef> placedKinds = new List<BuildableDef>();
            List<string> refusals = new List<string>();
            List<BuildableDef> kinds = buildings.Select(building => building.Def).Distinct().ToList();
            string asked = "Place " + (kinds.Count == 1 ? kinds[0].label : "buildings");
            AgentLog.About(asked);
            for (int i = 0; i < buildings.Length; i++)
            {
                BuildPlacement building = buildings[i];
                PlacementBody placement = placements[i];
                int width = placement.Width ?? 1, height = placement.Height ?? 1;
                bool area = width > 1 || height > 1;
                int areaApplied = 0, areaSatisfied = 0, areaRejected = 0;
                Dictionary<string, List<IntVec3>> areaRefusals = new Dictionary<string, List<IntVec3>>();
                for (int dx = 0; dx < width; dx++)
                {
                    for (int dz = 0; dz < height; dz++)
                    {
                        IntVec3 cell = new IntVec3(placement.X.Value + dx, 0, placement.Z.Value + dz);
                        string reason;
                        Thing thing;
                        string[] warnings = area || building.IsFloor || !cell.InBounds(map) ? null : Layout.Warnings(map, building.Def, cell, building.Rotation);
                        object temperature = area ? null : TempControl.Preview(map, building.Def, cell, building.Rotation);
                        object power = area ? null : PowerLink.Preview(map, building.Def, cell);
                        string outcome = PlaceOne(building, cell, map, out thing, out reason);
                        if (outcome == "applied")
                        {
                            if (thing != null)
                            {
                                placedThings.Add(thing);
                                if (BuildPlacement.StateOf(thing) != "built")
                                {
                                    placed.Add(building);
                                }
                            }
                            placedKinds.Add(building.Def);
                        }
                        else if (outcome == "rejected" && reason != null && refusals.Count < 3 && !refusals.Contains(reason))
                        {
                            refusals.Add(reason);
                        }
                        applied += outcome == "applied" ? 1 : 0;
                        satisfied += outcome == "alreadySatisfied" ? 1 : 0;
                        rejectedCount += outcome == "rejected" ? 1 : 0;
                        if (area)
                        {
                            areaApplied += outcome == "applied" ? 1 : 0;
                            areaSatisfied += outcome == "alreadySatisfied" ? 1 : 0;
                            if (outcome == "rejected")
                            {
                                areaRejected++;
                                List<IntVec3> cells;
                                if (!areaRefusals.TryGetValue(reason ?? "Cannot be placed here.", out cells))
                                {
                                    areaRefusals[reason ?? "Cannot be placed here."] = cells = new List<IntVec3>();
                                }
                                cells.Add(cell);
                            }
                            continue;
                        }
                        results.Add(Dto.Obj(
                            Dto.Field("def", building.Def.defName),
                            Dto.Field("stuff", building.Stuff == null ? null : building.Stuff.defName),
                            Dto.Field("x", cell.x),
                            Dto.Field("z", cell.z),
                            Dto.Field("rotation", building.IsFloor ? null : BuildPlacement.RotationName(building.Rotation)),
                            Dto.Field("outcome", outcome),
                            Dto.Field("reason", reason),
                            Dto.Field("id", thing == null ? null : ReadUtil.ThingId(thing)),
                            Dto.Field("state", thing == null ? (outcome == "rejected" ? null : building.IsFloor && building.FloorLaid(cell, map) ? "built" : null) : BuildPlacement.StateOf(thing)),
                            Dto.Field("occupies", outcome == "rejected" || building.IsFloor ? null : building.Occupies(cell)),
                            Dto.Field("warnings", outcome == "applied" ? warnings : null),
                            Dto.Field("temperatureControl", outcome == "rejected" ? null : temperature),
                            Dto.Field("power", outcome == "rejected" ? null : power)));
                    }
                }
                if (area)
                {
                    // An area lists only its refused cells, grouped by reason, as a dragged tool would.
                    results.Add(Dto.Obj(
                        Dto.Field("def", building.Def.defName),
                        Dto.Field("stuff", building.Stuff == null ? null : building.Stuff.defName),
                        Dto.Field("area", Dto.Obj(Dto.Field("x", placement.X.Value), Dto.Field("z", placement.Z.Value), Dto.Field("width", width), Dto.Field("height", height))),
                        Dto.Field("outcome", areaApplied > 0 ? (areaRejected > 0 ? "partial" : "applied") : areaRejected > 0 && areaSatisfied == 0 ? "rejected" : areaRejected > 0 ? "partial" : "alreadySatisfied"),
                        Dto.Field("applied", areaApplied),
                        Dto.Field("alreadySatisfied", areaSatisfied),
                        Dto.Field("rejectedCount", areaRejected),
                        Dto.Field("rejected", areaRefusals.OrderByDescending(pair => pair.Value.Count).Select(pair => (object)Dto.Obj(
                            Dto.Field("reason", pair.Key),
                            Dto.Field("count", pair.Value.Count),
                            Dto.Field("positions", pair.Value.Take(MaxListedPerReason).Select(Position).ToArray()))).ToArray())));
                }
            }

            bool built = placedThings.Count > 0 && placedThings.All(thing => BuildPlacement.StateOf(thing) == "built");
            string made = kinds.Count == 1
                ? AgentLog.Count(applied, kinds[0].label + (built ? "" : " blueprint"))
                : AgentLog.Count(applied, built ? "building" : "blueprint") + (applied > 0 ? " (" + Kinds(placedKinds) + ")" : "");
            AgentLog.Counted((built ? "Built " : "Placed ") + made, asked, applied, satisfied, rejectedCount, string.Join("; ", refusals.ToArray()), placedThings);
            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("applied", applied),
                Dto.Field("alreadySatisfied", satisfied),
                Dto.Field("rejectedCount", rejectedCount),
                Dto.Field("results", results.ToArray()),
                Dto.Field("blockers", Blockers.ToArray(BuildPlacement.BuildBlockers(map, placed))));
            return new CommandResult(applied > 0, data);
        }

        // One cell of a placement: already there (a blueprint, frame or building, or a floor laid),
        // refused with the build tool's reason, or placed.
        private static string PlaceOne(BuildPlacement building, IntVec3 cell, Map map, out Thing thing, out string reason)
        {
            thing = null;
            reason = null;
            if (!cell.InBounds(map))
            {
                reason = "Outside the map.";
                return "rejected";
            }
            if (!cell.Fogged(map) && ((thing = building.Existing(cell, map)) != null || building.FloorLaid(cell, map)))
            {
                return "alreadySatisfied";
            }
            if ((reason = building.Unavailable(map) ?? building.CannotPlaceAt(cell)) != null)
            {
                return "rejected";
            }
            thing = building.Place(cell, map);
            if (thing != null || building.FloorLaid(cell, map))
            {
                return "applied";
            }
            reason = "The game did not place it.";
            return "rejected";
        }

        // "3 beds, 1 door"
        private static string Kinds(List<BuildableDef> defs)
        {
            return string.Join(", ", defs.GroupBy(def => def).OrderByDescending(group => group.Count())
                .Select(group => AgentLog.Count(group.Count(), group.Key.label, Find.ActiveLanguageWorker.Pluralize(group.Key.label, group.Count()))).ToArray());
        }

        private static int Side(ReadRequest query, string field)
        {
            int side = query.OptionalInt(field) ?? 1;
            if (side < 1 || side > MaxCheckSide)
            {
                throw new BridgeException(400, "Field '" + field + "' must be 1 to " + MaxCheckSide + ".");
            }
            return side;
        }

        private static object Position(IntVec3 cell)
        {
            return Dto.Obj(Dto.Field("x", cell.x), Dto.Field("z", cell.z));
        }

        [DataContract]
        private sealed class PlaceBlueprintBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "placements")]
            public PlacementBody[] Placements { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }

        [DataContract]
        private sealed class PlacementBody
        {
            [DataMember(Name = "def")]
            public string Def { get; set; }

            [DataMember(Name = "stuff")]
            public string Stuff { get; set; }

            [DataMember(Name = "x")]
            public int? X { get; set; }

            [DataMember(Name = "z")]
            public int? Z { get; set; }

            [DataMember(Name = "rotation")]
            public string Rotation { get; set; }

            [DataMember(Name = "width")]
            public int? Width { get; set; }

            [DataMember(Name = "height")]
            public int? Height { get; set; }
        }
    }
}
