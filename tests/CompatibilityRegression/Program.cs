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

internal static partial class Program
{
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    private static readonly MiniJson Json = new MiniJson();
    private static Assembly mod;
    private static string modPath;
    private static ResearchProjectDef alpha;
    private static string gameFolder;
    private static int passed;
    private static int failed;

    private static int Main(string[] args)
    {
        if (args.Length != 2)
        {
            Console.Error.WriteLine("Usage: CompatibilityRegression.exe <RimWorld 1.7 folder with Assembly-CSharp.dll> <RiMCP.dll>");
            return 2;
        }
        string managed = Path.GetFullPath(args[0]);
        gameFolder = managed;
        AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
        {
            string path = Path.Combine(managed, new AssemblyName(e.Name).Name + ".dll");
            return File.Exists(path) ? Assembly.LoadFrom(path) : null;
        };
        try
        {
            return Run(Path.GetFullPath(args[1]));
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 2;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int Run(string modFile)
    {
        modPath = modFile;
        mod = Assembly.LoadFrom(modPath);
        Console.WriteLine("Testing " + mod.GetName().Version + " with RimWorld " + typeof(Game).Assembly.GetName().Version);
        // All state belongs to this test process. No game startup, networking,
        // player config, or native Unity initialization is performed.
        Current.Game = null;
        Current.CreatingWorld = null;
        Current.ProgramState = ProgramState.Entry;
        typeof(DefOfHelper).GetField("bindingNow", Static).SetValue(null, true);
        SetAccess("full", AllGroups());
        alpha = Project("RegressionAlpha");
        Project("RegressionBeta");
        Project("RegressionGamma");
        foreach (string suffix in new[] { "Alpha", "Beta", "Gamma" })
            DefDatabase<WorkTypeDef>.Add(new WorkTypeDef { defName = "RegressionWork" + suffix, label = "Regression work " + suffix });

        ReadsTests();
        RuntimeTests();
        OrdersTests();
        WatchesTests();
        FeaturesTests();
        AdministrationTests();
        Console.WriteLine(passed + " passed; " + failed + " failed.");
        return failed == 0 ? 0 : 1;
    }

    private static ResearchProjectDef Project(string name)
    {
        var project = new ResearchProjectDef { defName = name, label = name, baseCost = 100f, description = "Regression research metadata" };
        DefDatabase<ResearchProjectDef>.Add(project);
        return project;
    }

    private static int dispatcherRuns;

    private static object CountedRun(int sleepMs)
    {
        Interlocked.Increment(ref dispatcherRuns);
        Thread.Sleep(sleepMs);
        return mod.GetType("RiMCP.Bridge.BridgeResponse", true).GetMethod("Json", Static).Invoke(null, new object[] { 200, "{}" });
    }

    private static object AdvanceRun(object game, object baseline, string[] stopOn = null, string requestId = null, int id = 1)
    {
        Type type = mod.GetType("RiMCP.Command.AdvanceRun", true);
        stopOn = stopOn ?? (string[])type.GetField("DefaultStopOn").GetValue(null);
        int start = Field<int>(baseline, "Tick");
        return Activator.CreateInstance(type, new object[] { id, requestId, game, TimeSpeed.Superfast, start, start + 100, 1f, stopOn, baseline });
    }

    private static void Step(object run, object observation)
    {
        run.GetType().GetMethod("Step").Invoke(run, new[] { observation });
    }

    private static object Observation(object game, int tick, TimeSpeed speed, string threat = null, object[] colonists = null, object[] letters = null)
    {
        object observation = New("AdvanceObservation", "Game", game, "Playing", true, "Tick", tick, "Speed", speed, "Threat", threat);
        IDictionary colonistsById = Field<IDictionary>(observation, "Colonists");
        foreach (object colonist in colonists ?? new object[0]) colonistsById[Field<string>(colonist, "Id")] = colonist;
        IDictionary lettersById = Field<IDictionary>(observation, "Letters");
        foreach (object letter in letters ?? new object[0]) lettersById[Field<int>(letter, "Id")] = letter;
        return observation;
    }

    private static object LowFood(object observation, string detail)
    {
        observation.GetType().GetField("LowFood").SetValue(observation, detail);
        return observation;
    }

    private static object Colonist(string id, bool downed = false, bool bleeding = false, int injuries = 0)
    {
        return New("ColonistState", "Id", id, "Name", id, "Downed", downed, "Bleeding", bleeding, "Injuries", injuries);
    }

    private static object Letter(int id, string label, bool threat)
    {
        return New("LetterState", "Id", id, "Label", label, "Threat", threat);
    }

    private static string[] Events(object run)
    {
        return Field<IEnumerable>(run, "Events").Cast<object>().Select(change => Field<string>(change, "Kind")).ToArray();
    }

    private sealed class CustomPress : Command_Action
    {
        public override void ProcessInput(UnityEngine.Event ev)
        {
        }
    }

    private sealed class FakeArchivable : IArchivable
    {
        private readonly string id;
        private readonly int tick;

        public FakeArchivable(string id, int tick)
        {
            this.id = id;
            this.tick = tick;
        }

        public UnityEngine.Texture ArchivedIcon => null;
        public UnityEngine.Color ArchivedIconColor => default(UnityEngine.Color);
        public string ArchivedLabel => id;
        public string ArchivedTooltip => id;
        public int CreatedTicksGame => tick;
        public bool CanCullArchivedNow => true;
        public LookTargets LookTargets => null;
        public void OpenArchived() { }
        public void ExposeData() { }
        public string GetUniqueLoadID() => id;
    }

    private static Type AgentLogType()
    {
        return mod.GetType("RiMCP.Command.AgentLog", true);
    }

    private static object LogCall(string method, params object[] args)
    {
        MethodInfo found = AgentLogType().GetMethods(Static).First(each => each.Name == method && each.GetParameters().Length == args.Length);
        try { return found.Invoke(null, args); }
        catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }

    private static List<object> LogEntries()
    {
        return ((IEnumerable)AgentLogType().GetProperty("Entries", Static).GetValue(null)).Cast<object>().ToList();
    }

    private static string Describe(object entry)
    {
        return Field<string>(entry, "Outcome") + ": " + Field<string>(entry, "Line") + " [" + Field<string>(entry, "Detail") + "]";
    }

    private static object forButton(Command command)
    {
        try { return mod.GetType("RiMCP.Command.GameActions", true).GetMethod("ForButton", Static, null, new[] { typeof(Command) }, null).Invoke(null, new object[] { command }); }
        catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }

    private sealed class ModVerb : Verb_Shoot
    {
    }

    private sealed class FakeDialog
    {
        public int Activations;
        public object Key = "first";
        public bool Open = true;
        public bool CanCancel;
        public bool Cancelled;
        public bool Covered;
        public string NotReady;
        public List<string[]> Options = new List<string[]> { new[] { "1", "0", "Yes", null }, new[] { "2", "1", "No", null } };
        public List<string> Chosen = new List<string>();
        public Action<string> OnChoose = id => { };
    }

    // As Press.Execute answers: checked against the page, chosen, then settled even if it failed.
    private static object AnswerPage(object interaction, int page, string option, object value)
    {
        Type runner = mod.GetType("RiMCP.Command.Interactions", true);
        object[] args = { interaction, page, option, value, null };
        object chosen;
        try
        {
            chosen = runner.GetMethod("Prepare", Static).Invoke(null, args);
        }
        catch (TargetInvocationException e)
        {
            throw e.InnerException ?? e;
        }
        try
        {
            ((Action)args[4])();
        }
        finally
        {
            runner.GetMethod("Settle", Static).Invoke(null, new[] { interaction });
        }
        return chosen;
    }

    private static object FakeAdapter(FakeDialog fake)
    {
        Type adapterType = mod.GetType("RiMCP.Command.DialogAdapter", true);
        Type optionType = mod.GetType("RiMCP.Command.DialogOption", true);
        object adapter = Activator.CreateInstance(adapterType);
        Action<string, object> set = (name, value) => adapterType.GetField(name).SetValue(adapter, value);
        set("Kind", "dialog");
        set("IsOpen", (Func<bool>)(() => fake.Open));
        set("PageKey", (Func<object>)(() => fake.Key));
        set("Title", (Func<string>)(() => null));
        set("Question", (Func<string>)(() => "Do you agree?"));
        set("CanCancel", (Func<bool>)(() => fake.CanCancel));
        set("Cancel", (Action)(() => { fake.Cancelled = true; fake.Open = false; }));
        set("Covered", (Func<bool>)(() => fake.Covered));
        set("Options", Typed(adapterType.GetField("Options").FieldType, args =>
        {
            IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(optionType));
            foreach (string[] option in fake.Options) list.Add(Activator.CreateInstance(optionType, option[0], int.Parse(option[1]), option[2], option[3]));
            return list;
        }));
        set("NotReady", Typed(adapterType.GetField("NotReady").FieldType, args => fake.NotReady));
        set("Activations", (Func<int>)(() => fake.Activations));
        set("Choose", Typed(adapterType.GetField("Choose").FieldType, args =>
        {
            string id = (string)optionType.GetField("Id").GetValue(args[0]);
            fake.Activations++;
            fake.Chosen.Add(id);
            fake.OnChoose(id);
            return null;
        }));
        return adapter;
    }

    // A delegate of a type naming the mod's internal types, calling body with its arguments.
    private static Delegate Typed(Type delegateType, Func<object[], object> body)
    {
        MethodInfo invoke = delegateType.GetMethod("Invoke");
        ParameterExpression[] parameters = invoke.GetParameters().Select(parameter => Expression.Parameter(parameter.ParameterType)).ToArray();
        Expression call = Expression.Invoke(Expression.Constant(body), Expression.NewArrayInit(typeof(object), parameters.Select(parameter => (Expression)Expression.Convert(parameter, typeof(object)))));
        Expression result = invoke.ReturnType == typeof(void) ? call : Expression.Convert(call, invoke.ReturnType);
        return Expression.Lambda(delegateType, result, parameters).Compile();
    }

    private static object HistoryEntry(string loadId, int tick, int messageId = -1, int frame = 0)
    {
        return Activator.CreateInstance(mod.GetType("RiMCP.Read.HistoryEntry", true), new object[] { null, loadId, tick, messageId, frame });
    }

    private static object HistoryPage(IEnumerable entries, string since, int limit, string loadId, int frame, int tick, object loss = null)
    {
        IList typed = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(mod.GetType("RiMCP.Read.HistoryEntry", true)));
        foreach (object entry in entries) typed.Add(entry);
        return Invoke("RiMCP.Read.EventHistory", "Page", typed, since, limit, loadId, frame, tick, loss);
    }

