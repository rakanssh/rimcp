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

// The branch's game features: drugs, prisoners, gravships, turrets, animals, surgery, naming, rituals and more.
internal static partial class Program
{
    private static void FeaturesTests()
    {
        Test("a drug preview applies to drugs and ingestibles that give hediffs, and downing uses the game's thresholds", () =>
        {
            Type preview = mod.GetType("RiMCP.Read.DrugPreview", true);
            MethodInfo applies = preview.GetMethod("Applies", Static);
            ThingDef plain = new ThingDef { defName = "Rock" };
            ThingDef food = new ThingDef { defName = "Meal", ingestible = new IngestibleProperties() };
            ThingDef giver = new ThingDef { defName = "Tonic", ingestible = new IngestibleProperties { outcomeDoers = new List<IngestionOutcomeDoer> { new IngestionOutcomeDoer_GiveHediff() } } };
            Check(!(bool)applies.Invoke(null, new object[] { plain }) && !(bool)applies.Invoke(null, new object[] { food }), "a rock or a plain meal is not previewed");
            Check((bool)applies.Invoke(null, new object[] { giver }), "an ingestible that gives a hediff is");
            Check(preview.GetField("DivideByBodySize", Static).GetValue(null) != null, "the game's private divideByBodySize is found, so doses scale by body size as the game does");
            Check(Math.Abs((float)mod.GetType("RiMCP.Read.PawnCapacities", true).GetField("AwakeConsciousness", Static).GetValue(null) - 0.3f) < 0.0001f, "a pawn under 30% consciousness cannot be awake, as PawnCapacitiesHandler.CanBeAwake has it");
            Check(Tool("get_def") != null && Field<string[]>(Tool("get_def"), "QueryKeys").Contains("pawnId"), "get_def takes pawnId");
        });
        Test("why a better medicine is not brought counts only what the player can see", () =>
        {
            Func<int, int, int, int, bool, bool, string> why = (stacks, count, allowed, held, billAllows, reachable) =>
                (string)Invoke("RiMCP.Read.SurgeryStatus", "MedicineWhy", stacks, count, allowed, held, billAllows, reachable, "Jet");
            // No visible stack is "none on the map", never a vacuous "all of it is forbidden".
            Check(why(0, 0, 0, 0, true, true) == "none on the map", "no visible stack is none on the map: " + why(0, 0, 0, 0, true, true));
            Check(why(0, 0, 0, 3, true, true).StartsWith("only in pawns' inventories (3)"), "carried medicine is named with its count");
            Check(why(2, 7, 0, 0, true, true) == "all of it is forbidden (7 in 2 stacks)", "all forbidden needs a visible stack and gives the count: " + why(2, 7, 0, 0, true, true));
            Check(why(1, 1, 0, 0, true, true) == "all of it is forbidden (1 in 1 stack)", "one stack reads singular");
            Check(why(2, 7, 1, 0, false, true) == "the bill's ingredient filter does not allow it", "the bill's filter comes before forbidding");
            Check(why(2, 7, 1, 0, true, false) == "Jet cannot reach any", "unreachable names the doctor");
            Check(why(2, 7, 1, 0, true, true) == null, "nothing stops a reachable allowed stack");
        });
        Test("a building that is off says why in the game's terms: broken down before switched off before unconnected", () =>
        {
            BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            Func<ThingComp[], string> cause = comps =>
            {
                Building building = (Building)FormatterServices.GetUninitializedObject(typeof(Building));
                typeof(ThingWithComps).GetField("comps", instance).SetValue(building, comps.ToList());
                return (string)Invoke("RiMCP.Read.PowerCause", "OffCause", building);
            };
            Func<bool, ThingComp> power = on =>
            {
                CompPowerTrader trader = (CompPowerTrader)FormatterServices.GetUninitializedObject(typeof(CompPowerTrader));
                typeof(CompPowerTrader).GetField("powerOnInt", instance).SetValue(trader, on);
                return trader;
            };
            CompBreakdownable breakdown = (CompBreakdownable)FormatterServices.GetUninitializedObject(typeof(CompBreakdownable));
            typeof(CompBreakdownable).GetField("brokenDownInt", instance).SetValue(breakdown, true);
            Func<bool, ThingComp> flick = on =>
            {
                CompFlickable switchComp = (CompFlickable)FormatterServices.GetUninitializedObject(typeof(CompFlickable));
                typeof(CompFlickable).GetField("switchOnInt", instance).SetValue(switchComp, on);
                return switchComp;
            };
            string broken = cause(new[] { (ThingComp)breakdown, power(false) });
            Check(broken != null && broken.StartsWith("broken down") && broken.Contains("component"), "a breakdown is named as one, not as no power: " + broken);
            Check(cause(new[] { flick(false), power(false) }) == "switched off", "a flicked-off building is switched off");
            Check(cause(new[] { flick(true), power(false) }) == "not connected to a power grid", "no net is not connected");
            Check(cause(new[] { flick(true), power(true) }) == null, "a powered building has no cause");
        });
        Test("a ritual says what can host it and its placement rules before any spot exists", () =>
        {
            // The sky lantern festival's filter (Ritual_Targets.xml CampfireSkylanterns) sets the
            // unroofed cells the worker checks, and the wood each participant takes.
            RitualObligationTargetFilterDef lanterns = new RitualObligationTargetFilterDef { defName = "CampfireSkylanterns", minUnroofedCells = 25, unroofedCellSearchRadius = 12, woodPerParticipant = 4 };
            string[] rules = (string[])Invoke("RiMCP.Command.RitualService", "TargetRequirements", lanterns);
            Check(rules != null && rules.Length == 2 && rules[0].StartsWith("at least 25 unroofed cells within 12 cells") && rules[1].Contains("4 wood"), "unroofed cells and wood are stated: " + (rules == null ? "none" : string.Join(" | ", rules)));
            Check(Invoke("RiMCP.Command.RitualService", "TargetRequirements", new RitualObligationTargetFilterDef { defName = "Plain" }) == null, "a filter with no rules states none");
            // The game's target text ("a lit campfire", "ritual spot") names the buildings by label.
            ThingDef[] candidates =
            {
                new ThingDef { defName = "Campfire", label = "campfire" },
                new ThingDef { defName = "RitualSpot", label = "ritual spot" },
                new ThingDef { defName = "Fire", label = "fire" },
                new ThingDef { defName = "Spot", label = "spot light" }
            };
            string[] named = ((IEnumerable<string>)Invoke("RiMCP.Command.RitualService", "NamedBuildings", new[] { "a lit campfire", "ritual spot" }, candidates)).ToArray();
            Check(named.SequenceEqual(new[] { "Campfire", "RitualSpot" }), "whole-word labels only: " + string.Join(", ", named));
        });
        Test("a prisoner's recruitment uses the game's resistance curves", () =>
        {
            Type status = mod.GetType("RiMCP.Read.PrisonerStatus", true);
            SimpleCurve mood = (SimpleCurve)status.GetField("MoodFactor", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            SimpleCurve opinion = (SimpleCurve)status.GetField("OpinionFactor", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Check(Math.Abs(mood.Evaluate(0f) - 0.2f) < 0.001f && Math.Abs(mood.Evaluate(0.5f) - 1f) < 0.001f && Math.Abs(mood.Evaluate(1f) - 1.5f) < 0.001f, "mood factor 0.2 at 0, 1 at half, 1.5 at full");
            Check(Math.Abs(opinion.Evaluate(-100f) - 0.5f) < 0.001f && Math.Abs(opinion.Evaluate(100f) - 1.5f) < 0.001f, "opinion factor 0.5 at -100, 1.5 at 100");
        });
        Test("gravship travel reads in Observe, launches and lands in Orders, and the game's own questions go to answer_dialog", () =>
        {
            Check(Field<string>(Tool("get_gravship"), "Group") == "observe" && Field<string>(Tool("launch_gravship"), "Group") == "orders" && Field<string>(Tool("land_gravship"), "Group") == "orders", "get_gravship observes; launch_gravship and land_gravship are orders");
            Check(RiMCP_Json(Field<object>(Tool("launch_gravship"), "InputSchema")).Contains("\"required\":[\"tile\",\"pilotId\"]"), "launch_gravship needs a tile and a pilot");
            string[] raised = (string[])mod.GetType("RiMCP.Command.Interactions", true).GetField("RaisedTexts", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Check(raised.Contains("ConfirmGravEngineLaunch") && raised.Contains("ConfirmLand"), "the launch and landing-site confirmations the game raises go to answer_dialog");
            Type flight = mod.GetType("RiMCP.Command.GravshipFlight", true);
            Check(!(bool)flight.GetProperty("Pending", Static).GetValue(null), "no launch is pending in a fresh process");
        });
        Test("a turret's shot is judged on get_building, and use_gizmo takes a second target for the rocketswarm launcher", () =>
        {
            Check(new[] { "aimId", "aimX", "aimZ" }.All(Field<string[]>(Tool("get_building"), "QueryKeys").Contains), "get_building takes aimId, aimX and aimZ");
            Check(RiMCP_Json(Field<object>(Tool("use_gizmo"), "InputSchema")).Contains("destinationId"), "use_gizmo takes destinationId");
            Type actions = mod.GetType("RiMCP.Command.GameActions", true);
            IDictionary origins = (IDictionary)actions.GetField("Origins", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
            Check(!origins.Contains("CompInteractableRocketswarmLauncher"), "the rocketswarm launcher's float menu option is no longer marked unsupported");
            Check(((HashSet<string>)actions.GetField("TargetingOrigins", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null)).Contains("CompInteractable"), "its option counts as one that targets, through CompInteractable");
        });
        Test("wild animals sum up by species in list_pawns, and designate_animals marks them by species in Orders", () =>
        {
            object mark = Tool("designate_animals");
            Check(Field<string>(mark, "Group") == "orders" && Field<string>(mark, "Method") == "POST" && Field<string>(mark, "PathTemplate") == "/v1/animals/designations", "designate_animals is an Orders POST");
            Check(Field<string[]>(Tool("list_pawns"), "QueryKeys").Contains("groupBy"), "list_pawns takes groupBy");
        });
        Test("an operation nobody may do says so per surgeon, and an Administer recipe is checked against the doer's ideoligion", () =>
        {
            Type status = mod.GetType("RiMCP.Read.SurgeryStatus", true);
            Func<string, bool, string[], Dictionary<string, object>> row = (name, may, why) =>
            {
                var r = new Dictionary<string, object> { { "surgeon", new Dictionary<string, object> { { "name", name } } }, { "mayDo", may } };
                if (why != null) r["whyNot"] = why;
                if (may) r["successChance"] = 0.5f;
                return r;
            };
            RecipeDef surgery = new RecipeDef { defName = "TestSurgery", surgerySuccessChanceFactor = 1f, workerClass = typeof(Recipe_Surgery) };
            object none = status.GetMethod("Compact", Static).Invoke(null, new object[] { new object[] { row("Kitten", false, new[] { "ideoligion forbids (Drug use: Prohibited (DrugUse_Prohibited))" }), row("Bowman", false, new[] { "will never do doctoring" }) }, surgery, true });
            string text = RiMCP_Json(none);
            Check(text.Contains("\"nobodyMayDo\":true") && text.Contains("Kitten: ideoligion forbids") && text.Contains("Bowman: will never do doctoring"), "with nobody allowed, the compact view says so with each surgeon's reason: " + text);
            object some = status.GetMethod("Compact", Static).Invoke(null, new object[] { new object[] { row("Matthew", true, null), row("Kitten", false, new[] { "ideoligion forbids (x)" }) }, surgery, true });
            string mixed = RiMCP_Json(some);
            Check(mixed.Contains("Matthew") && mixed.Contains("Kitten may not: ideoligion forbids"), "with someone allowed, the best is named and the others say why not: " + mixed);

            ThingDef drug = new ThingDef { defName = "TestDrug", ingestible = new IngestibleProperties() };
            ThingFilter filter = new ThingFilter();
            filter.SetAllow(drug, true);
            RecipeDef administer = new RecipeDef { defName = "Administer_TestDrug", workerClass = typeof(Recipe_AdministerIngestible), ingredients = new List<IngredientCount> { new IngredientCount { filter = filter } } };
            MethodInfo administered = status.GetMethod("AdministeredDrug", Static);
            Check(administered.Invoke(null, new object[] { administer }) == drug, "an Administer recipe's drug is read as Bill_Medical reads it");
            Check(administered.Invoke(null, new object[] { surgery }) == null, "a surgery administers no drug, so no ideoligion check applies to it");
        });
        Test("the game version check compares the game running with the one the mod was built against", () =>
        {
            Type info = mod.GetType("RiMCP.Util.BuildInfo", true);
            Version built = (Version)info.GetProperty("BuiltAgainst", Static).GetValue(null);
            Version running = (Version)info.GetProperty("Running", Static).GetValue(null);
            Check(built != null && running != null, "both versions are known: built " + built + ", running " + running);
            Check((bool)info.GetProperty("Mismatch", Static).GetValue(null) == (built != running), "mismatch is set exactly when they differ");
        });
        Test("set_work_priorities needs changes and posts them all in the body", () =>
        {
            ExpectCommandError(400, () => Invoke("RiMCP.Command.WorkPriorityService", "SetWorkPriorities", Request("/v1/work/priorities", "POST", "{\"changes\":[]}"), Route()));
            Check(mod.GetType("RiMCP.Command.WorkPriorityService", true).GetField("MaxChanges", Static) != null, "the batch has a pair limit");
        });
        Test("buttons that target through their owner name real targeting sources that send a colonist", () =>
        {
            HashSet<string> names = (HashSet<string>)mod.GetType("RiMCP.Command.GizmoService", true).GetField("SourceButtons", Static).GetValue(null);
            foreach (string name in names)
            {
                Type type = typeof(Designator).Assembly.GetType("RimWorld." + name);
                Check(type != null && typeof(ITargetingSource).IsAssignableFrom(type), name + " must be a game targeting source");
            }
            Check(typeof(JobDefOf).GetField("ActivateMonolith") != null, "the monolith's activation job must be JobDefOf.ActivateMonolith");
        });
        Test("orders that cannot be queued are refused before anything changes", () =>
        {
            foreach (string order in new[] { "move", "attack", "rescue", "tend" })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.PawnOrderCommandService", "OrderPawn",
                    Request("/v1/pawns/Human1/orders", "POST", "{\"order\":\"" + order + "\",\"queue\":true,\"x\":1,\"z\":1,\"targetId\":\"Human2\"}"), Route("pawnId", "Human1")));
            }
        });
        Test("animal management and transport pods: auto-slaughter limits are checked before acting, and the tools are offered", () =>
        {
            Type service = mod.GetType("RiMCP.Command.AnimalManagementService", true);
            Type entryType = service.GetNestedType("AutoSlaughterEntry", BindingFlags.NonPublic);
            Func<string, int?, object> entry = (name, total) =>
            {
                object made = Activator.CreateInstance(entryType, true);
                entryType.GetProperty("DefName").SetValue(made, name);
                entryType.GetProperty("MaxTotal").SetValue(made, total);
                return made;
            };
            Func<object[], Array> entries = items =>
            {
                Array array = Array.CreateInstance(entryType, items.Length);
                for (int i = 0; i < items.Length; i++) array.SetValue(items[i], i);
                return array;
            };
            Invoke("RiMCP.Command.AnimalManagementService", "ValidateSlaughter", entries(new[] { entry("Cow", 5), entry("Chicken", -1) }));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.AnimalManagementService", "ValidateSlaughter", entries(new[] { entry("Cow", -2) })));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.AnimalManagementService", "ValidateSlaughter", entries(new[] { entry("Cow", 1), entry("cow", 2) })));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.AnimalManagementService", "ValidateSlaughter", entries(new object[0])));
            Check(Invoke("RiMCP.Command.AnimalManagementService", "SettingsRefusal", new object[] { null }) != null, "only colony animals have a master");
            Check(Tool("list_transporters") != null && ToolProperties(Tool("load_transporters")).ContainsKey("podIds") && ToolProperties(Tool("launch_transporters")).ContainsKey("option"), "the transport pod tools are registered");
            Check(Tool("set_animal_settings") != null && Tool("get_auto_slaughter") != null && Tool("set_auto_slaughter") != null && Tool("set_pen") != null, "the animal management tools are registered");
        });
        Test("renaming checks lengths and characters before acting, and banishing asks first", () =>
        {
            Type bodyType = mod.GetType("RiMCP.Command.PawnIdentityService", true).GetNestedType("RenameBody", BindingFlags.NonPublic);
            Func<string, string, string, object> body = (first, nick, last) =>
            {
                object made = Activator.CreateInstance(bodyType, true);
                bodyType.GetProperty("First").SetValue(made, first);
                bodyType.GetProperty("Nick").SetValue(made, nick);
                bodyType.GetProperty("Last").SetValue(made, last);
                return made;
            };
            Invoke("RiMCP.Command.PawnIdentityService", "ValidateNames", body("Ada", "Ace", "O'Neil-Smith"));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.PawnIdentityService", "ValidateNames", body(null, null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.PawnIdentityService", "ValidateNames", body(null, "Seventeen letters", null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.PawnIdentityService", "ValidateNames", body("Bad<tag>", null, null)));
            Check(ToolProperties(Tool("banish_pawn")).ContainsKey("confirm"), "banish_pawn needs confirm to act");
        });
        Test("growth moments take only the passions offered, up to their count", () =>
        {
            ChoiceLetter_GrowthMoment growth = (ChoiceLetter_GrowthMoment)FormatterServices.GetUninitializedObject(typeof(ChoiceLetter_GrowthMoment));
            growth.passionChoices = new List<SkillDef> { new SkillDef { defName = "Cooking" }, new SkillDef { defName = "Mining" }, new SkillDef { defName = "Plants" } };
            growth.passionGainsCount = 2;
            Func<string[], int> passions = names => ((IList)Invoke("RiMCP.Command.GrowthMomentService", "Passions", growth, names)).Count;
            Check(passions(new[] { "Cooking", "mining" }) == 2, "a growth moment takes passions it offers, up to its count");
            ExpectCommandError(400, () => passions(new[] { "Cooking", "Mining", "Plants" }));
            ExpectCommandError(400, () => passions(new[] { "Shooting" }));
            ExpectCommandError(400, () => passions(new[] { "Cooking", "Cooking" }));
            ExpectCommandError(400, () => passions(new string[0]));
        });
        Test("mech group changes are checked before acting", () =>
        {
            Type mechBody = mod.GetType("RiMCP.Command.MechGroupService", true).GetNestedType("MechGroupBody", BindingFlags.NonPublic);
            Func<int?, string, float?, float?, object> mechGroup = (group, mode, below, until) =>
            {
                object made = Activator.CreateInstance(mechBody, true);
                mechBody.GetProperty("Group").SetValue(made, group);
                mechBody.GetProperty("WorkMode").SetValue(made, mode);
                mechBody.GetProperty("RechargeBelow").SetValue(made, below);
                mechBody.GetProperty("RechargeUntil").SetValue(made, until);
                return made;
            };
            Invoke("RiMCP.Command.MechGroupService", "Validate", mechGroup(1, "Work", null, null));
            Invoke("RiMCP.Command.MechGroupService", "Validate", mechGroup(2, null, 0.2f, 0.9f));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.MechGroupService", "Validate", mechGroup(null, "Work", null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.MechGroupService", "Validate", mechGroup(1, null, null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.MechGroupService", "Validate", mechGroup(1, null, 0.5f, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.MechGroupService", "Validate", mechGroup(1, null, 0.9f, 0.2f)));
        });
        Test("ritual starts are checked before acting, and the ritual window's factors and outcomes are read as it draws them", () =>
        {
            Type ritualBody = mod.GetType("RiMCP.Command.RitualService", true).GetNestedType("RitualBody", BindingFlags.NonPublic);
            Type ritualRole = mod.GetType("RiMCP.Command.RitualService", true).GetNestedType("RitualRoleBody", BindingFlags.NonPublic);
            Func<string, string, string, object> ritualStart = (ritual, target, role) =>
            {
                object made = Activator.CreateInstance(ritualBody, true);
                ritualBody.GetProperty("Ritual").SetValue(made, ritual);
                ritualBody.GetProperty("TargetId").SetValue(made, target);
                if (role != null)
                {
                    object entry = Activator.CreateInstance(ritualRole, true);
                    ritualRole.GetProperty("Role").SetValue(entry, role);
                    Array roles = Array.CreateInstance(ritualRole, 1);
                    roles.SetValue(entry, 0);
                    ritualBody.GetProperty("Roles").SetValue(made, roles);
                }
                return made;
            };
            ExpectCommandError(400, () => Invoke("RiMCP.Command.RitualService", "Validate", ritualStart(null, "Building_1", null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.RitualService", "Validate", ritualStart("Precept_1", null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.RitualService", "Validate", ritualStart("Precept_1", "Building_1", "role_changer")));
            Invoke("RiMCP.Command.RitualService", "Validate", ritualStart("Precept_1", "Building_1", null));
            Invoke("RiMCP.Command.RitualService", "Validate", ritualStart("bestowing", "Human12", null));
            Func<string, string, string, object> abilityStart = (ability, organizer, target) =>
            {
                object made = Activator.CreateInstance(ritualBody, true);
                ritualBody.GetProperty("Ability").SetValue(made, ability);
                ritualBody.GetProperty("OrganizerId").SetValue(made, organizer);
                ritualBody.GetProperty("TargetId").SetValue(made, target);
                return made;
            };
            Invoke("RiMCP.Command.RitualService", "Validate", abilityStart("LeaderSpeech", "Human1", null));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.RitualService", "Validate", abilityStart("LeaderSpeech", null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.RitualService", "Validate", ritualStart("animaLinking", "Plant_TreeAnima1", null)));
            object both = abilityStart("LeaderSpeech", "Human1", null);
            ritualBody.GetProperty("Ritual").SetValue(both, "Precept_1");
            ExpectCommandError(400, () => Invoke("RiMCP.Command.RitualService", "Validate", both));
            Check(typeof(Dialog_BeginRitual).GetField("ritual", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null, "the ritual window must keep its ritual where RimMCP reads it");
            Type ritualService = mod.GetType("RiMCP.Command.RitualService", true);
            MethodInfo qualityFactors = (MethodInfo)ritualService.GetField("QualityFactors", Static).GetValue(null);
            MethodInfo outcomePossibilities = (MethodInfo)ritualService.GetField("OutcomePossibilities", Static).GetValue(null);
            Check(qualityFactors != null && qualityFactors.GetParameters().Length == 1 && qualityFactors.GetParameters()[0].ParameterType == typeof(FloatRange).MakeByRefType() && typeof(IEnumerable<QualityFactor>).IsAssignableFrom(qualityFactors.ReturnType),
                "the ritual window's quality factors are read as it draws them: PopulateQualityFactors(out FloatRange) giving QualityFactors");
            Check(outcomePossibilities != null && outcomePossibilities.GetParameters().Length == 0 && typeof(IEnumerable<ILordJobOutcomePossibility>).IsAssignableFrom(outcomePossibilities.ReturnType),
                "the ritual window's outcome chances are read as it draws them: PopulateOutcomePossibilities weighted by quality range");
        });
        Test("needs, coolers, colony status sections and power links are read as the game builds them", () =>
        {
            Check(typeof(Need).GetField("threshPercents", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null, "a need must keep its thresholds where RimMCP reads them for the Needs tab");
            Type temperature = mod.GetType("RiMCP.Read.TempControl", true);
            // Building_Cooler.TickRare: Position + South.RotatedBy(Rotation) gets the temperature change,
            // Position + North.RotatedBy(Rotation) the pushed heat. Rotated north, it cools south.
            Func<string, Rot4, IntVec3> side = (name, rot) => (IntVec3)temperature.GetMethod(name, Static).Invoke(null, new object[] { new IntVec3(10, 0, 10), rot });
            Check(side("ColdSide", Rot4.North) == new IntVec3(10, 0, 9) && side("HotSide", Rot4.North) == new IntVec3(10, 0, 11)
                && side("ColdSide", Rot4.South) == new IntVec3(10, 0, 11) && side("HotSide", Rot4.South) == new IntVec3(10, 0, 9)
                && side("ColdSide", Rot4.East) == new IntVec3(9, 0, 10) && side("HotSide", Rot4.East) == new IntVec3(11, 0, 10)
                && side("ColdSide", Rot4.West) == new IntVec3(11, 0, 10) && side("HotSide", Rot4.West) == new IntVec3(9, 0, 10),
                "a cooler cools the cell south of it by its rotation and pushes heat north, as Building_Cooler.TickRare does");
            // A working cooler (one cooling a storage room) is described without a problems key;
            // the colony status's freezer risk must read that as no problems, not fail.
            MethodInfo problemsIn = temperature.GetMethod("ProblemsIn", Static);
            Dictionary<string, object> healthy = new Dictionary<string, object> { { "kind", "cooler" }, { "targetTempC", -10f }, { "operating", true } };
            Dictionary<string, object> blocked = new Dictionary<string, object> { { "kind", "cooler" }, { "operating", false }, { "problems", new[] { "cooler not working: hot side blocked by Wall at 1,2." } } };
            Check(((string[])problemsIn.Invoke(null, new object[] { healthy })).Length == 0 && ((string[])problemsIn.Invoke(null, new object[] { blocked })).Length == 1 && ((string[])problemsIn.Invoke(null, new object[] { null })).Length == 0,
                "a healthy cooler's description, without problems, reads as no problems");
            // A dashboard section that throws is reported as failed, not the whole status.
            List<object> failedSections = new List<object>();
            object section = mod.GetType("RiMCP.Read.GameReadService", true).GetMethod("Section", Static).MakeGenericMethod(typeof(object))
                .Invoke(null, new object[] { failedSections, "environment", (Func<object>)(() => { throw new KeyNotFoundException("The given key 'problems' was not present in the dictionary."); }) });
            Check(section == null && failedSections.Count == 1, "a failing colony status section is reported in failedSections and the rest still returns");
            Check((int)temperature.GetField("SoonDays", Static).GetValue(null) == GenDate.DaysPerQuadrum, "stored perishables count as a risk when they rot within a quadrum");
            // A building that takes power connects to the nearest transmitter within ConnectMaxDist
            // of its position, as PowerConnectionMaker.BestTransmitterForConnector searches.
            Type powerLink = mod.GetType("RiMCP.Read.PowerLink", true);
            Check((int)typeof(PowerConnectionMaker).GetField("ConnectMaxDist", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).GetValue(null) == (int)powerLink.GetField("ConnectMaxDist", Static).GetValue(null),
                "the power connection reach matches PowerConnectionMaker.ConnectMaxDist");
            string[] conduitRuns = (string[])powerLink.GetMethod("RunsOf", Static).Invoke(null, new object[] { new[] { new IntVec3(126, 0, 5), new IntVec3(127, 0, 5), new IntVec3(128, 0, 5), new IntVec3(130, 0, 5), new IntVec3(126, 0, 4), new IntVec3(127, 0, 5) } });
            Check(string.Join(" ", conduitRuns) == "126,4 126-128,5 130,5", "conduit cells are listed as runs along x: " + string.Join(" ", conduitRuns));
            Check(typeof(Dialog_MessageBox).GetField("text", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null, "a message box must keep its text where RimMCP reads it to know the boxes the game raises");
        });
        Test("fishing zones and plans are checked before acting, and wind paths and construction reads exist", () =>
        {
            Type fishingBody = mod.GetType("RiMCP.Command.ZoneCommandService", true).GetNestedType("FishingBody", BindingFlags.NonPublic);
            Func<string, int?, float?, object> fishing = (mode, count, population) =>
            {
                object made = Activator.CreateInstance(fishingBody, true);
                fishingBody.GetProperty("Mode").SetValue(made, mode);
                fishingBody.GetProperty("Count").SetValue(made, count);
                fishingBody.GetProperty("TargetPopulation").SetValue(made, population);
                return made;
            };
            ExpectCommandError(400, () => Invoke("RiMCP.Command.ZoneCommandService", "ValidateFishing", fishing("Sometimes", null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.ZoneCommandService", "ValidateFishing", fishing(null, -1, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.ZoneCommandService", "ValidateFishing", fishing(null, null, 1.5f)));
            Invoke("RiMCP.Command.ZoneCommandService", "ValidateFishing", fishing("targetcount", 20, 0.5f));
            Type planBody = mod.GetType("RiMCP.Command.PlanService", true).GetNestedType("PlanBody", BindingFlags.NonPublic);
            Type rectBody = mod.GetType("RiMCP.Command.CellRectBody", true);
            Func<bool, string, string, bool?, object> plan = (add, color, id, delete) =>
            {
                object made = Activator.CreateInstance(planBody, true);
                if (add)
                {
                    planBody.GetProperty("Add").SetValue(made, Array.CreateInstance(rectBody, 1));
                }
                planBody.GetProperty("Color").SetValue(made, color);
                planBody.GetProperty("PlanId").SetValue(made, id);
                planBody.GetProperty("Delete").SetValue(made, delete);
                return made;
            };
            ExpectCommandError(400, () => Invoke("RiMCP.Command.PlanService", "Validate", plan(false, null, null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.PlanService", "Validate", plan(true, null, null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.PlanService", "Validate", plan(true, "PlanBlue", "Plan_1", true)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.PlanService", "Validate", plan(false, null, "Plan_1", null)));
            Invoke("RiMCP.Command.PlanService", "Validate", plan(true, "PlanBlue", null, null));
            Invoke("RiMCP.Command.PlanService", "Validate", plan(false, null, "Plan_1", true));
            Check(typeof(Designator_Plan_Add).GetProperty("Colors", BindingFlags.Static | BindingFlags.Public) != null, "the plan colours must be Designator_Plan_Add.Colors");
            BindingFlags anyField = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            Check(typeof(CompPowerPlantWind).GetField("windPathBlockedCells", anyField) != null && typeof(CompPowerPlantWind).GetField("PowerReductionPercentPerObstacle", anyField) != null, "a wind turbine's blocked cells and per-obstacle reduction must be where RimMCP reads them");
            string[] buildingIncludes = (string[])((Dictionary<string, object>)((Dictionary<string, object>)ToolProperties(Tool("list_buildings"))["include"])["items"])["enum"];
            Check(buildingIncludes.Contains("construction"), "list_buildings must offer include=construction");
            Check(Tool("list_pawn_actions") != null && Field<string>(Tool("list_pawn_actions"), "Description").Contains("whyNoOptions"), "list_pawn_actions must say when it explains an empty menu");
            Check(typeof(Zone_Fishing).GetField("allowed", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) != null, "a fishing zone's allow toggle must be its allowed field");
        });
        Test("entity containment changes are checked before acting", () =>
        {
            Type entityBody = mod.GetType("RiMCP.Command.EntityService", true).GetNestedType("EntityBody", BindingFlags.NonPublic);
            Func<string, bool?, string, object> entity = (platform, cancel, mode) =>
            {
                object made = Activator.CreateInstance(entityBody, true);
                entityBody.GetProperty("PlatformId").SetValue(made, platform);
                entityBody.GetProperty("CancelTransfer").SetValue(made, cancel);
                entityBody.GetProperty("ContainmentMode").SetValue(made, mode);
                return made;
            };
            ExpectCommandError(400, () => Invoke("RiMCP.Command.EntityService", "Validate", entity(null, null, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.EntityService", "Validate", entity("Building_1", true, null)));
            ExpectCommandError(400, () => Invoke("RiMCP.Command.EntityService", "Validate", entity(null, null, "Torture")));
            Invoke("RiMCP.Command.EntityService", "Validate", entity("Building_1", null, "study"));
            Check(Enum.GetNames(typeof(EntityContainmentMode)).SequenceEqual((string[])((Dictionary<string, object>)ToolProperties(Tool("set_entity"))["containmentMode"])["enum"]), "set_entity must offer exactly the game's containment modes");
            foreach (string permitBody in new[] { "{}", "{\"permit\":\"CallMilitaryAidSmall\",\"option\":\"first\"}", "{\"permit\":\"CallMilitaryAidSmall\",\"targetId\":\"Human1\",\"x\":3,\"z\":4}" })
            {
                ExpectCommandError(400, () => Invoke("RiMCP.Command.RoyaltyService", "UsePermit", Request("/v1/pawns/Human1/permits", "POST", permitBody), Route("pawnId", "Human1")));
            }
            ExpectCommandError(400, () => Invoke("RiMCP.Command.StylingService", "StylePawn", Request("/v1/pawns/Human1/style", "POST", "{\"hair\":\"Bob\"}"), Route("pawnId", "Human1")));
        });
        Test("set_pawn_assignment offers the Slave tab's modes and confirm", () =>
        {
            string[] kinds = (string[])((Dictionary<string, object>)ToolProperties(Tool("set_pawn_assignment"))["assignmentKind"])["enum"];
            Check(kinds.Contains("slaveInteraction"), "set_pawn_assignment offers the Slave tab's mode");
            Check(ToolProperties(Tool("set_pawn_assignment")).ContainsKey("confirm"), "set_pawn_assignment takes confirm for the Slave tab's warning");
            Type assignments = mod.GetType("RiMCP.Command.PawnAssignmentCommandService", true);
            Check(assignments.GetField("AnyWardenForEnslaving", Static).GetValue(null) != null && assignments.GetField("AnyWardenForViolence", Static).GetValue(null) != null, "the Prisoner tab's warden checks are found");
        });
        Test("the Learning helper can be turned off and its note dismissed through set_game_settings", () =>
        {
            Dictionary<string, object> properties = ToolProperties(Tool("set_game_settings"));
            Check(properties.ContainsKey("learningHelper") && properties.ContainsKey("dismissLesson"), "set_game_settings offers learningHelper and dismissLesson");
        });
        Test("building owners: a building without an owner button shows no owners", () =>
        {
            object building = Activator.CreateInstance(typeof(Building));
            Check(Invoke("RiMCP.Read.BuildingReadService", "SerializeOwners", building) == null, "owners are only shown for assignable buildings");
            Check(((string)Field<string>(Tool("list_buildings"), "Description")).Contains("owners") && ((string)Field<string>(Tool("list_pawns"), "Description")).Contains("owns"), "the tools say they show owners");
        });
        Test("order_caravan checks each order's fields before acting (split among them), reads tiles as list_world gives them, and caravans can be formed and trade", () =>
        {
            Type service = mod.GetType("RiMCP.Command.CaravanService", true);
            Type bodyType = service.GetNestedType("CaravanBody", BindingFlags.NonPublic);
            Func<string, string, string, string, string, object> body = (order, tile, option, gizmo, revision) =>
            {
                object made = Activator.CreateInstance(bodyType, true);
                bodyType.GetProperty("Order").SetValue(made, order);
                bodyType.GetProperty("Tile").SetValue(made, tile);
                bodyType.GetProperty("Option").SetValue(made, option);
                bodyType.GetProperty("Gizmo").SetValue(made, gizmo);
                bodyType.GetProperty("Revision").SetValue(made, revision);
                return made;
            };
            Func<object, string> validate = made => (string)Invoke("RiMCP.Command.CaravanService", "Validate", made);
            Check(validate(body("Move", "12,0", null, null, null)) == "move" && validate(body("stop", null, null, null, null)) == "stop" && validate(body("button", null, null, "2", "r")) == "button", "well-formed orders pass");
            ExpectCommandError(400, () => validate(body("move", null, null, null, null)));
            ExpectCommandError(400, () => validate(body("move", "12,0", null, "1", null)));
            ExpectCommandError(400, () => validate(body("move", "north", null, null, null)));
            ExpectCommandError(400, () => validate(body("stop", "12,0", null, null, null)));
            ExpectCommandError(400, () => validate(body("button", null, null, "2", null)));
            ExpectCommandError(400, () => validate(body("settle", null, null, null, null)));
            object split = body("split", null, null, null, null);
            bodyType.GetProperty("Pawns").SetValue(split, new[] { "Human1" });
            Check(validate(split) == "split", "a split names the pawns who leave");
            ExpectCommandError(400, () => validate(body("split", null, null, null, null)));
            object stray = body("stop", null, null, null, null);
            bodyType.GetProperty("Preview").SetValue(stray, (bool?)true);
            ExpectCommandError(400, () => validate(stray));
            Check(ToolProperties(Tool("form_caravan")).ContainsKey("destinationTile") && ToolProperties(Tool("trade")).ContainsKey("caravanId") && ToolProperties(Tool("get_trade")).ContainsKey("caravanId") && ToolProperties(Tool("trade")).ContainsKey("gift"), "forming caravans, trading from one, and gifts are offered");
            object tile = Invoke("RiMCP.Command.CaravanService", "ParseTile", "1234, 1");
            Check(tile.ToString() == "1234,1", "a tile reads back as list_world writes it: " + tile);
            Check(Tool("order_caravan") != null && Field<string>(Tool("list_caravans"), "Group") == "observe", "the caravan tools are registered");
        });
        Test("designations read back: every map symbol has a legend entry, and list_pawns offers the designated filter", () =>
        {
            Type service = mod.GetType("RiMCP.Read.MapViewReadService", true);
            string precedence = (string)service.GetField("DesignationPrecedence", Static).GetValue(null);
            object designations = ((Array)service.GetField("Layers", Static).GetValue(null)).Cast<object>().First(layer => Field<string>(layer, "Name") == "designations");
            IDictionary legend = (IDictionary)designations.GetType().GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance).First(field => typeof(IDictionary).IsAssignableFrom(field.FieldType)).GetValue(designations);
            Check(precedence.All(symbol => legend.Contains(symbol)) && legend.Keys.Cast<char>().All(symbol => precedence.IndexOf(symbol) >= 0), "each designation symbol must be both ranked and explained");
            string[] filters = (string[])((Dictionary<string, object>)ToolProperties(Tool("list_pawns"))["filter"])["enum"];
            string[] supported = (string[])mod.GetType("RiMCP.Read.PawnReadService", true).GetField("SupportedFilters", Static).GetValue(null);
            Check(filters.Contains("designated") && filters.OrderBy(name => name, StringComparer.Ordinal).SequenceEqual(supported.OrderBy(name => name, StringComparer.Ordinal)), "list_pawns offers exactly the filters it handles");
        });
    }
}
