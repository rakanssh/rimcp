using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Threading.Tasks;
using RimWorld;
using Verse;

// Cells, retries, storage, growing zones and orders.
internal static partial class Program
{
    private static void OrdersTests()
    {
        Test("cell rectangles are bounded, clipped to the map, and de-duplicated", CheckCellRects);
        Test("rejected cells are all counted but listed only up to a cap", () =>
        {
            object outcomes = Activator.CreateInstance(mod.GetType("RiMCP.Command.CellOutcomes", true), true);
            MethodInfo reject = outcomes.GetType().GetMethod("Reject");
            for (int i = 0; i < 250; i++) reject.Invoke(outcomes, new object[] { new IntVec3(i, 0, 0), "blocked" });
            var dto = (Dictionary<string, object>)outcomes.GetType().GetMethod("ToDto").Invoke(outcomes, null);
            Check((int)dto["rejectedCount"] == 250 && ((object[])dto["rejected"]).Length == 200 && (bool)dto["rejectedListTruncated"], "every rejection must be counted and the list capped");
        });
        Test("a retry returns the first result whatever its outcome, without running again, and refuses a reused id", CheckReceipts);
        Test("list query fields split on commas, and unknown defNames are refused", () =>
        {
            DefDatabase<ThingCategoryDef>.Add(Category("RegressionChunks"));
            MethodInfo fromUri = mod.GetType("RiMCP.Read.ReadRequest", true).GetMethod("FromUri", Static);
            Func<string, object> request = query => fromUri.Invoke(null, new object[] { new Uri("http://127.0.0.1/v1/things?" + query) });
            object known = request("excludeCategory=RegressionChunks,%20RegressionChunks&layers=");
            string[] items = (string[])known.GetType().GetMethod("List").Invoke(known, new object[] { "excludeCategory" });
            Check(items.Length == 2 && items.All(item => item == "RegressionChunks"), "list items must be split and trimmed");
            Check(((string[])known.GetType().GetMethod("List").Invoke(known, new object[] { "layers" })).Length == 0, "an empty list field has no items");
            MethodInfo defList = known.GetType().GetMethod("DefList").MakeGenericMethod(typeof(ThingCategoryDef));
            Check(((IList)defList.Invoke(known, new object[] { "excludeCategory" })).Count == 2, "known categories must resolve");
            object unknown = request("excludeCategory=RegressionChunks,NoSuchCategory");
            ExpectBridgeError(400, () => defList.Invoke(unknown, new object[] { "excludeCategory" }));
        });
        Test("storage accepts lists the top-level categories it takes fully, partly, or not at all", CheckStorageAccepts);
        Test("storage accepts names the building's own refusals and the ranges it takes", CheckStorageLimits);
        Test("growing zones read the game's own growth, rest, and light for each plant", () =>
        {
            Type growing = mod.GetType("RiMCP.Read.GrowingSummary", true);
            foreach (string name in new[] { "Resting", "HasEnoughLight", "GrowthPerTick" })
            {
                Delegate getter = (Delegate)growing.GetField(name, Static).GetValue(null);
                Check(getter.Method.DeclaringType == typeof(Plant), name + " must read the game's Plant member, not the fallback");
            }
        });
        Test("map layers leave out their rows when they mark nothing", CheckMapLayers);
        Test("order_pawn and designate offer exactly the kinds they handle, and queue reaches the handler", () =>
        {
            CheckOfferedKinds("order_pawn", "order", "RiMCP.Command.PawnOrderCommandService", "Orders");
            CheckOfferedKinds("designate", "kind", "RiMCP.Command.DesignationCommandService", "Kinds");
            object spec = Tool("order_pawn");
            Check(ToolProperties(spec).ContainsKey("queue") && Field<string[]>(spec, "BodyKeys").Contains("queue"), "queue must be in the schema and sent in the body");
            Check(new[] { "x", "z" }.All(Field<string[]>(spec, "BodyKeys").Contains), "move's cell must be sent in the body");
        });
        Test("each order button names the designate kind that gives its order, cell orders take only rects, and only paint takes a color, which it needs", () =>
        {
            Type service = mod.GetType("RiMCP.Command.DesignationCommandService", true);
            Dictionary<string, string> byTool = (Dictionary<string, string>)service.GetField("KindsByTool", Static).GetValue(null);
            string[] kinds = ((Array)service.GetField("Kinds", Static).GetValue(null)).Cast<object>().Select(kind => Field<string>(kind, "Name")).ToArray();
            foreach (KeyValuePair<string, string> pair in byTool)
            {
                Check(typeof(Designator).Assembly.GetType("RimWorld." + pair.Key) != null || typeof(Designator).Assembly.GetType("Verse." + pair.Key) != null, pair.Key + " must be a game designator");
                Check(pair.Value.Split(new[] { " or " }, StringSplitOptions.None).All(kinds.Contains), pair.Key + " must name designate kinds, not " + pair.Value);
            }
            Check(kinds.All(byTool.Values.SelectMany(value => value.Split(new[] { " or " }, StringSplitOptions.None)).Contains), "every designate kind must be named for its game tool");
            foreach (string body in new[]
            {
                "{\"kind\":\"smoothFloor\",\"thingIds\":[\"Steel1\"]}",
                "{\"kind\":\"removeFloor\",\"rects\":[{\"x\":0,\"z\":0,\"width\":2,\"height\":2}],\"defName\":\"Steel\"}",
                "{\"kind\":\"paint\",\"thingIds\":[\"Wall1\"]}",
                "{\"kind\":\"paint\",\"thingIds\":[\"Wall1\"],\"color\":\"NoSuchColor\"}",
                "{\"kind\":\"forbid\",\"thingIds\":[\"Steel1\"],\"color\":\"Structure_Red\"}"
            })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.DesignationCommandService", "Designate", Request("/v1/designations", "PUT", body), Route()));
            }
        });
    }

    private static void CheckCellRects()
    {
        // A 10x10 map is enough for bounds checks; nothing else on the map is touched.
        Map map = (Map)FormatterServices.GetUninitializedObject(typeof(Map));
        map.info = new MapInfo { Size = new IntVec3(10, 1, 10) };
        Type rectType = mod.GetType("RiMCP.Command.CellRectBody", true);
        Func<int, int, int, int, object> rect = (x, z, width, height) =>
        {
            object body = Activator.CreateInstance(rectType, true);
            rectType.GetProperty("X").SetValue(body, (int?)x);
            rectType.GetProperty("Z").SetValue(body, (int?)z);
            rectType.GetProperty("Width").SetValue(body, (int?)width);
            rectType.GetProperty("Height").SetValue(body, (int?)height);
            return body;
        };
        MethodInfo fromRects = mod.GetType("RiMCP.Command.CommandCells", true).GetMethod("FromRects", Static);
        Func<object[], object[]> cells = rects =>
        {
            Array typed = Array.CreateInstance(rectType, rects.Length);
            for (int i = 0; i < rects.Length; i++) typed.SetValue(rects[i], i);
            object[] args = { typed, map, "add", 0 };
            IList result = (IList)fromRects.Invoke(null, args);
            return new object[] { result.Count, (int)args[3] };
        };

        object[] clipped = cells(new[] { rect(8, 8, 4, 4) });
        Check((int)clipped[0] == 4 && (int)clipped[1] == 12, "cells off the map must be counted, not returned: " + clipped[0] + " in, " + clipped[1] + " out");
        object[] overlapping = cells(new[] { rect(0, 0, 3, 3), rect(1, 1, 3, 3) });
        Check((int)overlapping[0] == 14, "overlapping rectangles must not repeat cells");
        ExpectCommandError(400, () => cells(new[] { rect(0, 0, 61, 1) }));
        ExpectCommandError(400, () => cells(Enumerable.Range(0, 2).Select(i => rect(0, 0, 60, 31)).ToArray()));
    }

    private static void CheckStorageLimits()
    {
        ThingCategoryDef root = Category("RegressionLimitRoot");
        ThingCategoryDef corpses = Category("RegressionCorpses"), rocks = Category("RegressionRocks");
        root.childCategories.AddRange(new[] { corpses, rocks });
        ThingDef corpse = PlainDef("RegressionCorpse"), rock = PlainDef("RegressionRock");
        corpse.thingCategories = new List<ThingCategoryDef> { corpses };
        rock.thingCategories = new List<ThingCategoryDef> { rocks };
        corpses.childThingDefs.Add(corpse);
        rocks.childThingDefs.Add(rock);
        Func<string, ThingCategoryDef, Type, SpecialThingFilterDef> special = (name, parent, worker) =>
        {
            SpecialThingFilterDef def = (SpecialThingFilterDef)FormatterServices.GetUninitializedObject(typeof(SpecialThingFilterDef));
            def.defName = name;
            def.parentCategory = parent;
            def.configurable = true;
            def.workerClass = worker;
            DefDatabase<SpecialThingFilterDef>.Add(def);
            return def;
        };
        // Large corpses are some corpses; every rock is a cracked rock.
        SpecialThingFilterDef large = special("RegressionLargeCorpses", corpses, typeof(RegressionMatchAll));
        SpecialThingFilterDef cracked = special("RegressionCrackedRocks", rocks, typeof(RegressionAlwaysMatches));
        SpecialThingFilterDef unheld = special("RegressionUnheld", Category("RegressionElsewhere"), typeof(RegressionMatchAll));

        // A shelf-like building: it holds both, refuses large corpses and the unheld filter, and
        // only takes Normal quality or better. Its settings allow both but turn cracked rocks off.
        ThingFilter limit = new ThingFilter();
        limit.SetAllow(corpse, true);
        limit.SetAllow(rock, true);
        limit.SetAllow(large, false);
        limit.SetAllow(unheld, false);
        limit.AllowedQualityLevels = new QualityRange(QualityCategory.Normal, QualityCategory.Legendary);
        ThingFilter filter = new ThingFilter();
        filter.SetAllow(corpse, true);
        filter.SetAllow(rock, true);
        filter.SetAllow(cracked, false);
        filter.AllowedHitPointsPercents = new FloatRange(0.5f, 1f);
        filter.AllowedQualityLevels = new QualityRange(QualityCategory.Awful, QualityCategory.Excellent);

        MethodInfo accepts = mod.GetType("RiMCP.Read.StorageSummary", true).GetMethod("Accepts", Static, null, new[] { typeof(ThingFilter), typeof(ThingFilter), typeof(ThingCategoryDef) }, null);
        var dto = (Dictionary<string, object>)accepts.Invoke(null, new object[] { filter, limit, root });
        Check(!dto.ContainsKey("all") && ((string[])dto["some"]).SequenceEqual(new[] { "RegressionCorpses" }) && ((string[])dto["none"]).SequenceEqual(new[] { "RegressionRocks" }),
            "a special filter that is off makes its category partly accepted, or not at all when it refuses every kind in it");
        Check(dto["fixedSpecialFiltersOff"] is string[] fixedOff && fixedOff.SequenceEqual(new[] { "RegressionLargeCorpses" }),
            "the building's refusal must be named, but not one that cannot apply to anything it holds");
        Check(dto["specialFiltersOff"] is string[] ownOff && ownOff.SequenceEqual(new[] { "RegressionCrackedRocks" }), "the storage's own refusal must be named");
        var hitPoints = (Dictionary<string, object>)dto["hitPoints"];
        Check(Convert.ToDouble(hitPoints["min"]) == 0.5 && Convert.ToDouble(hitPoints["max"]) == 1.0, "a narrowed hit point range must be shown");
        var quality = (Dictionary<string, object>)dto["quality"];
        Check((string)quality["min"] == "Normal" && (string)quality["max"] == "Excellent", "quality is where the settings and the building overlap");
    }

    private static void CheckStorageAccepts()
    {
        Func<string, ThingDef> def = name =>
        {
            ThingDef thing = (ThingDef)FormatterServices.GetUninitializedObject(typeof(ThingDef));
            thing.defName = name;
            thing.virtualDefs = new List<ThingDef>();
            return thing;
        };
        ThingDef a1 = def("RegressionA1"), a2 = def("RegressionA2"), b1 = def("RegressionB1"), b2 = def("RegressionB2"), c1 = def("RegressionC1"), d1 = def("RegressionD1");
        ThingCategoryDef a = Category("RegressionA", a1);
        // A subcategory counts toward its top-level category, and a def listed twice counts once.
        a.childCategories.Add(Category("RegressionASub", a2, a1));
        ThingCategoryDef root = Category("RegressionRoot");
        root.childCategories.AddRange(new[] { a, Category("RegressionB", b1, b2), Category("RegressionC", c1), Category("RegressionD", d1) });
        // The storage can hold everything but C; it allows all of A, half of B, none of D.
        ThingFilter limit = new ThingFilter();
        foreach (ThingDef holdable in new[] { a1, a2, b1, b2, d1 }) limit.SetAllow(holdable, true);
        ThingFilter filter = new ThingFilter();
        foreach (ThingDef allowed in new[] { a1, a2, b1, c1 }) filter.SetAllow(allowed, true);

        MethodInfo accepts = mod.GetType("RiMCP.Read.StorageSummary", true).GetMethod("Accepts", Static, null, new[] { typeof(ThingFilter), typeof(ThingFilter), typeof(ThingCategoryDef) }, null);
        Func<ThingFilter, string> summary = bound =>
        {
            var dto = (Dictionary<string, object>)accepts.Invoke(null, new object[] { filter, bound, root });
            return string.Join(" ", new[] { "all", "some", "none" }.Where(dto.ContainsKey).Select(key => key + "=" + string.Join(",", (string[])dto[key])).ToArray());
        };
        string limited = summary(limit);
        Check(limited == "all=RegressionA some=RegressionB none=RegressionD", "categories the storage cannot hold must be left out: " + limited);
        string unlimited = summary(null);
        Check(unlimited == "all=RegressionA,RegressionC some=RegressionB none=RegressionD", "without a limit every category counts: " + unlimited);
        var plain = (Dictionary<string, object>)accepts.Invoke(null, new object[] { filter, null, root });
        Check(!plain.ContainsKey("mostlyAccepted"), "a category half refused is not mostly accepted");
        // Ten kinds, one of them added since the filter was set: named, so it can be allowed.
        ThingDef[] many = Enumerable.Range(1, 10).Select(index => def("RegressionE" + index)).ToArray();
        ThingCategoryDef wide = Category("RegressionWide", many);
        ThingCategoryDef wideRoot = Category("RegressionWideRoot");
        wideRoot.childCategories.Add(wide);
        ThingFilter older = new ThingFilter();
        foreach (ThingDef allowed in many.Take(9)) older.SetAllow(allowed, true);
        var mostly = (Dictionary<string, object>)accepts.Invoke(null, new object[] { older, null, wideRoot });
        var entry = mostly.ContainsKey("mostlyAccepted") ? (Dictionary<string, object>)((object[])mostly["mostlyAccepted"])[0] : null;
        Check(entry != null && (string)entry["category"] == "RegressionWide" && ((object[])entry["refused"]).Cast<string>().SequenceEqual(new[] { "RegressionE10" }), "a category refused for one kind in ten names it");
    }

    private static void CheckMapLayers()
    {
        Type service = mod.GetType("RiMCP.Read.MapViewReadService", true);
        object roof = ((Array)service.GetField("Layers", Static).GetValue(null)).GetValue(0);
        MethodInfo draw = service.GetNestedType("Grid", BindingFlags.NonPublic).GetMethod("Draw", Static);
        MethodInfo layerDto = service.GetMethod("LayerDto", Static);
        Func<Func<IntVec3, char>, Dictionary<string, object>> layer = symbol => (Dictionary<string, object>)layerDto.Invoke(null, new[] { roof, draw.Invoke(null, new object[] { 10, 20, 4, 3, symbol }) });

        Dictionary<string, object> open = layer(cell => cell.x == 10 ? '?' : '-');
        Check(open.Count == 1 && (int)open["markedCells"] == 0, "a layer that marks nothing must leave out its rows and legend");

        Dictionary<string, object> roofed = layer(cell => cell.x == 10 ? 'R' : cell.z == 22 ? '?' : '-');
        string[] rows = (string[])roofed["rows"];
        Check((int)roofed["markedCells"] == 3 && rows.Length == 3 && rows[0] == "R???" && rows[2] == "R---", "rows run north to south: " + string.Join("|", rows));
        string[] symbols = ((Dictionary<string, object>)roofed["legend"]).Keys.OrderBy(key => key, StringComparer.Ordinal).ToArray();
        Check(symbols.SequenceEqual(new[] { "-", "?", "R" }), "the legend lists only the symbols shown: " + string.Join(",", symbols));
    }
}