    private static string[] HistoryIds(object page, string field)
    {
        return Field<IEnumerable>(page, field).Cast<object>().Select(entry => Field<string>(entry, "LoadId")).ToArray();
    }

    private static string HistoryCursor(object page)
    {
        object next = Field<object>(page, "Next");
        return (string)next.GetType().GetMethod("Encode").Invoke(next, null);
    }

    private static object New(string type, params object[] fields)
    {
        object value = Activator.CreateInstance(mod.GetType("RiMCP.Command." + type, true), true);
        for (int i = 0; i < fields.Length; i += 2) value.GetType().GetField((string)fields[i]).SetValue(value, fields[i + 1]);
        return value;
    }

    private static T Field<T>(object value, string name)
    {
        return (T)value.GetType().GetField(name).GetValue(value);
    }

    private static string[] AllGroups()
    {
        return (string[])mod.GetType("RiMCP.Shared.ToolGroups", true).GetField("All").GetValue(null);
    }

    private static void SetAccess(string preset, string[] groups)
    {
        mod.GetType("RiMCP.Bridge.BridgeRuntime", true).GetMethod("ApplyAccess", Static, null, new[] { typeof(string), typeof(IEnumerable<string>) }, null).Invoke(null, new object[] { preset, groups });
    }

    private static int AccessRevision()
    {
        object access = mod.GetType("RiMCP.Bridge.BridgeRuntime", true).GetProperty("Access", Static).GetValue(null);
        return Field<int>(access, "Revision");
    }

