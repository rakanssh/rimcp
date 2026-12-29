using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    internal static class ResourceReadService
    {
        public static BridgeResponse ListResources(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);

            List<ResourceGroup> groups = CollectResources(context.Map).ToList();
            IEnumerable<ResourceGroup> source = groups
                .OrderBy(group => group.Group, StringComparer.Ordinal)
                .ThenBy(group => group.DefName, StringComparer.Ordinal);
            Page<ResourceGroup> page = new Page<ResourceGroup>(source, context.Request);
            object[] resources = page.Items
                .Select(group => context.Request.IdsOnly ? group.DefName : SerializeResourceGroup(group, context.Request.Detail))
                .ToArray();

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("summary", SummarizeResources(context.Map, groups)),
                Dto.Field("resources", resources)), page.Truncated, page.NextCursor);
        }

        public static object SummarizeResources(Map map, List<ResourceGroup> groups)
        {
            int foodTypes = groups.Count(group => group.Nutrition > 0f);
            return Dto.Obj(
                Dto.Field("trackedTypes", groups.Count),
                Dto.Field("foodTypes", foodTypes),
                Dto.Field("storedHumanNutrition", StoredHumanNutrition(map)),
                Dto.Field("meals", Split(groups.Where(group => group.IsMeal))),
                Dto.Field("medicine", Split(groups.Where(group => group.IsMedicine))),
                Dto.Field("countsFrom", "stored is what the game's Low food and Low medicine alerts count: things in stockpiles and shelves (ResourceCounter). outsideStorage lies elsewhere on the map, unhauled, and the alerts leave it out."));
        }

        // Stored (in a stockpile or shelf, as ResourceCounter counts) apart from the rest on the map.
        private static object Split(IEnumerable<ResourceGroup> groups)
        {
            List<ResourceGroup> list = groups.ToList();
            int total = list.Sum(group => group.Count), stored = list.Sum(group => group.Stored);
            return Dto.Obj(Dto.Field("stored", stored), Dto.Field("outsideStorage", total - stored), Dto.Field("total", total));
        }

        // The food the game counts for the Low food alert: fresh, unfogged, human-edible food in
        // storage. Summing every ingestible on the map would include corpses, hay, and food lying
        // outside storage.
        public static float StoredHumanNutrition(Map map)
        {
            return map == null ? 0f : FoodSample.Take(map).Total;
        }

        public static IEnumerable<ResourceGroup> CollectResources(Map map)
        {
            Dictionary<string, ResourceGroup> groups = new Dictionary<string, ResourceGroup>();
            if (map == null || map.listerThings == null)
            {
                yield break;
            }

            // The haulable group holds spawned items without the plants, rocks, filth, and
            // buildings that make up most of AllThings on a developed map. Items under fog, such as
            // an unopened shrine's loot, are hidden from the player and left out.
            foreach (Thing thing in map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver))
            {
                if (thing == null || thing.def == null || !thing.Spawned || thing.Position.Fogged(map))
                {
                    continue;
                }

                ResourceGroup group;
                if (!groups.TryGetValue(thing.def.defName, out group))
                {
                    group = new ResourceGroup(thing.def);
                    groups[thing.def.defName] = group;
                }
                group.Count += Math.Max(1, thing.stackCount);
                if (thing.IsInAnyStorage())
                {
                    group.Stored += Math.Max(1, thing.stackCount);
                }
                group.Stacks++;
                group.HitPoints += thing.HitPoints;
                if (thing.IsForbidden(Faction.OfPlayer))
                {
                    group.ForbiddenStacks++;
                }
                if (!thing.Position.Roofed(map))
                {
                    group.UnroofedStacks++;
                }
                CompRottable rottable = thing.TryGetComp<CompRottable>();
                if (rottable != null)
                {
                    group.RottableStacks++;
                    group.MinTicksToRot = group.MinTicksToRot < 0 ? rottable.TicksUntilRotAtCurrentTemp : Math.Min(group.MinTicksToRot, rottable.TicksUntilRotAtCurrentTemp);
                }
                group.Nutrition += Math.Max(1, thing.stackCount) * NutritionPerUnit(thing.def);
            }

            foreach (ResourceGroup group in groups.Values)
            {
                yield return group;
            }
        }

        private static object SerializeResourceGroup(ResourceGroup group, ReadDetail detail)
        {
            Dictionary<string, object> dto = Dto.Obj(
                Dto.Field("defName", group.DefName),
                Dto.Field("label", group.Label),
                Dto.Field("group", group.Group),
                Dto.Field("thingCategories", group.ThingCategories),
                Dto.Field("count", group.Count),
                Dto.Field("stored", group.Stored),
                Dto.Field("stacks", group.Stacks),
                Dto.Field("estimatedNutrition", group.Nutrition),
                Dto.Field("forbiddenStacks", group.ForbiddenStacks),
                Dto.Field("unroofedStacks", group.UnroofedStacks));

            if (group.MinTicksToRot >= 0)
            {
                dto["minTicksToRot"] = group.MinTicksToRot;
            }
            if (detail != ReadDetail.Summary)
            {
                dto["averageHitPoints"] = group.Stacks == 0 ? 0 : group.HitPoints / group.Stacks;
                dto["isMedicine"] = group.IsMedicine;
                dto["isMeal"] = group.IsMeal;
                dto["isRottable"] = group.RottableStacks > 0;
            }
            return dto;
        }

        public static float NutritionPerUnit(ThingDef def)
        {
            return def == null || def.ingestible == null ? 0f : def.ingestible.CachedNutrition;
        }

        public sealed class ResourceGroup
        {
            public readonly string DefName;
            public readonly string Label;
            public readonly string Group;
            public readonly object ThingCategories;
            public readonly bool IsMedicine;
            public readonly bool IsMeal;
            public int Count;
            // In a stockpile or on a shelf, as the game's ResourceCounter counts.
            public int Stored;
            public int Stacks;
            public int HitPoints;
            public int ForbiddenStacks;
            public int UnroofedStacks;
            public int RottableStacks;
            public int MinTicksToRot = -1;
            public float Nutrition;

            public ResourceGroup(ThingDef def)
            {
                DefName = def.defName;
                Label = ReadUtil.DefLabel(def);
                ThingCategories = def.thingCategories == null
                    ? new object[0]
                    : def.thingCategories.Select(category => category.defName).OrderBy(name => name).ToArray();
                Group = FirstCategory(def);
                IsMedicine = IsDefMedicine(def);
                IsMeal = IsDefMeal(def);
            }

            private static string FirstCategory(ThingDef def)
            {
                if (def.thingCategories != null && def.thingCategories.Count > 0)
                {
                    return def.thingCategories.OrderBy(category => category.defName).First().defName;
                }
                return def.category.ToString();
            }

            private static bool IsDefMedicine(ThingDef def)
            {
                return def.IsMedicine;
            }

            private static bool IsDefMeal(ThingDef def)
            {
                return def.ingestible != null && def.ingestible.IsMeal;
            }
        }
    }
}
