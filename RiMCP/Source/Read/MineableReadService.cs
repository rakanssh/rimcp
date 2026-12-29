using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    // Where the ore is: mineable rock (ThingDef.mineable) other than plain stone, by def, in
    // clusters of touching cells, with yield (building.mineableYield of building.mineableThing)
    // and the mining already designated. Unexplored cells are left out, as the player sees them.
    internal static class MineableReadService
    {
        private const int MaxClustersPerDef = 25;

        public static BridgeResponse FindMineables(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            Map map = context.Map;
            string defName = context.Request.Get("defName");
            ThingDef only = null;
            if (!string.IsNullOrWhiteSpace(defName))
            {
                only = DefDatabase<ThingDef>.GetNamedSilentFail(defName.Trim());
                if (only == null || !only.mineable)
                {
                    throw new BridgeException(400, "'" + defName + "' is not a mineable ThingDef, such as MineableSteel.");
                }
            }
            int? x = context.Request.OptionalInt("x"), z = context.Request.OptionalInt("z");
            IntVec3 from = x.HasValue && z.HasValue ? new IntVec3(x.Value, 0, z.Value) : map.Center;
            bool rock = context.Request.OptionalBool("includeRock") == true;

            Dictionary<ThingDef, List<Thing>> byDef = new Dictionary<ThingDef, List<Thing>>();
            foreach (Thing thing in map.listerThings.AllThings.Where(each => each.def.mineable).ToList())
            {
                if (!thing.def.mineable || !thing.Spawned || thing.Position.Fogged(map) || only != null && thing.def != only)
                {
                    continue;
                }
                List<Thing> list;
                if (!byDef.TryGetValue(thing.def, out list))
                {
                    byDef[thing.def] = list = new List<Thing>();
                }
                list.Add(thing);
            }

            List<object> ores = new List<object>();
            List<object> rocks = new List<object>();
            foreach (KeyValuePair<ThingDef, List<Thing>> pair in byDef.OrderBy(each => each.Key.defName))
            {
                ThingDef def = pair.Key;
                bool plain = IsPlainRock(def);
                if (plain && only == null)
                {
                    if (rock)
                    {
                        rocks.Add(Dto.Obj(Dto.Field("defName", def.defName), Dto.Field("label", def.LabelCap.ToString()), Dto.Field("cells", pair.Value.Count)));
                    }
                    continue;
                }
                ThingDef yields = def.building == null ? null : def.building.mineableThing;
                int perCell = def.building == null ? 0 : def.building.EffectiveMineableYield;
                List<List<Thing>> clusters = Clusters(map, pair.Value);
                ores.Add(Dto.Obj(
                    Dto.Field("defName", def.defName),
                    Dto.Field("label", def.LabelCap.ToString()),
                    Dto.Field("yields", yields == null ? null : yields.defName),
                    Dto.Field("yieldPerCell", perCell),
                    Dto.Field("cells", pair.Value.Count),
                    Dto.Field("designated", pair.Value.Count(Designated)),
                    Dto.Field("clusterCount", clusters.Count),
                    Dto.Field("clusters", clusters
                        .Select(cluster => new { cluster, distance = cluster.Min(thing => (float)Math.Sqrt(thing.Position.DistanceToSquared(from))) })
                        .OrderBy(each => each.distance)
                        .Take(MaxClustersPerDef)
                        .Select(each =>
                        {
                            CellRect rect = CellRect.FromLimits(each.cluster.Min(t => t.Position.x), each.cluster.Min(t => t.Position.z), each.cluster.Max(t => t.Position.x), each.cluster.Max(t => t.Position.z));
                            return (object)Dto.Obj(
                                Dto.Field("rect", Dto.Obj(Dto.Field("x", rect.minX), Dto.Field("z", rect.minZ), Dto.Field("width", rect.Width), Dto.Field("height", rect.Height))),
                                Dto.Field("cells", each.cluster.Count),
                                Dto.Field("yield", each.cluster.Count * perCell),
                                Dto.Field("designated", each.cluster.Count(Designated)),
                                Dto.Field("distance", (float)Math.Round(each.distance, 1)));
                        }).ToArray())));
            }
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("from", ReadUtil.Cell(from)),
                Dto.Field("ores", ores.ToArray()),
                Dto.Field("rock", rock ? rocks.ToArray() : null)));
        }

        // Plain stone: rock that yields its own chunks (or nothing), not ore.
        private static bool IsPlainRock(ThingDef def)
        {
            ThingDef yields = def.building == null ? null : def.building.mineableThing;
            return yields == null || yields.thingCategories != null && yields.thingCategories.Contains(ThingCategoryDefOf.StoneChunks);
        }

        private static bool Designated(Thing thing)
        {
            return thing.Map.designationManager.DesignationAt(thing.Position, DesignationDefOf.Mine) != null
                || thing.Map.designationManager.DesignationAt(thing.Position, DesignationDefOf.MineVein) != null;
        }

        // Touching cells (eight ways) of one def.
        private static List<List<Thing>> Clusters(Map map, List<Thing> things)
        {
            Dictionary<IntVec3, Thing> at = new Dictionary<IntVec3, Thing>();
            foreach (Thing thing in things)
            {
                at[thing.Position] = thing;
            }
            HashSet<IntVec3> seen = new HashSet<IntVec3>();
            List<List<Thing>> clusters = new List<List<Thing>>();
            foreach (Thing start in things)
            {
                if (!seen.Add(start.Position))
                {
                    continue;
                }
                List<Thing> cluster = new List<Thing>();
                Queue<IntVec3> open = new Queue<IntVec3>();
                open.Enqueue(start.Position);
                while (open.Count > 0)
                {
                    IntVec3 cell = open.Dequeue();
                    cluster.Add(at[cell]);
                    foreach (IntVec3 offset in GenAdj.AdjacentCells)
                    {
                        IntVec3 next = cell + offset;
                        if (at.ContainsKey(next) && seen.Add(next))
                        {
                            open.Enqueue(next);
                        }
                    }
                }
                clusters.Add(cluster);
            }
            return clusters;
        }
    }
}