    // Operations: a step factory for tests, built as the internal Func<Operation, IEnumerable<string>>.
    private static Delegate Steps(Func<object, IEnumerable<string>> body)
    {
        Type operation = mod.GetType("RiMCP.Command.Operation", true);
        ParameterExpression parameter = Expression.Parameter(operation, "operation");
        Expression call = Expression.Invoke(Expression.Constant(body), Expression.Convert(parameter, typeof(object)));
        return Expression.Lambda(typeof(Func<,>).MakeGenericType(operation, typeof(IEnumerable<string>)), call, parameter).Compile();
    }

    private static Type Runner()
    {
        return mod.GetType("RiMCP.Command.OperationRunner", true);
    }

    private static object StartOperation(string tool, string group, string requestId, string fingerprint, Func<object, IEnumerable<string>> body)
    {
        try { return Runner().GetMethod("Start", Static).Invoke(null, new object[] { tool, group, requestId, fingerprint, Steps(body) }); }
        catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }

    private static void RunnerUpdate()
    {
        Runner().GetMethod("Update", Static).Invoke(null, null);
    }

    private static object OperationById(string id)
    {
        return Runner().GetMethod("Find", Static).Invoke(null, new object[] { id });
    }

    private static string OperationState(object operation)
    {
        return Field<string>(operation, "State");
    }

