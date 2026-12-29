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

// Bills, policies, surgery, trade, storage and the remaining reads.
internal static partial class Program
{
    private static void AdministrationTests()
    {
        Test("set_bill moves bills and takes the bill window's remaining settings, checked before anything runs", () =>
        {
            object setBill = Tool("set_bill"), addBill = Tool("add_bill_to_workshop");
            string[] settings = { "ingredientAllowAll", "ingredientDisallowAll", "ingredientAllow", "ingredientDisallow", "worker", "countEquipped", "countTainted", "countHitPointsMin", "countHitPointsMax", "countQualityMin", "countQualityMax", "countLimitToAllowedStuff", "countZoneId" };
            Check(settings.Concat(new[] { "position" }).All(Field<string[]>(setBill, "BodyKeys").Contains), "set_bill sends every bill setting and position in the body");
            Check(settings.All(Field<string[]>(addBill, "BodyKeys").Contains), "add_bill_to_workshop takes the same settings");
            Check(settings.All(ToolProperties(addBill).ContainsKey), "the settings are in add_bill_to_workshop's schema");
            foreach (string body in new[]
            {
                "{\"mode\":\"move\"}",
                "{\"mode\":\"move\",\"position\":-1}",
                "{\"mode\":\"move\",\"position\":1,\"suspended\":true}",
                "{\"mode\":\"update\",\"position\":1}",
                "{\"mode\":\"update\",\"ingredientAllowAll\":true,\"ingredientDisallowAll\":true}"
            })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.ProductionCommandService", "SetBill", Request("/v1/bills/Bill_1", "PUT", body), Route("id", "Bill_1")));
            }
        });
        Test("policies read in Observe and change in Administration, and each mode takes only its own fields", () =>
        {
            object read = Tool("list_policies"), change = Tool("set_policy");
            Check(Field<string>(read, "Group") == "observe" && Field<string>(read, "PathTemplate") == "/v1/policies" && new[] { "kind", "policyId" }.All(Field<string[]>(read, "QueryKeys").Contains), "list_policies reads /v1/policies with kind and policyId");
            Check(Field<string>(change, "Group") == "administration" && Field<string>(change, "Method") == "PUT" && new[] { "kind", "mode", "policyId", "label", "allow", "disallow", "drugs", "medical", "requestId", "expectedLoadId" }.All(Field<string[]>(change, "BodyKeys").Contains), "set_policy puts every field in the body");
            foreach (string body in new[]
            {
                "{\"mode\":\"create\"}",
                "{\"kind\":\"outfit\",\"mode\":\"create\"}",
                "{\"kind\":\"food\",\"mode\":\"tidy\"}",
                "{\"kind\":\"food\",\"mode\":\"create\",\"policyId\":\"FoodPolicy_1\"}",
                "{\"kind\":\"food\",\"mode\":\"delete\"}",
                "{\"kind\":\"food\",\"mode\":\"delete\",\"policyId\":\"FoodPolicy_1\",\"label\":\"x\"}",
                "{\"kind\":\"food\",\"mode\":\"rename\",\"policyId\":\"FoodPolicy_1\"}",
                "{\"kind\":\"food\",\"mode\":\"rename\",\"policyId\":\"FoodPolicy_1\",\"label\":\"Meals!\"}",
                "{\"kind\":\"food\",\"mode\":\"rename\",\"policyId\":\"FoodPolicy_1\",\"label\":\"A name far longer than the game allows\"}",
                "{\"kind\":\"food\",\"mode\":\"edit\",\"policyId\":\"FoodPolicy_1\"}",
                "{\"kind\":\"food\",\"mode\":\"edit\",\"policyId\":\"FoodPolicy_1\",\"allowAll\":true,\"disallowAll\":true}",
                "{\"kind\":\"food\",\"mode\":\"edit\",\"policyId\":\"FoodPolicy_1\",\"drugs\":[{\"drugDefName\":\"Beer\"}]}",
                "{\"kind\":\"drug\",\"mode\":\"edit\",\"policyId\":\"DrugPolicy_1\",\"allow\":[\"Beer\"]}",
                "{\"kind\":\"drug\",\"mode\":\"edit\",\"policyId\":\"DrugPolicy_1\",\"drugs\":[{\"drugDefName\":\"Beer\",\"daysFrequency\":30}]}",
                "{\"kind\":\"drug\",\"mode\":\"edit\",\"policyId\":\"DrugPolicy_1\",\"drugs\":[{\"forJoy\":true}]}",
                "{\"kind\":\"medical\",\"mode\":\"edit\"}",
                "{\"kind\":\"medical\",\"mode\":\"edit\",\"medical\":{\"colonist\":\"Plenty\"}}",
                "{\"kind\":\"medical\",\"mode\":\"create\",\"medical\":{\"colonist\":\"Best\"}}",
                "{\"kind\":\"apparel\",\"mode\":\"edit\",\"policyId\":\"ApparelPolicy_1\",\"medical\":{\"colonist\":\"Best\"}}"
            })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.PolicyService", "SetPolicy", Request("/v1/policies", "PUT", body), Route()));
            }
        });
        Test("surgery reads in Observe and changes in Administration, and each mode needs its own fields", () =>
        {
            object read = Tool("list_surgeries"), change = Tool("set_surgery");
            Check(Field<string>(read, "Group") == "observe" && Field<string>(read, "Method") == "GET" && Field<string>(read, "PathTemplate") == "/v1/pawns/{pawnId}/surgeries", "list_surgeries reads a pawn's operations in Observe");
            Check(Field<string>(change, "Group") == "administration" && Field<string>(change, "Method") == "POST" && Field<string>(change, "PathTemplate") == "/v1/pawns/{pawnId}/surgeries", "set_surgery posts to the same path in Administration");
            Check(new[] { "mode", "recipeDefName", "partIndex", "xenogermId", "billId", "position", "confirm", "requestId", "expectedLoadId" }.All(Field<string[]>(change, "BodyKeys").Contains), "every surgery field is sent in the body");
            foreach (string body in new[]
            {
                "{}",
                "{\"mode\":\"operate\"}",
                "{\"mode\":\"add\"}",
                "{\"mode\":\"add\",\"recipeDefName\":\"Anesthetize\",\"billId\":\"Bill_1\"}",
                "{\"mode\":\"remove\"}",
                "{\"mode\":\"remove\",\"billId\":\"Bill_1\",\"recipeDefName\":\"Anesthetize\"}",
                "{\"mode\":\"remove\",\"billId\":\"Bill_1\",\"xenogermId\":\"Xenogerm1\"}",
                "{\"mode\":\"move\",\"billId\":\"Bill_1\"}",
                "{\"mode\":\"move\",\"billId\":\"Bill_1\",\"position\":-1}",
                "{\"mode\":\"suspend\",\"billId\":\"Bill_1\",\"position\":2}"
            })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.SurgeryService", "SetSurgery", Request("/v1/pawns/Human1/surgeries", "POST", body), Route("pawnId", "Human1")));
            }
            ExpectBridgeError(409, () => Invoke("RiMCP.Read.SurgeryReadService", "ListSurgeries", Request("/v1/pawns/Human1/surgeries"), Route("pawnId", "Human1")));
        });
        Test("trading reads in Observe and trades in Decisions, and a malformed trade is refused before anything runs", () =>
        {
            object read = Tool("get_trade"), trade = Tool("trade");
            Check(Field<string>(read, "Group") == "observe" && Field<string>(read, "Method") == "GET" && Field<string>(read, "PathTemplate") == "/v1/trade", "get_trade reads /v1/trade in Observe");
            Check(new[] { "traderId", "negotiatorId", "side" }.All(Field<string[]>(read, "QueryKeys").Contains), "get_trade sends its choices in the query");
            Check(Field<string>(trade, "Group") == "decisions" && Field<string>(trade, "Method") == "POST" && Field<string>(trade, "PathTemplate") == "/v1/trade", "trade posts /v1/trade in Decisions");
            Check(new[] { "traderId", "negotiatorId", "items", "preview", "acceptTraderShortFunds", "requestId", "expectedLoadId" }.All(Field<string[]>(trade, "BodyKeys").Contains), "every trade field is sent in the body");
            string[] required = (string[])Field<Dictionary<string, object>>(trade, "InputSchema")["required"];
            Check(required.OrderBy(name => name, StringComparer.Ordinal).SequenceEqual(new[] { "items", "traderId" }), "a trade needs the trader and the items");
            foreach (string body in new[]
            {
                "{\"items\":[{\"id\":\"Silver1\",\"count\":1}]}",
                "{\"traderId\":\"Pawn1\"}",
                "{\"traderId\":\"Pawn1\",\"items\":[]}",
                "{\"traderId\":\"Pawn1\",\"items\":[{\"id\":\"Steel1\",\"count\":0}]}",
                "{\"traderId\":\"Pawn1\",\"items\":[{\"count\":5}]}",
                "{\"traderId\":\"Pawn1\",\"items\":[{\"id\":\"Steel1\",\"count\":5},{\"id\":\"Steel1\",\"count\":-2}]}"
            })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.TradeService", "Trade", Request("/v1/trade", "POST", body), Route()));
            }
            ExpectBridgeError(409, () => Invoke("RiMCP.Read.TradeReadService", "GetTrade", Request("/v1/trade"), Route()));
            Func<string[], string[], string> summary = (bought, sold) => (string)Invoke("RiMCP.Command.TradeService", "Summary", bought.ToList(), sold.ToList());
            Check(summary(new[] { "steel x10" }, new[] { "wood x50", "corn x20" }) == "bought steel x10; sold wood x50, corn x20", "the log says what was bought and sold");
            Check(summary(new string[0], new string[0]) == null, "an empty deal says nothing");
        });
        Test("install_building sits with place_blueprint, and refuses bad input before anything runs", () =>
        {
            object spec = Tool("install_building");
            Check(Field<string>(spec, "Group") == Field<string>(Tool("place_blueprint"), "Group"), "install_building must be in place_blueprint's access group");
            Check(Field<string>(spec, "PathTemplate") == "/v1/install" && Field<string>(spec, "Method") == "POST", "install_building posts to /v1/install");
            string[] required = (string[])Field<Dictionary<string, object>>(spec, "InputSchema")["required"];
            Check(required.OrderBy(name => name, StringComparer.Ordinal).SequenceEqual(new[] { "thingId", "x", "z" }), "install_building needs the thing and the cell: " + string.Join(", ", required));
            Check(new[] { "mapId", "thingId", "x", "z", "rotation", "requestId", "expectedLoadId" }.All(Field<string[]>(spec, "BodyKeys").Contains), "every field must be sent in the body");
            foreach (string body in new[] { "{\"x\":1,\"z\":1}", "{\"thingId\":\"FueledStove1\",\"x\":1}", "{\"thingId\":\"FueledStove1\",\"x\":1,\"z\":1,\"rotation\":\"up\"}" })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.InstallCommandService", "InstallBuilding", Request("/v1/install", "POST", body), Route()));
            }
            Func<bool, bool, bool, string> cannot = (minifiable, ofPlayer, always) => (string)Invoke("RiMCP.Command.InstallCommandService", "CannotReinstall", minifiable, ofPlayer, always);
            Check(cannot(true, true, false) == null, "the colony's minifiable building can be reinstalled");
            Check((cannot(false, true, false) ?? "").Contains("minifiable"), "a building that cannot be uninstalled cannot move");
            Check(cannot(true, false, false) != null && cannot(true, false, true) == null, "another faction's building moves only when always uninstallable, as the button shows");
        });
        Test("set_area offers the roof and snow areas, and roof areas refuse unexplored cells", () =>
        {
            string described = Field<string>(Tool("set_area"), "Description");
            Check(new[] { "Build roof", "No roof", "Snow clear" }.All(described.Contains), "set_area must say it paints the roof and snow areas: " + described);
            Check((string)Invoke("RiMCP.Command.ZoneCommandService", "GameAreaRefusal", true, false) == "The cell is unexplored.", "a fogged cell is refused as unexplored");
            Check(Invoke("RiMCP.Command.ZoneCommandService", "GameAreaRefusal", false, false) == null, "an explored cell without mountain roof is painted");
        });
        Test("drop_gear sits with order_pawn, takes the gear's id, and refuses bad input before anything runs", () =>
        {
            object spec = Tool("drop_gear");
            Check(Field<string>(spec, "Group") == Field<string>(Tool("order_pawn"), "Group"), "drop_gear must be in order_pawn's access group");
            Check(Field<string>(spec, "PathTemplate") == "/v1/pawns/{pawnId}/drop" && Field<string>(spec, "Method") == "POST", "drop_gear posts to the pawn's drop route");
            string[] required = (string[])Field<Dictionary<string, object>>(spec, "InputSchema")["required"];
            Check(required.OrderBy(name => name, StringComparer.Ordinal).SequenceEqual(new[] { "pawnId", "thingId" }), "drop_gear needs the pawn and the item: " + string.Join(", ", required));
            Check(new[] { "mapId", "thingId", "count", "requestId", "expectedLoadId" }.All(Field<string[]>(spec, "BodyKeys").Contains), "the item, count, retry id and load guard must be sent in the body");
            Check(new[] { "thingId", "count", "requestId" }.All(ToolProperties(spec).ContainsKey), "the schema offers thingId, count and requestId");
            foreach (string body in new[] { "{}", "{\"thingId\":\"  \"}", "{\"thingId\":\"Gun_Revolver1\",\"count\":0}", "{\"thingId\":\"Gun_Revolver1\",\"requestId\":\"\"}" })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.DropGearCommandService", "DropGear", Request("/v1/pawns/Human1/drop", "POST", body), Route("pawnId", "Human1")));
            }
        });
        Test("drop_gear refuses what the Gear tab will not drop, with the reason", CheckGearDropRefusals);
        Test("placement rotations parse by name, placements take floors and areas, and blockers keep kind first and drop empty fields", () =>
        {
            Type placement = mod.GetType("RiMCP.Command.BuildPlacement", true);
            MethodInfo parse = placement.GetMethod("ParseRotation", Static);
            Check((Rot4?)parse.Invoke(null, new object[] { " East " }) == Rot4.East, "rotation names are trimmed and case-insensitive");
            Check(parse.Invoke(null, new object[] { "up" }) == null, "an unknown rotation must not parse");
            Check((string)placement.GetMethod("RotationName", Static).Invoke(null, new object[] { Rot4.West }) == "west", "rotations are named as the tools take them");
            Check(placement.GetField("Def").FieldType == typeof(BuildableDef) && placement.GetMethod("FloorLaid") != null, "placements take floors as well as buildings");
            var placementItem = (Dictionary<string, object>)((Dictionary<string, object>)ToolProperties(Tool("place_blueprint"))["placements"])["items"];
            var placementFields = (Dictionary<string, object>)placementItem["properties"];
            Check(placementFields.ContainsKey("width") && placementFields.ContainsKey("height"), "place_blueprint paints an area with width and height");

            Type dto = mod.GetType("RiMCP.Read.Dto", true);
            MethodInfo field = dto.GetMethod("Field", Static);
            Array fields = Array.CreateInstance(field.ReturnType, 2);
            fields.SetValue(field.Invoke(null, new object[] { "defName", "Steel" }), 0);
            fields.SetValue(field.Invoke(null, new object[] { "forbidden", null }), 1);
            var blocker = (Dictionary<string, object>)mod.GetType("RiMCP.Read.Blockers", true).GetMethod("Of", Static).Invoke(null, new object[] { "missingMaterial", "Needs steel.", fields });
            Check(blocker.Keys.SequenceEqual(new[] { "kind", "defName", "message" }), "blocker fields: " + string.Join(", ", blocker.Keys));
        });
        Test("food trends need six hours of samples and use the last three days", CheckFoodTrend);
        Test("bill states follow ShouldDoNow without changing the bill", CheckBillStates);
        Test("storage edits keep special filters and report any change to the accepted items", CheckStorageEdits);
        Test("storage entries change a special filter only when named, and say which still refuse what they allow", CheckSpecialFilterEntries);
        Test("a single-kind ingredient needs one kind with enough, and a mixed one adds kinds up", CheckIngredientKinds);
        Test("advance reports the most severe stop when several happen in one frame", () =>
        {
            // The game pauses itself for threat letters, and the target can be reached in the same frame.
            object game = new object();
            object run = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast, null, new[] { Colonist("A") }, new object[0]), null);
            Step(run, Observation(game, 300, TimeSpeed.Paused, "Raider", new[] { Colonist("A", downed: true) }, new[] { Letter(7, "Raid", true) }));
            Check(Field<string>(run, "Status") == "stopped" && Field<string>(Field<object>(run, "StoppedBy"), "Kind") == "downed", "the downed colonist must be reported as the cause");
            Check(Events(run).SequenceEqual(new[] { "downed", "hostiles", "threatLetter" }), "every change must be recorded in severity order: " + string.Join(", ", Events(run)));
        });
        Test("bill repeatCount appears in summary and full detail", CheckBillRepeatCount);
        Test("bill settings reject values the bill dialog cannot produce", CheckBillSettingsValidation);
        Test("pawn work reads leave uninitialized work settings untouched", () =>
        {
            // Visitors and raiders have a tracker without priorities. Reading priorities
            // from it logs an error and initializes it, mutating the save.
            var pawn = new Pawn();
            pawn.workSettings = new Pawn_WorkSettings(pawn);
            Check(Invoke("RiMCP.Read.PawnReadService", "SerializePawnWork", pawn) == null, "get_pawn must omit work for pawns that never work");
            Check(Invoke("RiMCP.Read.WorkReadService", "Row", pawn) == null, "list_work must omit work for pawns that never work");
            Check(!pawn.workSettings.EverWork, "reads must not initialize work settings");
        });
        Test("permanent game conditions report no duration", () =>
        {
            // GameCondition.Duration and TicksLeft log an error for permanent conditions.
            var condition = new GameCondition { def = new GameConditionDef { defName = "RegressionPermanent", label = "regression permanent" }, Permanent = true };
            var row = (Dictionary<string, object>)Invoke("RiMCP.Read.EnvironmentReadService", "SerializeGameCondition", condition, "world");
            Check((bool)row["permanent"] && (string)row["scope"] == "world", "permanent world condition must be labelled");
            Check(!row.ContainsKey("durationTicks") && !row.ContainsKey("ticksLeft"), "permanent conditions have no duration");
        });
        Test("medical care parsing accepts enum names only", () =>
        {
            MethodInfo parse = mod.GetType("RiMCP.Command.PawnAssignmentCommandService", true).GetMethod("ParseEnum", Static).MakeGenericMethod(typeof(MedicalCareCategory));
            Func<string, object> call = value => parse.Invoke(null, new object[] { value, "care", "Medical care" });
            Check((MedicalCareCategory)call("best") == MedicalCareCategory.Best, "names must parse case-insensitively");
            // Enum.TryParse would turn these into other, valid categories.
            foreach (string value in new[] { "3", "NoMeds,HerbalOrWorse" })
                ExpectCommandError(400, () => call(value));
        });
        Test("colony research still reports real finished and progress values", () =>
        {
            // Bypass the Game constructor, which boots native engine systems;
            // use the real manager and its actual progress dictionary.
            Game game = (Game)FormatterServices.GetUninitializedObject(typeof(Game));
            game.researchManager = new ResearchManager();
            var progress = (Dictionary<ResearchProjectDef, float>)typeof(ResearchManager)
                .GetField("progress", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(game.researchManager);
            progress[alpha] = 40f;
            Current.Game = game;
            try
            {
                var row = (Dictionary<string, object>)Invoke("RiMCP.Read.ResearchReadService", "SerializeProject", alpha, Detail("Summary"));
                Check((float)row["progress"] == 40f && !(bool)row["finished"], "partial progress must remain available");
                progress[alpha] = 100f;
                row = (Dictionary<string, object>)Invoke("RiMCP.Read.ResearchReadService", "SerializeProject", alpha, Detail("Full"));
                Check((float)row["progress"] == 100f && (bool)row["finished"], "completed research must remain finished");
            }
            finally { Current.Game = null; }
        });
    }

    private static void CheckBillRepeatCount()
    {
        BillRepeatModeDefOf.RepeatCount = new BillRepeatModeDef { defName = "RepeatCount" };
        var bill = new Bill_Production
        {
            recipe = new RecipeDef { defName = "RegressionRecipe", label = "Regression recipe" },
            repeatMode = BillRepeatModeDefOf.RepeatCount,
            repeatCount = 7,
            targetCount = 99
        };
        Type recordType = mod.GetType("RiMCP.Read.ProductionReadService+BillRecord", true);
        object record = Activator.CreateInstance(recordType, new object[] { null, null, bill });
        foreach (string detail in new[] { "Summary", "Full" })
        {
            var row = (Dictionary<string, object>)Invoke("RiMCP.Read.ProductionReadService", "SerializeBill", record, Detail(detail), null);
            Check(row.ContainsKey("repeatCount") && (int)row["repeatCount"] == 7, "repeatCount missing/incorrect in " + detail);
            Check((int)row["targetCount"] == 99, "repeatCount must not replace targetCount in " + detail);
        }
    }

    private static void CheckBillSettingsValidation()
    {
        const string service = "RiMCP.Command.ProductionCommandService";
        Type bodyType = mod.GetType(service + "+BillSettingsBody", true);
        var bill = new Bill_Production
        {
            recipe = new RecipeDef { defName = "RegressionSettingsRecipe", label = "Regression settings recipe" },
            targetCount = 10,
            unpauseWhenYouHave = 5
        };
        Func<string, object, object> resolve = (property, value) =>
        {
            object body = Activator.CreateInstance(bodyType, true);
            bodyType.GetProperty(property).SetValue(body, value);
            return Invoke(service, "ResolveBillSettings", bill, body, null);
        };

        // NaN passes a plain range check and makes WorkGiver_DoBill find no ingredients.
        foreach (float radius in new[] { float.NaN, float.PositiveInfinity, 0f, 2.5f, 1000f })
            ExpectCommandError(400, () => resolve("IngredientSearchRadius", (float?)radius));
        object unlimited = resolve("IngredientSearchRadius", (float?)150f);
        Check((float)unlimited.GetType().GetField("IngredientSearchRadius").GetValue(unlimited) == Bill.MaxIngredientSearchRadius, "a radius of 100 or more must be stored as unlimited");

        resolve("UnpauseWhenYouHave", (int?)0);
        ExpectCommandError(400, () => resolve("UnpauseWhenYouHave", (int?)10));

        // Like Dialog_BillConfig, changing the target moves the unpause threshold with it.
        Invoke(service, "ApplyBillSettings", bill, resolve("TargetCount", (int?)20));
        Check(bill.targetCount == 20 && bill.unpauseWhenYouHave == 15, "raising the target must keep the unpause gap");
        Invoke(service, "ApplyBillSettings", bill, resolve("TargetCount", (int?)3));
        Check(bill.targetCount == 3 && bill.unpauseWhenYouHave == 0, "lowering the target must keep unpause below it");
    }

    private static void CheckFoodTrend()
    {
        Type sampleType = mod.GetType("RiMCP.Read.FoodSample", true);
        Func<int, float, float, object> sample = (tick, meals, raw) =>
        {
            object made = Activator.CreateInstance(sampleType, true);
            sampleType.GetField("Tick").SetValue(made, tick);
            sampleType.GetField("Meals").SetValue(made, meals);
            sampleType.GetField("Raw").SetValue(made, raw);
            return made;
        };
        MethodInfo trend = mod.GetType("RiMCP.Read.FoodHistory", true).GetMethods(Static).Single(method => method.Name == "Trend" && method.GetParameters()[0].ParameterType != typeof(Map));
        Func<object[], object, Dictionary<string, object>> run = (history, now) =>
        {
            IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(sampleType));
            foreach (object item in history) list.Add(item);
            return (Dictionary<string, object>)trend.Invoke(null, new[] { list, now });
        };
        int hour = GenDate.TicksPerHour, day = GenDate.TicksPerDay;

        Check(run(new[] { sample(0, 10, 10) }, sample(5 * hour, 9, 10)) == null, "five hours of history is too little for a trend");
        // Samples older than three days are ignored: the trend runs from day 1 to day 4.
        var lastThreeDays = run(new[] { sample(0, 100, 100), sample(day, 30, 60), sample(2 * day, 25, 50) }, sample(4 * day, 15, 30));
        Check(Convert.ToInt32(lastThreeDays["overHours"]) == 72, "the trend must start at the oldest sample within three days");
        Check(Convert.ToDouble(lastThreeDays["mealsPerDay"]) == -5.0 && Convert.ToDouble(lastThreeDays["rawPerDay"]) == -10.0 && Convert.ToDouble(lastThreeDays["totalPerDay"]) == -15.0,
            "per-day change: meals " + lastThreeDays["mealsPerDay"] + ", raw " + lastThreeDays["rawPerDay"]);
    }

    private static void CheckBillStates()
    {
        FieldInfo[] modes = { typeof(BillRepeatModeDefOf).GetField("Forever"), typeof(BillRepeatModeDefOf).GetField("RepeatCount"), typeof(BillRepeatModeDefOf).GetField("TargetCount") };
        object[] saved = modes.Select(mode => mode.GetValue(null)).ToArray();
        try
        {
            foreach (FieldInfo mode in modes) mode.SetValue(null, FormatterServices.GetUninitializedObject(typeof(BillRepeatModeDef)));
            MethodInfo stateOf = mod.GetType("RiMCP.Read.BillStatus", true).GetMethod("StateOf", Static);
            Func<Bill_Production, string> state = bill =>
            {
                object[] args = { bill, null };
                return (string)stateOf.Invoke(null, args);
            };
            Bill_Production production = (Bill_Production)FormatterServices.GetUninitializedObject(typeof(Bill_Production));
            production.repeatMode = BillRepeatModeDefOf.RepeatCount;
            production.repeatCount = 2;
            Check(state(production) == "active", "a bill with repeats left is active");
            production.repeatCount = 0;
            Check(state(production) == "done", "a bill with no repeats left is done, not blocked");
            production.repeatMode = BillRepeatModeDefOf.Forever;
            production.suspended = true;
            Check(state(production) == "suspended", "suspension comes first");
            production.suspended = false;
            Check(state(production) == "active" && !production.paused, "a forever bill is active, and reading it changes nothing");
        }
        finally
        {
            for (int i = 0; i < modes.Length; i++) modes[i].SetValue(null, saved[i]);
        }
    }

    private static void CheckStorageEdits()
    {
        SpecialThingFilterDef rotten = (SpecialThingFilterDef)FormatterServices.GetUninitializedObject(typeof(SpecialThingFilterDef));
        rotten.defName = "RegressionAllowRotten";
        rotten.configurable = true;
        DefDatabase<SpecialThingFilterDef>.Add(rotten);
        ThingDef steel = PlainDef("RegressionSteel"), wood = PlainDef("RegressionWood");
        ThingFilter filter = new ThingFilter();
        filter.SetAllow(steel, true);
        filter.SetAllow(rotten, false);
        MethodInfo change = mod.GetType("RiMCP.Command.ZoneCommandService", true).GetMethod("ChangeItemsOnly", Static);
        Func<Action<ThingFilter>, bool> edit = action => (bool)change.Invoke(null, new object[] { filter, action });

        Check(edit(f => f.SetDisallowAll()) && !filter.Allows(steel), "disallowing everything changes the accepted items");
        Check(!filter.Allows(rotten), "the player's special filter must survive disallowAll, which the game's setter resets");
        Check(!edit(f => f.SetDisallowAll()), "nothing changed must report nothing changed");
        filter.SetAllow(steel, true);
        Check(edit(f => { f.SetAllow(steel, false); f.SetAllow(wood, true); }), "a different set of items with the same count is a change");
        Check(!filter.Allows(rotten), "special filters stay as they were after any edit");
    }

    private static void CheckSpecialFilterEntries()
    {
        ThingCategoryDef weapons = Category("RegressionEntryWeapons");
        DefDatabase<ThingCategoryDef>.Add(weapons);
        ThingDef knife = PlainDef("RegressionEntryKnife");
        knife.thingCategories = new List<ThingCategoryDef> { weapons };
        weapons.childThingDefs.Add(knife);
        DefDatabase<ThingDef>.Add(knife);
        Func<string, bool, SpecialThingFilterDef> special = (name, configurable) =>
        {
            SpecialThingFilterDef def = (SpecialThingFilterDef)FormatterServices.GetUninitializedObject(typeof(SpecialThingFilterDef));
            def.defName = name;
            def.parentCategory = weapons;
            def.configurable = configurable;
            def.workerClass = typeof(RegressionMatchAll);
            DefDatabase<SpecialThingFilterDef>.Add(def);
            return def;
        };
        SpecialThingFilterDef smeltable = special("RegressionEntrySmeltable", true);
        SpecialThingFilterDef biocoded = special("RegressionEntryBiocoded", true);
        SpecialThingFilterDef fixedByGame = special("RegressionEntryGameOnly", false);
        // The player unticked the category, which also turned its special filters off; the
        // building refuses biocoded weapons whatever its settings.
        ThingFilter filter = new ThingFilter();
        filter.SetAllow(smeltable, false);
        filter.SetAllow(biocoded, false);
        ThingFilter limit = new ThingFilter();
        limit.SetAllow(knife, true);
        limit.SetAllow(biocoded, false);

        MethodInfo apply = mod.GetType("RiMCP.Command.ZoneCommandService", true).GetMethod("ApplyEntry", Static);
        List<object> entries = new List<object>();
        Func<string, bool, Dictionary<string, object>> entry = (name, allow) =>
        {
            apply.Invoke(null, new object[] { filter, limit, name, allow, entries });
            return (Dictionary<string, object>)entries.Last();
        };
        Func<Dictionary<string, object>, string, string> names = (dto, key) => dto.ContainsKey(key) ? string.Join(",", (string[])dto[key]) : "";

        Dictionary<string, object> knifeEntry = entry("RegressionEntryKnife", true);
        Check((string)knifeEntry["outcome"] == "applied" && filter.Allows(knife), "allowing a thing applies");
        Check(!filter.Allows(smeltable) && names(knifeEntry, "specialFiltersOff") == "RegressionEntrySmeltable"
            && names(knifeEntry, "fixedSpecialFiltersOff") == "RegressionEntryBiocoded",
            "special filters stay off, and the entry says which still refuse it: those it can allow by name, and the building's");
        Dictionary<string, object> smeltableEntry = entry("RegressionEntrySmeltable", true);
        Check((string)smeltableEntry["kind"] == "specialFilter" && (string)smeltableEntry["outcome"] == "applied" && filter.Allows(smeltable), "a named special filter changes");
        Check((string)entry("RegressionEntryBiocoded", true)["outcome"] == "rejected" && !filter.Allows(biocoded), "a special filter the building refuses cannot be allowed");
        Check((string)entry("RegressionEntryGameOnly", false)["outcome"] == "rejected" && filter.Allows(fixedByGame), "a special filter the game sets cannot be changed");
        Dictionary<string, object> again = entry("RegressionEntryKnife", true);
        Check((string)again["outcome"] == "alreadySatisfied" && names(again, "specialFiltersOff") == "" && names(again, "fixedSpecialFiltersOff") == "RegressionEntryBiocoded",
            "only what still refuses it is listed");
        Check((string)entry("RegressionEntrySmeltable", true)["outcome"] == "alreadySatisfied", "an allowed special filter is already satisfied");
    }

    private static void CheckIngredientKinds()
    {
        ThingDef steel = PlainDef("RegressionKindSteel"), wood = PlainDef("RegressionKindWood");
        ThingFilter either = new ThingFilter();
        either.SetAllow(steel, true);
        either.SetAllow(wood, true);
        typeof(ThingFilter).GetField("customSummary", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(either, "steel or wood");
        IngredientCount ten = new IngredientCount { filter = either };
        ten.SetBaseCount(10);
        RecipeDef recipe = new RecipeDef { defName = "RegressionKinds", ingredients = new List<IngredientCount> { ten } };
        ThingFilter allowed = new ThingFilter();
        allowed.SetAllow(steel, true);
        allowed.SetAllow(wood, true);
        Bill_Production bill = (Bill_Production)FormatterServices.GetUninitializedObject(typeof(Bill_Production));
        bill.recipe = recipe;
        bill.ingredientFilter = allowed;
        Func<ThingDef, int, Thing> stack = (def, count) =>
        {
            Thing thing = (Thing)FormatterServices.GetUninitializedObject(typeof(Thing));
            thing.def = def;
            thing.stackCount = count;
            return thing;
        };
        List<Thing> usable = new List<Thing> { stack(steel, 6), stack(wood, 6) };
        Type status = mod.GetType("RiMCP.Read.BillStatus", true);
        Func<string, object[], object> need = (method, args) => ((IList)status.GetMethod(method, Static).Invoke(null, args))[0];

        object single = need("SingleKind", new object[] { bill, usable });
        Check(!Field<bool>(single, "Enough") && Field<float>(single, "Available") == 12f && Field<float>(single, "MostOfOneKind") == 6f, "six of each kind is not ten of one kind: twelve usable, six of one kind at most");
        object mixed = need("Mixed", new object[] { bill, usable, true });
        Check(Field<bool>(mixed, "Enough") && Field<float>(mixed, "Available") == 12f, "mixing kinds adds them up");
        usable.Add(stack(steel, 5));
        Check(Field<bool>(need("SingleKind", new object[] { bill, usable }), "Enough"), "two stacks of one kind together are enough");
    }
}
