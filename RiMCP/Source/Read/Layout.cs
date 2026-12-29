using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;
using Verse.AI;

namespace RiMCP.Read
{
    // Layout sanity the game lets through: doors whose way in or out is built over, and rooms or
    // buildings colonists cannot get to (map.reachability, as the colony's pawns path).
    internal static class Layout
    {
        // A door's two walkable sides: the neighbours across from each other that are not walls,
        // judged by the axis whose sides are both impassable (the wall it sits in).
        public static List<IntVec3> DoorSides(Map map, IntVec3 door)
        {
            IntVec3 north = door + IntVec3.North, south = door + IntVec3.South, east = door + IntVec3.East, west = door + IntVec3.West;
            bool eastWestWall = Blocked(map, east) && Blocked(map, west);
            bool northSouthWall = Blocked(map, north) && Blocked(map, south);
            if (eastWestWall && !northSouthWall)
            {
                return new List<IntVec3> { north, south };
            }
            if (northSouthWall && !eastWestWall)
            {
                return new List<IntVec3> { east, west };
            }
            // No clear wall line: every side counts.
            return new List<IntVec3> { north, south, east, west };
        }

        // Impassable now, or once a planned impassable building (blueprint or frame) is built.
        public static bool Blocked(Map map, IntVec3 cell)
        {
            if (!cell.InBounds(map))
            {
                return true;
            }
            if (cell.Impassable(map))
            {
                return true;
            }
            return cell.GetThingList(map).Any(thing => (thing is Blueprint || thing is Frame) && thing.def.entityDefToBuild is ThingDef && ((ThingDef)thing.def.entityDefToBuild).passability == Traversability.Impassable);
        }

        private static bool IsDoor(BuildableDef def)
        {
            ThingDef thing = def as ThingDef;
            return thing != null && thing.IsDoor;
        }

        private static IEnumerable<Thing> DoorsAround(Map map, CellRect rect)
        {
            return rect.ExpandedBy(1).ClipInsideMap(map).Cells.SelectMany(cell => cell.GetThingList(map))
                .Where(thing => thing.def.IsDoor || (thing is Blueprint || thing is Frame) && IsDoor(thing.def.entityDefToBuild)).Distinct();
        }

        // Warnings for placing def at center: none for a floor or anything already allowed through.
        public static string[] Warnings(Map map, BuildableDef def, IntVec3 center, Rot4 rot)
        {
            List<string> warnings = new List<string>();
            ThingDef thing = def as ThingDef;
            if (thing == null || !center.InBounds(map))
            {
                return null;
            }
            CellRect rect = GenAdj.OccupiedRect(center, rot, thing.Size);
            // A cooler or vent that would do nothing as placed (rotation picks its sides).
            warnings.AddRange(TempControl.Problems(map, thing, center, rot));
            bool impassable = thing.passability == Traversability.Impassable;
            if (thing.IsDoor)
            {
                foreach (IntVec3 side in DoorSides(map, center))
                {
                    if (Blocked(map, side))
                    {
                        warnings.Add("The door would open into something impassable at " + side.x + "," + side.z + ".");
                    }
                }
                return warnings.Count == 0 ? null : warnings.ToArray();
            }
            foreach (Thing door in DoorsAround(map, rect))
            {
                if (rect.Contains(door.Position))
                {
                    continue;
                }
                List<IntVec3> sides = DoorSides(map, door.Position);
                List<IntVec3> covered = sides.Where(rect.Contains).ToList();
                if (covered.Count == 0)
                {
                    continue;
                }
                string name = (door is Blueprint || door is Frame ? "the planned door" : "the door") + " at " + door.Position.x + "," + door.Position.z;
                bool sealedOff = impassable && sides.Where(side => !rect.Contains(side)).All(side => Blocked(map, side));
                warnings.Add(sealedOff
                    ? "It would seal " + name + ": nothing walkable would be left on its sides."
                    : impassable
                        ? "It would block one side of " + name + ", so the door leads nowhere that way."
                        : "It would stand right in front of " + name + ", in the way of everyone using it.");
            }
            if (impassable)
            {
                // A room whose only walkable way in is through the footprint.
                foreach (IntVec3 cell in rect.ExpandedBy(1).ClipInsideMap(map).EdgeCells)
                {
                    Room room = cell.GetRoom(map);
                    if (room == null || room.TouchesMapEdge || room.IsHuge || Blocked(map, cell))
                    {
                        continue;
                    }
                    List<Thing> doors = room.ContainedAndAdjacentThings.Where(each => each.def.IsDoor).ToList();
                    if (doors.Count > 0 && doors.All(door => DoorSides(map, door.Position).Where(side => side.GetRoom(map) != room).All(side => Blocked(map, side) || rect.Contains(side))))
                    {
                        string line = "It would leave the room at " + cell.x + "," + cell.z + " with no walkable way in.";
                        if (!warnings.Contains(line))
                        {
                            warnings.Add(line);
                        }
                        break;
                    }
                }
            }
            return warnings.Count == 0 ? null : warnings.ToArray();
        }