    private static string OperationId(object operation)
    {
        return Field<string>(operation, "Id");
    }

    private static void SetOperationField(object operation, string name, object value)
    {
        operation.GetType().GetField(name).SetValue(operation, value);
    }

    private static IEnumerable<string> TwoSteps(List<string> log)
    {
        log.Add("a");
        yield return "a";
        log.Add("b");
        yield return "b";
    }

    private static IEnumerable<string> Finish()
    {
        yield break;
    }

    private static IEnumerable<string> Throws(Exception exception)
    {
        throw exception;
#pragma warning disable CS0162
        yield break;
#pragma warning restore CS0162
    }

    // A native step that is the operation's last: nothing runs after it.
    private static IEnumerable<string> NativeLast(object operation, Func<bool> released)
    {
        SetOperationField(operation, "InNativeStep", true);
        while (!released())
        {
            yield return "native";
        }
        SetOperationField(operation, "InNativeStep", false);
    }

    private static IEnumerable<string> HoldUntil(object operation, Func<bool> released)
    {
        operation.GetType().GetField("ProtectsGame", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).SetValue(operation, true);
        while (!released())
        {
            yield return "holding";
        }
    }

    private static IEnumerable<string> NativeThenMore(object operation, List<string> log)
    {
        SetOperationField(operation, "InNativeStep", true);
        yield return "native";
        SetOperationField(operation, "InNativeStep", false);
        log.Add("native done");
        yield return "native done";
        log.Add("after");
        yield return "after";
    }

    private static Dictionary<string, object> SetupCall(string method, string path, string body)
    {
        object response = Invoke("RiMCP.Command.SetupCommandService", method, Request(path, "POST", body), Route());
        return Json.Deserialize<Dictionary<string, object>>((string)response.GetType().GetField("Body").GetValue(response));
    }

    private static IEnumerable<string> LoadingUntil(object operation, Func<bool> released)
    {
        SetOperationField(operation, "InNativeStep", true);
        SetOperationField(operation, "ReplacingGame", true);
        while (!released())
        {
            yield return "loading";
        }
        SetOperationField(operation, "InNativeStep", false);
        SetOperationField(operation, "ReplacingGame", false);
        yield return "loaded";
        yield return "after";
    }

