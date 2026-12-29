using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Read;
using Verse;
using Verse.AI;

namespace RiMCP.Command
{
    // order_pawn order=clean: the right-click "Prioritize cleaning" (FloatMenuOptionProvider_WorkGivers
    // with WorkGiver_CleanFilth) for every filth in a room, or within a few cells of one outdoors.
    // The game's menu does it one filth at a time and each job takes up to 15 filth near the first in
    // the same room; this issues the first as the menu does and queues the rest, each with the menu's
    // checks, and says what it could not queue and why.
    internal static class CleanOrder
    {
        // Outdoors there is no room, so the filth near the cell is taken.
        public const int OutdoorRadius = 5;

        internal static Dictionary<string, object> Give(Map map, Pawn pawn, string targetId, int? x, int? z, bool queue, out bool issued, out string reason)
        {
            issued = false;
            reason = null;
            List<Thing> filth = Targets(map, targetId, x, z, out string where);
            WorkGiverDef giverDef = DefDatabase<WorkGiverDef>.AllDefsListForReading.FirstOrDefault(def => def.giverClass == typeof(WorkGiver_CleanFilth));
            WorkGiver_Scanner giver = giverDef == null ? null : giverDef.Worker as WorkGiver_Scanner;
            Dictionary<string, object> data = Dto.Obj(Dto.Field("where", where), Dto.Field("filth", filth.Count));
            if (giver == null)
            {
                reason = "This game has no cleaning work giver.";
                return data;
            }
            AcceptanceReport gate = FloatMenuMakerMap.ShouldGenerateFloatMenuForPawn(pawn);
            string pawnRefusal = !gate.Accepted ? (string.IsNullOrWhiteSpace(gate.Reason) ? "The pawn cannot take orders right now." : gate.Reason.StripTags())
                : PawnRefusal(pawn, giver);
            if (pawnRefusal != null)
            {
                reason = pawnRefusal;
                return data;
            }
            HashSet<Thing> covered = new HashSet<Thing>();
            Dictionary<string, int> skipped = new Dictionary<string, int>();
            int jobs = 0;
            foreach (Thing thing in filth.OrderBy(each => each.Position.DistanceToSquared(pawn.Position)))
            {
                if (covered.Contains(thing))
                {
                    continue;
                }
                string why = FilthRefusal(map, pawn, giver, thing);
                if (why != null)
                {
                    skipped[why] = (skipped.TryGetValue(why, out int count) ? count : 0) + 1;
                    continue;
                }
                Job job = giver.JobOnThing(pawn, thing, true);
                if (job == null)
                {
                    skipped["no cleaning job offered"] = (skipped.TryGetValue("no cleaning job offered", out int none) ? none : 0) + 1;
                    continue;
                }
                job.workGiverDef = giverDef;
                foreach (LocalTargetInfo target in job.GetTargetQueue(TargetIndex.A))
                {
                    if (target.HasThing)
                    {
                        covered.Add(target.Thing);
                    }
                }
                covered.Add(thing);
                bool taken = jobs == 0 && !queue
                    ? pawn.jobs.TryTakeOrderedJobPrioritizedWork(job, giver, thing.Position)
                    : pawn.jobs.TryTakeOrderedJob(job, giverDef.tagToGive, requestQueueing: true);
                if (taken)
                {
                    jobs++;
                }
            }
            issued = jobs > 0;
            if (!issued)
            {
                reason = filth.Count == 0 ? "There is no filth there." : "No filth there can be cleaned: " + string.Join("; ", skipped.Select(pair => pair.Key + " (" + pair.Value + ")").ToArray()) + ".";
            }
            data["jobs"] = jobs;
            data["filthCovered"] = covered.Count;
            data["notCleaned"] = skipped.Count == 0 ? null : skipped.Select(pair => (object)Dto.Obj(Dto.Field("reason", pair.Key), Dto.Field("count", pair.Value))).ToArray();
            return data;
        }