        // Whether the colony's pawns can get to a thing: onto it when it can be stood on, else next to it.
        public static bool ColonyCanReach(Thing thing)
        {
            Map map = thing.MapHeld;
            if (map == null)
            {
                return false;
            }
            CellRect rect = thing.OccupiedRect();
            IEnumerable<IntVec3> cells = rect.ExpandedBy(1).ClipInsideMap(map).Cells;
            return cells.Any(cell => cell.Standable(map) && map.reachability.CanReachColony(cell));
        }

        // A room: its doors, where each side of each leads, and whether colonists reach it.
        public static object Room(Map map, IntVec3 cell, Pawn pawn)
        {
            Room room = cell.GetRoom(map);
            if (room == null)
            {
                return null;
            }
            bool outdoors = room.TouchesMapEdge || room.IsHuge;
            List<Thing> doors = outdoors ? new List<Thing>() : room.ContainedAndAdjacentThings.Where(each => each.def.IsDoor).Distinct().ToList();
            return Dto.Obj(
                Dto.Field("role", room.Role == null ? null : room.Role.defName),
                Dto.Field("label", room.GetRoomRoleLabel().CapitalizeFirst()),
                Dto.Field("cells", outdoors ? null : (object)room.CellCount),
                Dto.Field("outdoors", outdoors ? (object)true : null),
                Dto.Field("doors", outdoors ? null : doors.Select(door => (object)Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(door)),
                    Dto.Field("position", ReadUtil.Cell(door.Position)),
                    Dto.Field("sides", DoorSides(map, door.Position).Select(side => (object)Dto.Obj(
                        Dto.Field("cell", ReadUtil.Cell(side)),
                        Dto.Field("inside", side.InBounds(map) && side.GetRoom(map) == room),
                        Dto.Field("walkable", !Blocked(map, side)),
                        Dto.Field("colonyReaches", side.InBounds(map) && !Blocked(map, side) && map.reachability.CanReachColony(side)))).ToArray()))).ToArray()),
                Dto.Field("noDoors", !outdoors && doors.Count == 0 ? (object)true : null));
        }

        // check_reachable: a cell or thing, whether the colony (or one pawn) can get there, and its room.
        public static BridgeResponse CheckReachable(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            Map map = context.Map;
            LocalTargetInfo target = RiMCP.Command.Targets.Parse(map, context.Request.Get("targetId"), context.Request.OptionalInt("x"), context.Request.OptionalInt("z"), "target");
            if (!target.IsValid)
            {
                throw new BridgeException(400, "Give targetId, or x and z.");
            }
            string pawnId = context.Request.Get("pawnId");
            Pawn pawn = string.IsNullOrWhiteSpace(pawnId) ? null : PawnReadService.FindPawn(map, pawnId);
            if (!string.IsNullOrWhiteSpace(pawnId) && pawn == null)
            {
                throw new BridgeException(404, "Pawn not found.");
            }
            IntVec3 cell = target.HasThing ? target.Thing.Position : target.Cell;
            bool colony = target.HasThing ? ColonyCanReach(target.Thing) : cell.Standable(map) && map.reachability.CanReachColony(cell);
            List<Pawn> colonists = map.mapPawns.FreeColonistsSpawned.ToList();
            List<Pawn> cannot = colonists.Where(each => !each.Downed && !each.CanReach(target, PathEndMode.Touch, Danger.Deadly)).ToList();
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("target", RiMCP.Command.Targets.Describe(target)),
                Dto.Field("colonyReaches", colony),
                Dto.Field("pawn", pawn == null ? null : SummaryDto.Pawn(pawn)),
                Dto.Field("pawnReaches", pawn == null ? null : (object)pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly)),
                Dto.Field("pawnReachesSafely", pawn == null ? null : (object)pawn.CanReach(target, PathEndMode.Touch, Danger.Some)),
                Dto.Field("colonistsWhoCannot", cannot.Count == 0 ? null : cannot.Select(each => (object)SummaryDto.Pawn(each)).ToArray()),
                Dto.Field("room", Room(map, cell, pawn))));
        }
    }
}
