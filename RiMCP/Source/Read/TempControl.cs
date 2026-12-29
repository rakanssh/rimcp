using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    // Coolers, vents and heaters as the game runs them: a cooler (Building_Cooler.TickRare) controls
    // the temperature of the room south of it by its rotation (Position + South.RotatedBy, which gets
    // ControlTemperatureTempChange) and pushes its heat north (Position + North.RotatedBy, PushHeat),
    // and does nothing while either is impassable; so a cooler rotated north cools the cell below it; a vent (Building_Vent) joins the same two cells while open; a heater warms its own
    // room. Their inspect pane hides a cooler that does nothing, so this says why.
    internal static class TempControl
    {
        public static bool IsCooler(ThingDef def)
        {
            return def != null && def.thingClass != null && typeof(Building_Cooler).IsAssignableFrom(def.thingClass);
        }

        public static bool IsVent(ThingDef def)
        {
            return def != null && def.thingClass != null && typeof(Building_Vent).IsAssignableFrom(def.thingClass);
        }

        public static IntVec3 ColdSide(IntVec3 position, Rot4 rot)
        {
            return position + IntVec3.South.RotatedBy(rot);
        }

        public static IntVec3 HotSide(IntVec3 position, Rot4 rot)
        {
            return position + IntVec3.North.RotatedBy(rot);
        }

        private static Thing Blocker(Map map, IntVec3 cell)
        {
            return cell.InBounds(map) ? cell.GetThingList(map).FirstOrDefault(thing => thing.def.passability == Traversability.Impassable) : null;
        }

        private static string Where(Map map, IntVec3 cell)
        {
            if (!cell.InBounds(map))
            {
                return "off the map";
            }
            Thing blocker = Blocker(map, cell);
            if (blocker != null || cell.Impassable(map))
            {
                return "blocked by " + (blocker == null ? "rock" : blocker.LabelShortCap.StripTags()) + " at " + cell.x + "," + cell.z;
            }
            Room room = cell.GetRoom(map);
            return room == null || room.UsesOutdoorTemperature ? "outdoors" : "in " + room.GetRoomRoleLabel() + " (" + room.CellCount + " cells)";
        }

        private static object Side(Map map, IntVec3 cell)
        {
            Room room = cell.InBounds(map) ? cell.GetRoom(map) : null;
            Thing blocker = cell.InBounds(map) ? Blocker(map, cell) : null;
            bool impassable = !cell.InBounds(map) || cell.Impassable(map);
            return Dto.Obj(
                Dto.Field("cell", ReadUtil.Cell(cell)),
                Dto.Field("blockedBy", impassable ? (blocker == null ? "rock" : blocker.LabelShortCap.StripTags()) : null),
                Dto.Field("outdoors", !impassable && (room == null || room.UsesOutdoorTemperature) ? (object)true : null),
                Dto.Field("roomId", impassable || room == null || room.UsesOutdoorTemperature ? null : EnvironmentReadService.RoomId(map, room)),
                Dto.Field("room", impassable || room == null || room.UsesOutdoorTemperature ? null : room.GetRoomRoleLabel()),
                Dto.Field("temperatureC", cell.InBounds(map) && !impassable ? (object)(float)Math.Round(cell.GetTemperature(map), 1) : null));
        }

        // What keeps the cooler or vent from doing its job, as the game's tick decides it.
        public static List<string> Problems(Map map, ThingDef def, IntVec3 position, Rot4 rot)
        {
            List<string> problems = new List<string>();
            bool cooler = IsCooler(def), vent = IsVent(def);
            if (!cooler && !vent)
            {
                return problems;
            }
            string kind = cooler ? "cooler" : "vent";
            IntVec3 cold = ColdSide(position, rot), hot = HotSide(position, rot);
            bool coldBlocked = !cold.InBounds(map) || cold.Impassable(map), hotBlocked = !hot.InBounds(map) || hot.Impassable(map);
            if (hotBlocked)
            {
                problems.Add(kind + " not working: " + (cooler ? "hot side" : "one side") + " " + Where(map, hot) + ".");
            }
            if (coldBlocked)
            {
                problems.Add(kind + " not working: " + (cooler ? "cold side" : "one side") + " " + Where(map, cold) + ".");
            }
            if (!coldBlocked && !hotBlocked)
            {
                Room coldRoom = cold.GetRoom(map), hotRoom = hot.GetRoom(map);
                bool coldOut = coldRoom == null || coldRoom.UsesOutdoorTemperature, hotOut = hotRoom == null || hotRoom.UsesOutdoorTemperature;
                if (coldRoom == hotRoom || coldOut && hotOut)
                {
                    problems.Add(kind + " does nothing: both sides are " + (coldOut ? "outdoors" : "in the same room") + "; it must sit in a wall between two spaces.");
                }
                else if (cooler && coldOut)
                {
                    problems.Add("cooler is cooling the outdoors and heating " + Where(map, hot) + ": it faces the wrong way (" + (def.Minifiable ? "reinstall it turned around with install_building" : "deconstruct it and build it again turned around") + ").");
                }
            }
            return problems;
        }

        public static Dictionary<string, object> Describe(Building building, ReadDetail detail)
        {
            CompTempControl control = building.TryGetComp<CompTempControl>();
            bool cooler = IsCooler(building.def), vent = IsVent(building.def);
            if (control == null && !vent)
            {
                return null;
            }
            Map map = building.Map;
            CompPowerTrader power = building.TryGetComp<CompPowerTrader>();
            CompFlickable flick = building.TryGetComp<CompFlickable>();
            List<string> problems = map == null ? new List<string>() : Problems(map, building.def, building.Position, building.Rotation);
            // The real cause, as the game turns it off: broken down, switched off, unconnected, short of power.
            string off = vent ? null : PowerCause.OffCause(building);
            if (off != null)
            {
                problems.Insert(0, (cooler ? "cooler" : "heater") + " not working: " + off + ".");
            }
            if (vent && flick != null && !flick.SwitchIsOn)
            {
                problems.Insert(0, "vent is closed.");
            }
            Room own = map == null ? null : building.Position.GetRoom(map);
            if (!cooler && !vent && own != null && own.UsesOutdoorTemperature)
            {
                problems.Add("heater is outdoors, where it warms nothing.");
            }
            bool operating = map != null && (power == null || power.PowerOn) && off == null && !problems.Any(problem => problem.Contains("not working") || problem.Contains("does nothing") || problem.Contains("closed") || problem.Contains("warms nothing"));
            Dictionary<string, object> dto = Dto.Obj(
                Dto.Field("kind", cooler ? "cooler" : vent ? "vent" : "heater"),
                Dto.Field("targetTempC", control == null ? null : (object)(float)Math.Round(control.TargetTemperature, 1)),
                Dto.Field("operating", operating),
                Dto.Field("atHighPower", control == null || !operating ? null : (object)control.operatingAtHighPower),
                Dto.Field("problems", problems.Count == 0 ? null : problems.ToArray()));
            if (detail != ReadDetail.Summary && map != null && (cooler || vent))
            {
                if (cooler)
                {
                    dto["coldSide"] = Side(map, ColdSide(building.Position, building.Rotation));
                    dto["hotSide"] = Side(map, HotSide(building.Position, building.Rotation));
                }
                else
                {
                    dto["sides"] = new[] { Side(map, ColdSide(building.Position, building.Rotation)), Side(map, HotSide(building.Position, building.Rotation)) };
                }
            }
            else if (detail != ReadDetail.Summary && map != null)
            {
                dto["room"] = own == null || own.UsesOutdoorTemperature ? null : EnvironmentReadService.RoomId(map, own);
                dto["roomTemperatureC"] = own == null ? null : (object)(float)Math.Round(own.Temperature, 1);
            }
            return dto;
        }

        // A Describe result's problems: none when it has no problems key, as a working cooler has.
        public static string[] ProblemsIn(Dictionary<string, object> described)
        {
            object problems;
            return described != null && described.TryGetValue("problems", out problems) && problems is string[] ? (string[])problems : new string[0];
        }

        // A cooler or vent not yet built: its sides and what would keep it from working.
        public static Dictionary<string, object> Preview(Map map, BuildableDef buildable, IntVec3 position, Rot4 rot)
        {
            ThingDef def = buildable as ThingDef;
            if (map == null || def == null || !position.InBounds(map) || !IsCooler(def) && !IsVent(def) && !def.HasComp(typeof(CompTempControl)))
            {
                return null;
            }
            bool cooler = IsCooler(def);
            List<string> problems = Problems(map, def, position, rot);
            if (!cooler && !IsVent(def))
            {
                // A heater warms the room it stands in.
                Room own = position.GetRoom(map);
                if (own == null || own.UsesOutdoorTemperature)
                {
                    problems.Add("heater would be outdoors, where it warms nothing.");
                }
                return Dto.Obj(
                    Dto.Field("kind", "heater"),
                    Dto.Field("heats", Side(map, position)),
                    Dto.Field("problems", problems.Count == 0 ? null : problems.ToArray()));
            }
            Dictionary<string, object> dto = Dto.Obj(
                Dto.Field("kind", cooler ? "cooler" : "vent"),
                Dto.Field("problems", problems.Count == 0 ? null : problems.ToArray()));
            if (cooler)
            {
                dto["coldSide"] = Side(map, ColdSide(position, rot));
                dto["hotSide"] = Side(map, HotSide(position, rot));
            }
            else
            {
                dto["sides"] = new[] { Side(map, ColdSide(position, rot)), Side(map, HotSide(position, rot)) };
            }
            return dto;
        }

        // The rooms coolers on the map are set to cool, with the coolers.
        public static Dictionary<Room, List<Building>> CooledRooms(Map map)
        {
            Dictionary<Room, List<Building>> rooms = new Dictionary<Room, List<Building>>();
            foreach (Building building in map.listerBuildings.allBuildingsColonist.Where(each => IsCooler(each.def)))
            {
                IntVec3 cold = ColdSide(building.Position, building.Rotation);
                Room room = cold.InBounds(map) && !cold.Impassable(map) ? cold.GetRoom(map) : null;
                if (room == null || room.UsesOutdoorTemperature)
                {
                    continue;
                }
                List<Building> list;
                if (!rooms.TryGetValue(room, out list))
                {
                    rooms[room] = list = new List<Building>();
                }
                list.Add(building);
            }
            return rooms;
        }

        // Stored food that rots where it lies now (above 0 °C, CompRottable), by room (null: outdoors).
        public static Dictionary<Room, List<Thing>> RottingInStorage(Map map)
        {
            Dictionary<Room, List<Thing>> rooms = new Dictionary<Room, List<Thing>>();
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
            {
                CompRottable rottable = thing.TryGetComp<CompRottable>();
                if (rottable == null || !thing.Spawned || !thing.IsInAnyStorage() || thing.Position.Fogged(map) || rottable.Stage != RotStage.Fresh)
                {
                    continue;
                }
                if (GenTemperature.RotRateAtTemperature(thing.AmbientTemperature) <= 0f)
                {
                    continue;
                }
                Room room = thing.GetRoom();
                Room key = room == null || room.UsesOutdoorTemperature ? null : room;
                List<Thing> list;
                if (!rooms.TryGetValue(key ?? NoRoom(map), out list))
                {
                    rooms[key ?? NoRoom(map)] = list = new List<Thing>();
                }
                list.Add(thing);
            }
            return rooms;
        }

        // A stack in storage is a risk when it will rot within a quadrum (GenDate.DaysPerQuadrum,
        // 15 days, a season) at the temperature it is at now: CompRottable.TicksUntilRotAtCurrentTemp,
        // the game's own rot rate. Herbal medicine and the like, which keep for months, are left out.
        public const int SoonDays = GenDate.DaysPerQuadrum;

        public static bool RotsSoon(Thing thing)
        {
            CompRottable rottable = thing.TryGetComp<CompRottable>();
            return rottable != null && rottable.TicksUntilRotAtCurrentTemp < SoonDays * GenDate.TicksPerDay;
        }

        // What is rotting, by def: stacks, items, and the days until the soonest stack rots here.
        public static object[] Rotting(IEnumerable<Thing> things, int limit)
        {
            return things.GroupBy(thing => thing.def)
                .Select(group => new { Def = group.Key, Things = group.ToList(), Days = group.Min(thing => thing.TryGetComp<CompRottable>().TicksUntilRotAtCurrentTemp) / (float)GenDate.TicksPerDay })
                .OrderBy(group => group.Days)
                .Take(limit)
                .Select(group => (object)Dto.Obj(
                    Dto.Field("defName", group.Def.defName),
                    Dto.Field("label", group.Def.label),
                    Dto.Field("food", group.Def.IsNutritionGivingIngestible),
                    Dto.Field("stacks", group.Things.Count),
                    Dto.Field("items", group.Things.Sum(thing => thing.stackCount)),
                    Dto.Field("daysUntilRot", (float)Math.Round(group.Days, 1)),
                    Dto.Field("ids", group.Things.Take(3).Select(thing => (object)ReadUtil.ThingId(thing)).ToArray())))
                .ToArray();
        }

        // Outdoor storage is keyed under the map's outdoor room.
        private static Room NoRoom(Map map)
        {
            return map.regionGrid.AllRooms.FirstOrDefault(room => room.UsesOutdoorTemperature) ?? map.regionGrid.AllRooms.First();
        }
    }
}