    // The Gear tab's rules, on facts set here rather than read from a pawn: a test cannot make one.
    private static void CheckGearDropRefusals()
    {
        Type factsType = mod.GetType("RiMCP.Command.GearDropFacts", true);
        Func<string, bool, string[], string> refusal = (item, inventory, set) =>
        {
            object facts = Activator.CreateInstance(factsType);
            factsType.GetField("Pawn").SetValue(facts, "Ana");
            factsType.GetField("Item").SetValue(facts, item);
            factsType.GetField("Inventory").SetValue(facts, inventory);
            factsType.GetField("OfPlayer").SetValue(facts, true);
            factsType.GetField("ColonistPlayerControlled").SetValue(facts, true);
            factsType.GetField("FreeColonistSpawned").SetValue(facts, true);
            foreach (string name in set)
            {
                FieldInfo field = factsType.GetField(name.TrimStart('!'));
                field.SetValue(facts, field.FieldType == typeof(string) ? (object)"berserk" : !name.StartsWith("!"));
            }
            return (string)Invoke("RiMCP.Command.DropGearCommandService", "Refusal", facts);
        };
        Check(refusal("revolver", false, new string[0]) == null, "a colonist's weapon can be dropped");
        Check(refusal("duster", false, new string[0]) == null && refusal("herbal medicine", true, new string[0]) == null, "a colonist's apparel and inventory can be dropped");
        string downed = refusal("revolver", false, new[] { "Downed", "Locked" });
        Check(downed != null && downed.Contains("downed") && downed.Contains("list_pawn_actions"), "a downed pawn drops nothing, and is pointed at stripping first: " + downed);
        Check((refusal("revolver", false, new[] { "MentalState" }) ?? "").Contains("berserk"), "a pawn in a mental state names it");
        Check(refusal("revolver", false, new[] { "Carried" }) != null, "a carried pawn drops nothing");
        Check(refusal("revolver", false, new[] { "!OfPlayer" }) != null, "another faction's pawn drops nothing");

        string[] prisoner = { "!OfPlayer", "PrisonerOfColony", "!ColonistPlayerControlled" };
        string worn = refusal("duster", false, prisoner);
        Check(worn != null && worn.Contains("inventory"), "a prisoner's worn gear stays on at home, and the reason says its inventory can go: " + worn);
        Check(refusal("knife", true, prisoner) == null, "a prisoner's inventory can be dropped");
        Check(refusal("duster", false, prisoner.Concat(new[] { "AwayFromHome" }).ToArray()) == null, "away from home a prisoner's worn gear can be dropped");
        Check(refusal("knife", true, prisoner.Concat(new[] { "!FreeColonistSpawned" }).ToArray()) != null, "a prisoner's gear needs a free colonist on the map");
        Check(refusal("knife", true, prisoner.Concat(new[] { "PrisonBreakingOrLeaving" }).ToArray()) != null, "a prisoner breaking out drops nothing");

        Check((refusal("duster", false, new[] { "Locked" }) ?? "").Contains("locked"), "locked apparel is refused as locked");
        Check((refusal("revolver", false, new[] { "LodgerBlocked" }) ?? "").Contains("lodger"), "a quest lodger keeps what the quest says");
        Check(refusal("revolver", false, new[] { "DestroyGearOnDrop" }) != null, "gear destroyed on drop is not dropped");
        Check(refusal("cloth", true, new[] { "DestroyedOnDrop" }) != null, "an item destroyed on drop is not dropped");
    }

    private static string RiMCP_Json(object value)
    {
        return (string)mod.GetType("RiMCP.Util.Json", true).GetMethod("Serialize", Static).Invoke(null, new[] { value });
    }

    private static object Tool(string name)
    {
        return ((IEnumerable)mod.GetType("RiMCP.Shared.ToolManifest", true).GetProperty("McpTools", Static).GetValue(null)).Cast<object>().Single(tool => Field<string>(tool, "Name") == name);
    }

    private static Dictionary<string, object> ToolProperties(object spec)
    {
        return (Dictionary<string, object>)Field<Dictionary<string, object>>(spec, "InputSchema")["properties"];
    }

    // A tool's enum of kinds must match the table its handler dispatches on.
    private static void CheckOfferedKinds(string tool, string property, string handler, string table)
    {
        string[] offered = (string[])((Dictionary<string, object>)ToolProperties(Tool(tool))[property])["enum"];
        Type type = mod.GetType(handler, true);
        // Kinds handled outside the table, such as order_pawn's clean, are named in OtherKinds.
        FieldInfo others = type.GetField("OtherKinds", Static);
        string[] handled = ((Array)type.GetField(table, Static).GetValue(null)).Cast<object>().Select(kind => Field<string>(kind, "Name"))
            .Concat(others == null ? new string[0] : (string[])others.GetValue(null)).ToArray();
        Check(offered.OrderBy(name => name, StringComparer.Ordinal).SequenceEqual(handled.OrderBy(name => name, StringComparer.Ordinal)), tool + " offers " + string.Join(", ", offered) + " but handles " + string.Join(", ", handled));
    }

