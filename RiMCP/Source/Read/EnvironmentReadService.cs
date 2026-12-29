using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    internal static class EnvironmentReadService
    {
        public static BridgeResponse GetEnvironment(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("summary", SummarizeEnvironment(context.Map)),
                Dto.Field("weather", SerializeWeather(context.Map)),
                Dto.Field("conditions", SerializeGameConditions(context.Map)),
                Dto.Field("rooms", SerializeRooms(context.Map, context.Request)),
                Dto.Field("hazards", SerializeHazards(context.Map))));
        }

        public static object SummarizeEnvironment(Map map)
        {
            if (map == null)
            {
                return null;
            }
            int fires = ThreatReadService.Fires(map).Count();
            float outdoorTemp = map.mapTemperature == null ? 0f : map.mapTemperature.OutdoorTemp;
            int hotRooms = 0;
            int coldRooms = 0;
            foreach (Room room in Rooms(map))
            {
                float temp = room.Temperature;
                if (temp > 45f)
                {
                    hotRooms++;
                }
                if (temp < 0f)
                {
                    coldRooms++;
                }
            }
            return Dto.Obj(
                Dto.Field("weather", map.weatherManager == null || map.weatherManager.curWeather == null ? null : map.weatherManager.curWeather.defName),
                Dto.Field("outdoorTemperatureC", outdoorTemp),
                Dto.Field("fires", fires),
                Dto.Field("hotRooms", hotRooms),
                Dto.Field("freezingRooms", coldRooms));
        }

        private static object SerializeWeather(Map map)
        {
            WeatherDef weather = map.weatherManager == null ? null : map.weatherManager.curWeather;
            return Dto.Obj(
                Dto.Field("current", weather == null ? null : ReadUtil.Def(weather)),
                Dto.Field("outdoorTemperatureC", map.mapTemperature == null ? 0f : map.mapTemperature.OutdoorTemp),
                Dto.Field("season", GameReadService.SerializeTime(Find.TickManager == null ? 0 : Find.TickManager.TicksGame, map)));
        }

        private static object SerializeGameConditions(Map map)
        {
            // The map's manager holds only map conditions; world-wide ones (such as a
            // world-level toxic fallout) live on its Parent.
            List<object> conditions = new List<object>();
            string scope = "map";
            for (GameConditionManager manager = map.gameConditionManager; manager != null; manager = manager.Parent)
            {
                foreach (GameCondition condition in manager.ActiveConditions.OrderBy(condition => condition.def.defName))
                {
                    conditions.Add(SerializeGameCondition(condition, scope));
                }
                scope = "world";
            }
            return conditions;
        }

        private static object SerializeGameCondition(GameCondition condition, string scope)
        {
            // Duration and TicksLeft log an error and return a sentinel for permanent conditions.
            bool permanent = condition.Permanent;
            return Dto.Obj(
                Dto.Field("defName", condition.def.defName),
                Dto.Field("label", ReadUtil.DefLabel(condition.def)),
                Dto.Field("scope", scope),
                Dto.Field("permanent", permanent),
                Dto.Field("durationTicks", permanent ? null : (object)condition.Duration),
                Dto.Field("ticksLeft", permanent ? null : (object)condition.TicksLeft));
        }

        private static object SerializeRooms(Map map, ReadRequest request)
        {
            IEnumerable<Room> source = Rooms(map)
                .OrderByDescending(room => System.Math.Abs(room.Temperature - 21f));
            Page<Room> page = new Page<Room>(source, request);
            Dictionary<Room, List<Building>> cooled = TempControl.CooledRooms(map);
            Dictionary<Room, List<Thing>> rotting = TempControl.RottingInStorage(map);
            List<Zone_Stockpile> stockpiles = map.zoneManager.AllZones.OfType<Zone_Stockpile>().ToList();
            return Dto.Obj(
                Dto.Field("truncated", page.Truncated),
                Dto.Field("nextCursor", page.NextCursor),
                Dto.Field("items", page.Items.Select(room =>
                {
                    Dictionary<string, object> dto = (Dictionary<string, object>)SerializeRoom(map, room);
                    List<Zone_Stockpile> zones = stockpiles.Where(zone => zone.Cells.Count > 0 && zone.Cells[0].GetRoom(map) == room).ToList();
                    List<Building_Storage> storage = room.ContainedAndAdjacentThings.OfType<Building_Storage>().Where(building => building.GetRoom() == room).Distinct().ToList();
                    if (zones.Count > 0 || storage.Count > 0)
                    {
                        dto["storage"] = zones.Select(zone => (object)Dto.Obj(Dto.Field("zone", zone.label), Dto.Field("cells", zone.Cells.Count)))
                            .Concat(storage.Select(building => (object)Dto.Obj(Dto.Field("building", SummaryDto.Thing(building))))).ToArray();
                    }
                    List<Building> coolers;
                    if (cooled.TryGetValue(room, out coolers))
                    {
                        dto["cooledBy"] = coolers.Select(cooler => (object)SummaryDto.Thing(cooler)).ToArray();
                    }
                    List<Thing> rots;
                    if (rotting.TryGetValue(room, out rots))
                    {
                        // Items, not stacks; each def with its days until rot at this temperature.
                        dto["rottingInStorage"] = rots.Sum(thing => thing.stackCount);
                        dto["rotting"] = TempControl.Rotting(rots, 10);
                        List<Thing> soon = rots.Where(TempControl.RotsSoon).ToList();
                        if (soon.Count > 0)
                        {
                            string what = soon.All(thing => thing.def.IsNutritionGivingIngestible) ? "food" : "perishables";
                            dto["problem"] = coolers != null ? "freezer not cold: " + what + " stored here rot at " + System.Math.Round(room.Temperature, 1) + " °C though coolers target it, some within " + TempControl.SoonDays + " days; get_building on the coolers says why." : what + " stored here rot at " + System.Math.Round(room.Temperature, 1) + " °C, some within " + TempControl.SoonDays + " days.";
                        }
                    }
                    return (object)dto;
                }).ToArray()));
        }

        internal static string RoomId(Map map, Room room)
        {
            Region firstRegion = room == null ? null : room.FirstRegion;
            RoomRoleDef role = room == null ? null : room.Role;
            return firstRegion == null ? null : ReadUtil.StableSessionId("room", map.uniqueID, firstRegion.AnyCell, role == null ? null : role.defName);
        }

        private static object SerializeRoom(Map map, Room room)
        {
            RoomRoleDef role = room.Role;
            Region firstRegion = room.FirstRegion;
            IntVec3? firstCell = firstRegion == null ? (IntVec3?)null : firstRegion.AnyCell;
            return Dto.Obj(
                Dto.Field("id", RoomId(map, room)),
                Dto.Field("role", role == null ? null : role.defName),
                Dto.Field("cellCount", room.CellCount),
                Dto.Field("openRoofCells", room.OpenRoofCount),
                Dto.Field("temperatureC", room.Temperature),
                Dto.Field("usesOutdoorTemperature", room.UsesOutdoorTemperature),
                Dto.Field("vacuum", InVacuum(map) ? (object)(float)System.Math.Round(room.Vacuum, 2) : null),
                Dto.Field("airtight", InVacuum(map) ? (object)VacuumUtility.IsRoomAirtight(room) : null),
                Dto.Field("exposedToSpace", InVacuum(map) && room.ExposedToSpace ? (object)true : null));
        }

        // Odyssey: a map in space or on an airless body, where rooms hold air only while airtight.
        internal static bool InVacuum(Map map)
        {
            return ModsConfig.OdysseyActive && map != null && map.Biome != null && map.Biome.inVacuum;
        }

        private static object SerializeHazards(Map map)
        {
            List<object> hazards = new List<object>();
            foreach (Thing fire in ThreatReadService.Fires(map).Take(50))
            {
                hazards.Add(Dto.Obj(
                    Dto.Field("kind", "fire"),
                    Dto.Field("position", ReadUtil.Cell(fire.Position))));
            }
            if (InVacuum(map))
            {
                List<Room> leaking = Rooms(map).Where(room => room.Vacuum > 0.01f && !room.UsesOutdoorTemperature).ToList();
                hazards.Add(Dto.Obj(
                    Dto.Field("kind", "vacuum"),
                    Dto.Field("roomsWithVacuum", leaking.Count),
                    Dto.Field("roomsNotAirtight", Rooms(map).Count(room => !VacuumUtility.IsRoomAirtight(room))),
                    Dto.Field("pawnsHarmed", map.mapPawns.FreeColonistsSpawned.Where(pawn => pawn.HarmedByVacuum && VacuumUtility.GetVacuum(pawn.Position, map) > 0.5f).Select(pawn => (object)SummaryDto.Pawn(pawn)).ToArray())));
            }
            if (map.pollutionGrid != null)
            {
                hazards.Add(Dto.Obj(
                    Dto.Field("kind", "pollution"),
                    Dto.Field("percent", map.pollutionGrid.TotalPollutionPercent)));
            }
            return hazards;
        }

        // Rooms closed off from the map edge. The game also counts each doorway, and the outdoors,
        // as a room; leaving them out keeps the list to real rooms, so a room that is not closed in
        // simply does not appear. A room still under fog, such as an unopened ancient shrine, is
        // left out too, as the player cannot see it.
        private static IEnumerable<Room> Rooms(Map map)
        {
            if (map == null || map.regionGrid == null)
            {
                yield break;
            }
            foreach (Room room in map.regionGrid.AllRooms)
            {
                if (room != null && !room.IsDoorway && !room.TouchesMapEdge && !room.Fogged)
                {
                    yield return room;
                }
            }
        }
    }
}
