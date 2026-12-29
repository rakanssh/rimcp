using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    // One room as the game's room readout shows it (EnvironmentStatsDrawer: every RoomStatDef not
    // hidden, its score and stage, starred when the room's role cares about it), with what makes up
    // its cleanliness (RoomStatWorker_Cleanliness) and the filth in it.
    internal static class RoomReadService
    {
        public static BridgeResponse GetRoom(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            Map map = context.Map;
            Room room = Find(map, context.Request.Get("roomId"), context.Request.OptionalInt("x"), context.Request.OptionalInt("z"));
            return ReadEnvelope.Ok(context, Describe(map, room));
        }

        // A room by the id get_environment gives, or the room at x,z. The outdoors, a doorway, and a
        // room under fog are not rooms here, as in get_environment.
        internal static Room Find(Map map, string roomId, int? x, int? z)
        {
            Room room;
            if (!string.IsNullOrWhiteSpace(roomId))
            {
                room = map.regionGrid.AllRooms.FirstOrDefault(each => each != null && EnvironmentReadService.RoomId(map, each) == roomId.Trim());
                if (room == null)
                {
                    throw new BridgeException(404, "No room '" + roomId + "' on this map; get_environment lists rooms. Room ids change when a room's walls or role change.");
                }
            }
            else if (x.HasValue && z.HasValue)
            {
                IntVec3 cell = new IntVec3(x.Value, 0, z.Value);
                if (!cell.InBounds(map))
                {
                    throw new BridgeException(400, "x and z are outside the map.");
                }
                room = cell.GetRoom(map);
                if (room == null)
                {
                    throw new BridgeException(404, "No room at that cell (a wall or other impassable building).");
                }
            }
            else
            {
                throw new BridgeException(400, "Give roomId, or x and z.");
            }
            if (room.Fogged)
            {
                throw new BridgeException(404, "That room is unexplored.");
            }
            if (room.IsDoorway || room.TouchesMapEdge)
            {
                throw new BridgeException(409, room.IsDoorway ? "That cell is a doorway, not a room." : "That cell is outdoors, not in a room; find_things with filth=true lists filth around a cell.");
            }
            return room;
        }

        internal static Dictionary<string, object> Describe(Map map, Room room)
        {
            RoomRoleDef role = room.Role;
            List<object> stats = new List<object>();
            foreach (RoomStatDef def in DefDatabase<RoomStatDef>.AllDefsListForReading.Where(def => !def.isHidden))
            {
                float score = room.GetStat(def);
                RoomStatScoreStage stage = def.GetScoreStage(score);
                stats.Add(Dto.Obj(
                    Dto.Field("stat", def.defName),
                    Dto.Field("label", def.LabelCap.ToString()),
                    Dto.Field("score", (float)Math.Round(score, 2)),
                    Dto.Field("stage", stage == null ? null : stage.label),
                    Dto.Field("forRole", role != null && role.IsStatRelated(def) ? (object)true : null)));
            }
            return Dto.Obj(
                Dto.Field("id", EnvironmentReadService.RoomId(map, room)),
                Dto.Field("role", role == null ? null : role.defName),
                Dto.Field("label", room.GetRoomRoleLabel()),
                Dto.Field("cellCount", room.CellCount),
                Dto.Field("temperatureC", (float)Math.Round(room.Temperature, 1)),
                Dto.Field("stats", stats.ToArray()),
                Dto.Field("cleanliness", Cleanliness(map, room)));
        }

        // RoomStatWorker_Cleanliness: the Cleanliness stat of every building, item, filth and plant
        // in or next to the room (times its stack count), plus each cell's floor, over the room's
        // cell count.
        internal static object Cleanliness(Map map, Room room)
        {
            List<Thing> filth = new List<Thing>();
            Dictionary<ThingDef, float> others = new Dictionary<ThingDef, float>();
            Dictionary<ThingDef, int> otherCounts = new Dictionary<ThingDef, int>();
            float filthTotal = 0f;
            foreach (Thing thing in room.ContainedAndAdjacentThings)
            {
                if (!Counts(thing.def.category))
                {
                    continue;
                }
                float value = thing.stackCount * thing.GetStatValue(StatDefOf.Cleanliness);
                if (thing.def.category == ThingCategory.Filth)
                {
                    filth.Add(thing);
                    filthTotal += value;
                }
                else if (value != 0f)
                {
                    others[thing.def] = (others.TryGetValue(thing.def, out float sum) ? sum : 0f) + value;
                    otherCounts[thing.def] = (otherCounts.TryGetValue(thing.def, out int count) ? count : 0) + 1;
                }
            }
            Dictionary<TerrainDef, int> floors = new Dictionary<TerrainDef, int>();
            foreach (IntVec3 cell in room.Cells)
            {
                TerrainDef terrain = cell.GetTerrain(map);
                floors[terrain] = (floors.TryGetValue(terrain, out int cells) ? cells : 0) + 1;
            }
            float floorTotal = floors.Sum(pair => pair.Value * pair.Key.GetStatValueAbstract(StatDefOf.Cleanliness));
            float othersTotal = others.Values.Sum();
            int cellCount = Math.Max(1, room.CellCount);
            return Dto.Obj(
                Dto.Field("score", (float)Math.Round((filthTotal + othersTotal + floorTotal) / cellCount, 2)),
                Dto.Field("rule", "The sum of the cleanliness of the filth, buildings, items and plants in and next to the room, and of each cell's floor, divided by its " + cellCount + " cells."),
                Dto.Field("fromFilth", (float)Math.Round(filthTotal / cellCount, 2)),
                Dto.Field("fromFloors", (float)Math.Round(floorTotal / cellCount, 2)),
                Dto.Field("fromThings", (float)Math.Round(othersTotal / cellCount, 2)),
                Dto.Field("floors", floors.OrderByDescending(pair => pair.Value).Select(pair => (object)Dto.Obj(
                    Dto.Field("terrain", pair.Key.defName),
                    Dto.Field("label", pair.Key.LabelCap.ToString()),
                    Dto.Field("cells", pair.Value),
                    Dto.Field("cleanlinessEach", (float)Math.Round(pair.Key.GetStatValueAbstract(StatDefOf.Cleanliness), 2)))).ToArray()),
                Dto.Field("things", others.Count == 0 ? null : others.OrderBy(pair => pair.Value).Select(pair => (object)Dto.Obj(
                    Dto.Field("def", pair.Key.defName),
                    Dto.Field("count", otherCounts[pair.Key]),
                    Dto.Field("cleanliness", (float)Math.Round(pair.Value, 2)))).ToArray()),
                Dto.Field("filthCount", filth.Count),
                Dto.Field("filth", filth.Count == 0 ? null : filth.OrderBy(thing => thing.GetStatValue(StatDefOf.Cleanliness)).Take(50).Select(thing => Filth(map, thing)).ToArray()),
                Dto.Field("next", Next(filthTotal, floorTotal)));
        }

        internal static bool Counts(ThingCategory category)
        {
            return category == ThingCategory.Building || category == ThingCategory.Item || category == ThingCategory.Filth || category == ThingCategory.Plant;
        }

        // What would raise the score: cleaning the filth, or a better floor.
        internal static string Next(float filthTotal, float floorTotal)
        {
            List<string> steps = new List<string>();
            if (filthTotal < 0f)
            {
                steps.Add("clean the filth (order_pawn order=clean with this roomId; cleaners only clean inside the Home area)");
            }
            if (floorTotal < 0f)
            {
                steps.Add("lay a floor over the cells whose terrain lowers cleanliness (check_placement with a floor def)");
            }
            return steps.Count == 0 ? null : string.Join("; ", steps.ToArray()) + ".";
        }

        // A filth thing as the cleaners see it (WorkGiver_CleanFilth: only inside the Home area).
        internal static object Filth(Map map, Thing thing)
        {
            Filth filth = thing as Filth;
            Room room = thing.GetRoom();
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(thing)),
                Dto.Field("def", thing.def.defName),
                Dto.Field("label", thing.LabelCap.ToString()),
                Dto.Field("x", thing.Position.x),
                Dto.Field("z", thing.Position.z),
                Dto.Field("thickness", filth == null ? null : (object)filth.thickness),
                Dto.Field("cleanliness", (float)Math.Round(thing.GetStatValue(StatDefOf.Cleanliness), 2)),
                Dto.Field("inHome", map.areaManager.Home[thing.Position]),
                Dto.Field("reachable", map.reachability.CanReachColony(thing.Position)),
                Dto.Field("roomId", room == null || room.IsDoorway || room.TouchesMapEdge ? null : EnvironmentReadService.RoomId(map, room)));
        }
    }
}