    // A retry that finds a receipt must not act again: a player may have changed what the command
    // would now do, so acting again could undo the player. Every outcome is kept for that reason.
    private static void CheckReceipts()
    {
        Type resultType = mod.GetType("RiMCP.Command.CommandResult", true);
        MethodInfo once = mod.GetType("RiMCP.Command.CommandReceipts", true).GetMethod("Once", Static);
        MethodInfo keyFor = mod.GetType("RiMCP.Command.RequestKey", true).GetMethod("For", Static);
        object context = FormatterServices.GetUninitializedObject(mod.GetType("RiMCP.Command.CommandContext", true));
        Map first = (Map)FormatterServices.GetUninitializedObject(typeof(Map));
        Map second = (Map)FormatterServices.GetUninitializedObject(typeof(Map));
        first.uniqueID = 1;
        second.uniqueID = 2;
        Func<string, string, Map, object[], object> key = (tool, id, map, arguments) => keyFor.Invoke(null, new object[] { tool, id, map, arguments });
        int runs = 0;
        // Runs a command through Once that would answer with outcome now, or fail when it is null.
        Func<object, string, Dictionary<string, object>> run = (requestKey, outcome) =>
        {
            Func<object> command = () =>
            {
                runs++;
                if (outcome == null)
                {
                    throw (Exception)Activator.CreateInstance(mod.GetType("RiMCP.Command.CommandException", true), 409, "Refused.");
                }
                return Activator.CreateInstance(resultType, outcome == "jobIssued", new Dictionary<string, object> { { "outcome", outcome } });
            };
            Delegate typed = Expression.Lambda(typeof(Func<>).MakeGenericType(resultType), Expression.Convert(Expression.Invoke(Expression.Constant(command)), resultType)).Compile();
            object response = once.Invoke(null, new[] { context, requestKey, typed });
            return Json.Deserialize<Dictionary<string, object>>((string)response.GetType().GetField("Body").GetValue(response));
        };
        Func<Dictionary<string, object>, string> outcomeOf = envelope => (string)Data(envelope)["outcome"];

        // The pawn was already moving there; then the player sent it elsewhere, so the order would
        // now issue a job. The retry, its arguments normalised, must answer as before instead.
        run(key("order_pawn", "move-1", first, new object[] { "Human1", "move", 10, " Crops " }), "alreadySatisfied");
        Dictionary<string, object> retry = run(key("order_pawn", "move-1", first, new object[] { "Human1", "move", 10, "Crops" }), "jobIssued");
        Check(runs == 1 && outcomeOf(retry) == "alreadySatisfied" && !(bool)retry["changed"], "a retry must return the first outcome without acting again");
        run(key("order_pawn", "attack-1", first, new object[] { "Human1", "attack" }), "rejected");
        Check(outcomeOf(run(key("order_pawn", "attack-1", first, new object[] { "Human1", "attack" }), "jobIssued")) == "rejected" && runs == 2, "a rejected outcome is kept too");
        Check(outcomeOf(run(key("place_blueprint", "move-1", first, new object[0]), "applied")) == "applied" && runs == 3, "receipts are per tool");

        // A request that failed changed nothing and keeps nothing, so trying it again runs it.
        ExpectCommandError(409, () => run(key("order_pawn", "tend-1", first, new object[] { "Human1", "tend" }), null));
        Check(outcomeOf(run(key("order_pawn", "tend-1", first, new object[] { "Human1", "tend" }), "jobIssued")) == "jobIssued" && runs == 5, "a failed request must not be kept");
        Check(key("order_pawn", null, first, new object[0]) == null, "no requestId means no key");
        run(null, "jobIssued");
        run(null, "jobIssued");
        Check(runs == 7, "without a requestId the command runs every time");

        int kept = (int)mod.GetType("RiMCP.Command.CommandReceipts", true).GetField("MaxReceipts", Static).GetValue(null);
        string described = (string)((Dictionary<string, object>)ToolProperties(Tool("order_pawn"))["requestId"])["description"];
        Check(described.Contains("last " + kept + " calls"), "the requestId description must say how many results are kept: " + described);

        ExpectCommandError(409, () => run(key("order_pawn", "move-1", first, new object[] { "Human1", "move", 11, "Crops" }), "jobIssued"));
        ExpectCommandError(409, () => run(key("order_pawn", "move-1", second, new object[] { "Human1", "move", 10, "Crops" }), "jobIssued"));
        Check(runs == 7, "a reused requestId is refused before the command runs");
    }