        // The filth in the room named by a room id, a filth id or a cell; outdoors, near the cell.
        private static List<Thing> Targets(Map map, string targetId, int? x, int? z, out string where)
        {
            IntVec3 cell;
            Room room = null;
            if (!string.IsNullOrWhiteSpace(targetId))
            {
                Thing filth = map.listerThings.ThingsInGroup(ThingRequestGroup.Filth).FirstOrDefault(thing => thing.Spawned && !thing.Position.Fogged(map) && (thing.ThingID == targetId.Trim() || thing.GetUniqueLoadID() == targetId.Trim()));
                if (filth != null)
                {
                    cell = filth.Position;
                }
                else
                {
                    room = RoomReadService.Find(map, targetId, null, null);
                    cell = room.FirstRegion.AnyCell;
                }
            }
            else if (x.HasValue && z.HasValue)
            {
                cell = new IntVec3(x.Value, 0, z.Value);
                if (!cell.InBounds(map))
                {
                    throw new CommandException(400, "x and z are outside the map.");
                }
            }
            else
            {
                throw new CommandException(400, "A clean order needs targetId (a room id from get_environment or get_room, or a filth id from find_things filth=true) or x and z.");
            }
            room = room ?? cell.GetRoom(map);
            IEnumerable<Thing> all = map.listerThings.ThingsInGroup(ThingRequestGroup.Filth).Where(thing => thing.Spawned && !thing.Position.Fogged(map));
            if (room != null && !room.TouchesMapEdge && !room.IsDoorway)
            {
                where = "room " + EnvironmentReadService.RoomId(map, room);
                return all.Where(thing => thing.GetRoom() == room).ToList();
            }
            where = "within " + OutdoorRadius + " cells of (" + cell.x + ", " + cell.z + ")";
            return all.Where(thing => thing.Position.DistanceTo(cell) <= OutdoorRadius).ToList();
        }

        // The menu's refusals that hold for every filth: missing capacity, the work disabled, or the
        // pawn not assigned to cleaning.
        private static string PawnRefusal(Pawn pawn, WorkGiver_Scanner giver)
        {
            if (pawn.Drafted && !giver.def.canBeDoneWhileDrafted)
            {
                return "The pawn is drafted; undraft it to clean.";
            }
            PawnCapacityDef capacity = giver.MissingRequiredCapacity(pawn);
            if (capacity != null)
            {
                return "CannotMissingHealthActivities".Translate(capacity.label).ToString().StripTags();
            }
            if (pawn.WorkTagIsDisabled(giver.def.workTags))
            {
                return "CannotPrioritizeWorkGiverDisabled".Translate(giver.def.label).ToString().StripTags();
            }
            WorkTypeDef workType = giver.def.workType;
            if (pawn.workSettings == null || pawn.workSettings.GetPriority(workType) == 0)
            {
                return (pawn.WorkTypeIsDisabled(workType) ? "CannotPrioritizeWorkTypeDisabled".Translate(workType.gerundLabel) : "CannotPrioritizeNotAssignedToWorkType".Translate(workType.gerundLabel)).ToString().StripTags();
            }
            return null;
        }

        // WorkGiver_CleanFilth.HasJobOnThing's rules, named, then the menu's forbidden and path checks.
        private static string FilthRefusal(Map map, Pawn pawn, WorkGiver_Scanner giver, Thing thing)
        {
            if (!map.areaManager.Home[thing.Position])
            {
                return "outside the Home area";
            }
            Filth filth = thing as Filth;
            if (filth != null && filth.TicksSinceThickened < 600)
            {
                return "just made; cleanable in a few seconds";
            }
            if (!pawn.CanReserve(thing, 1, -1, null, true))
            {
                return "reserved by another pawn";
            }
            if (!giver.HasJobOnThing(pawn, thing, true))
            {
                return "not cleanable now";
            }
            if (thing.IsForbidden(pawn))
            {
                return thing.Position.InAllowedArea(pawn) ? "forbidden" : "outside the pawn's allowed area";
            }
            if (!pawn.CanReach(thing, giver.PathEndMode, Danger.Deadly))
            {
                return "no path";
            }
            return null;
        }
    }
}