    // Constructing a category def loads its icon, which needs the game's content, so tests build
    // categories without running constructors.
    private static ThingCategoryDef Category(string name, params ThingDef[] defs)
    {
        ThingCategoryDef category = (ThingCategoryDef)FormatterServices.GetUninitializedObject(typeof(ThingCategoryDef));
        category.defName = name;
        category.childThingDefs = defs.ToList();
        category.childCategories = new List<ThingCategoryDef>();
        return category;
    }

    private static ThingDef PlainDef(string name)
    {
        ThingDef def = (ThingDef)FormatterServices.GetUninitializedObject(typeof(ThingDef));
        def.defName = name;
        def.virtualDefs = new List<ThingDef>();
        return def;
    }

    private static void ExpectCommandError(int status, Action action)
    {
        ExpectError("RiMCP.Command.CommandException", status, action);
    }

    private static void ExpectBridgeError(int status, Action action)
    {
        ExpectError("RiMCP.Bridge.BridgeException", status, action);
    }

    private static void ExpectError(string type, int status, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            if (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            Check(e.GetType().FullName == type, "expected a controlled " + type + ", got " + e.GetType().Name + ": " + e.Message);
            Check((int)e.GetType().GetField("StatusCode").GetValue(e) == status, "expected status " + status + ", got " + e.GetType().GetField("StatusCode").GetValue(e));
            return;
        }
        throw new Exception("expected status " + status + " but the call succeeded");
    }

    private static object Detail(string name) => Enum.Parse(mod.GetType("RiMCP.Read.ReadDetail", true), name);
    private static object Request(string path, string method = "GET", string body = null) =>
        Activator.CreateInstance(mod.GetType("RiMCP.Bridge.BridgeRequest", true), new object[] { method, new Uri("http://127.0.0.1" + path), body });
    private static object Route(string key = null, string value = null)
    {
        var values = new Dictionary<string, string>();
        if (key != null) values[key] = value;
        return Activator.CreateInstance(mod.GetType("RiMCP.Bridge.RouteMatch", true), new object[] { values });
    }
    private static Dictionary<string, object> Call(string service, string method, string path, string key = null, string value = null, string ns = "RiMCP.Read.")
    {
        object response = Invoke(ns + service, method, Request(path), Route(key, value));
        Check((int)response.GetType().GetField("StatusCode").GetValue(response) == 200, "endpoint did not return status 200");
        return Json.Deserialize<Dictionary<string, object>>((string)response.GetType().GetField("Body").GetValue(response));
    }
    private static object Invoke(string type, string method, params object[] args)
    {
        try { return mod.GetType(type, true).GetMethod(method, Static).Invoke(null, args); }
        catch (TargetInvocationException e) { throw e.InnerException ?? e; }
    }
    private static Dictionary<string, object> Data(Dictionary<string, object> envelope) => (Dictionary<string, object>)envelope["data"];
    private static ArrayList Rows(object value) => (ArrayList)value;
    private static void Check(bool condition, string reason)
    {
        if (!condition) throw new Exception(reason);
    }
    private static void Test(string name, Action test)
    {
        try
        {
            test();
            passed++;
            Console.WriteLine("PASS " + name);
        }
        catch (Exception e)
        {
            while (e is TargetInvocationException && e.InnerException != null) e = e.InnerException;
            failed++;
            Console.WriteLine("FAIL " + name + ": " + e.GetType().Name + ": " + e.Message);
            if (Environment.GetEnvironmentVariable("RIMCP_TRACE") != null) Console.WriteLine(e);
        }
    }
}

// A special filter that matches every thing, for storage tests.
public sealed class RegressionMatchAll : SpecialThingFilterWorker
{
    public override bool Matches(Thing t)
    {
        return true;
    }
}

// A special filter that refuses every thing of every kind it covers.
public sealed class RegressionAlwaysMatches : SpecialThingFilterWorker
{
    public override bool Matches(Thing t)
    {
        return true;
    }

    public override bool AlwaysMatches(ThingDef def)
    {
        return true;
    }
}

// A modded-style def subclass: its defs are stored in DefDatabase<WorkTypeDef>.
internal sealed class ProbeWorkTypeDef : WorkTypeDef
{
}
