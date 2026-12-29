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

// The dispatcher, advance runs, access, operations and setup.
internal static partial class Program
{
    private static void RuntimeTests()
    {
        Test("no route is shadowed: a literal path always wins over a {param} path with the same method", () =>
        {
            Type router = mod.GetType("RiMCP.Bridge.BridgeRouter", true);
            List<string> before = (List<string>)router.GetMethod("ShadowedInManifestOrder", Static).Invoke(null, null);
            Console.WriteLine("  shadowed in manifest order, before sorting: " + (before.Count == 0 ? "none" : string.Join("; ", before)));
            List<string> now = (List<string>)router.GetMethod("ShadowedNow", Static).Invoke(null, null);
            Check(now.Count == 0, "shadowed routes: " + string.Join("; ", now));
            Check(before.Any(each => each.StartsWith("form_caravan")), "the check finds the form_caravan case it was written for");
        });
        Test("dispatcher spreads a burst across frames within its time budget", CheckDispatcherBudget);
        Test("a request timed out while queued never runs, and one already started returns its reply", CheckDispatcherTimeouts);
        Test("receipts and ended dialogs of another game are dropped, so it is not kept in memory", CheckOtherGamesForgotten);
        Test("an include section a tool does not list is refused with the ones it has", CheckIncludeRefusals);
        Test("advance runs complete at the target and end on outside changes", () =>
        {
            object game = new object();
            object done = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast), null);
            Step(done, Observation(game, 150, TimeSpeed.Superfast));
            Check(Field<string>(done, "Status") == "running", "a run must keep going before its target");
            Step(done, Observation(game, 200, TimeSpeed.Superfast));
            Check(Field<string>(done, "Status") == "completed" && Field<int>(done, "EndTick") == 200, "a run must complete at its target tick");

            object paused = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast), null);
            Step(paused, Observation(game, 150, TimeSpeed.Paused));
            Check(Field<string>(paused, "Status") == "interrupted" && Field<string>(paused, "EndReason") == "paused", "an outside pause must interrupt the run");

            object reloaded = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast), null);
            Step(reloaded, Observation(new object(), 150, TimeSpeed.Superfast));
            Check(Field<string>(reloaded, "EndReason") == "gameUnloaded", "loading another game must interrupt the run");
        });
        Test("advance stop conditions fire on changes during the run, not on the starting state", () =>
        {
            object game = new object();
            object start = Observation(game, 100, TimeSpeed.Superfast, null,
                new[] { Colonist("A", bleeding: true), Colonist("B") }, new[] { Letter(1, "Old raid", true) });
            object run = AdvanceRun(game, start, null);
            Step(run, Observation(game, 110, TimeSpeed.Superfast, null,
                new[] { Colonist("A", bleeding: true), Colonist("B") }, new[] { Letter(1, "Old raid", true), Letter(2, "Trader", false) }));
            Check(Field<string>(run, "Status") == "running", "existing injuries, old letters, and unrequested conditions must not stop the run");
            Check(Events(run).Single() == "letter", "unrequested conditions must still be recorded");
            Step(run, Observation(game, 120, TimeSpeed.Superfast, null,
                new[] { Colonist("A", bleeding: true), Colonist("B", injuries: 1) }, new[] { Letter(1, "Old raid", true), Letter(2, "Trader", false) }));
            object stoppedBy = Field<object>(run, "StoppedBy");
            Check(Field<string>(run, "Status") == "stopped" && Field<string>(stoppedBy, "Kind") == "injured" && Field<string>(stoppedBy, "PawnId") == "B", "a new injury must stop the run");
        });
        Test("advance stops on mental breaks as the game makes them, not on any mental state", () =>
        {
            object game = new object();
            Func<string, string, string, object> pawn = (id, state, broke) =>
                New("ColonistState", "Id", id, "Name", id, "MentalState", state, "Break", broke);
            object run = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast, null, new[] { pawn("A", null, null), pawn("B", null, null) }), null);
            // A social fight or confusion is a mental state no break starts: recorded nowhere as a break.
            Step(run, Observation(game, 110, TimeSpeed.Superfast, null, new[] { pawn("A", "SocialFighting", null), pawn("B", null, null) }));
            Check(Field<string>(run, "Status") == "running" && !Events(run).Contains("mentalBreak"), "a social fight is not a mental break");
            // Catatonic is a hediff with no mental state, and still a break.
            Step(run, Observation(game, 120, TimeSpeed.Superfast, null, new[] { pawn("A", "SocialFighting", null), pawn("B", null, "Catatonic") }));
            object stoppedBy = Field<object>(run, "StoppedBy");
            Check(Field<string>(run, "Status") == "stopped" && Field<string>(stoppedBy, "Kind") == "mentalBreak" && Field<string>(stoppedBy, "Detail") == "Catatonic", "a catatonic breakdown stops the run");
            // The game's breaks are the mental states a MentalBreakDef starts.
            MentalStateDef berserk = new MentalStateDef { defName = "RegressionBerserk" };
            MentalStateDef fight = new MentalStateDef { defName = "RegressionSocialFight" };
            DefDatabase<MentalBreakDef>.Add(new MentalBreakDef { defName = "RegressionBerserkBreak", mentalState = berserk });
            Type breaks = mod.GetType("RiMCP.Read.MentalBreaks", true);
            Check((bool)breaks.GetMethod("IsBreakState", Static).Invoke(null, new object[] { berserk }) && !(bool)breaks.GetMethod("IsBreakState", Static).Invoke(null, new object[] { fight }), "a break's own mental state is a break; another is not");
        });
        Test("advance stops when stored food drops low during the run, not when it starts low", () =>
        {
            object game = new object();
            object lowAtStart = AdvanceRun(game, LowFood(Observation(game, 100, TimeSpeed.Superfast), "low"), null);
            Step(lowAtStart, LowFood(Observation(game, 110, TimeSpeed.Superfast), "low"));
            Check(Field<string>(lowAtStart, "Status") == "running", "food that was already low must not stop the run");

            object run = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast), null);
            Step(run, LowFood(Observation(game, 110, TimeSpeed.Superfast), "stored food is low"));
            object stoppedBy = Field<object>(run, "StoppedBy");
            Check(Field<string>(run, "Status") == "stopped" && Field<string>(stoppedBy, "Kind") == "lowFood" && Field<string>(stoppedBy, "Detail") == "stored food is low", "food dropping low must stop the run by default");
        });
        Test("advance retries are recognised across recent runs and need matching arguments", CheckAdvanceReceipts);
        Test("get_advance answers for the requested run, and a deferred reply stays bound to it", CheckAdvanceWaitBinding);
        Test("a waiting request returns when its run ends, with that run's result", CheckDeferredDispatch);
        Test("an observation failure ends the run and pauses, while an outside pause is left alone", CheckObserverFailure);
        Test("get_advance only defaults to a run from the loaded game", () =>
        {
            FieldInfo latest = mod.GetType("RiMCP.Command.AdvanceRunner", true).GetField("latest", Static);
            object game = new object();
            latest.SetValue(null, AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast)));
            try
            {
                Check(!Data(Call("TimeCommandService", "GetAdvance", "/v1/time/advance", null, null, "RiMCP.Command.")).ContainsKey("run"), "a run from another save must not be reported as current");
            }
            finally
            {
                latest.SetValue(null, null);
            }
        });
        Test("load ids change with every loaded game and guard commands", CheckLoadGuard);
        Test("every tool has an access group, and the groups match the plan", () =>
        {
            IEnumerable tools = (IEnumerable)mod.GetType("RiMCP.Shared.ToolManifest", true).GetProperty("McpTools", Static).GetValue(null);
            Dictionary<string, int> counts = tools.Cast<object>().GroupBy(tool => Field<string>(tool, "Group") ?? "(none)").ToDictionary(group => group.Key, group => group.Count());
            var expected = new Dictionary<string, int> { { "observe", 56 }, { "diagnostics", 4 }, { "time", 2 }, { "administration", 23 }, { "orders", 12 }, { "pawnControl", 7 }, { "decisions", 7 }, { "gameSettings", 1 }, { "gameSetup", 14 } };
            int count;
            Check(counts.Count == expected.Count && expected.All(pair => counts.TryGetValue(pair.Key, out count) && count == pair.Value),
                "group sizes: " + string.Join(", ", counts.Select(pair => pair.Key + "=" + pair.Value).ToArray()));
        });
        Test("presets choose groups, and settings saved before presets migrate", CheckAccessPresets);
        Test("operations run one at a time, a step per frame, and stop at a safe step when cancelled or revoked", CheckOperationRunner);
        Test("operation retries return the original operation or an expired answer, for the last 1,000 requests", CheckOperationRetries);
        Test("replacing a loaded colony needs a save or a discard, and commitment mode keeps the game's rules", CheckReplaceRefusal);
        Test("a save file passes only when written by the save, complete, and plain XML with its header", CheckSaveFileCheck);
        Test("the save log watch counts errors on the saving thread and sees its marker", CheckSaveLogWatch);
        Test("save headers give version, mods, and commitment mode, and mods match as the game checks", CheckSaveHeader);
        Test("while the game changes only operation status answers, and cancelling follows the target's group", CheckBusyRouterAndCancel);
        Test("starting sites are filtered on the tile's own facts, longest growing period first", CheckSiteFilters);
        Test("settlement distances bound the nearest counted settlement, and a maximum needs one", CheckSettlementDistance);
        Test("custom difficulty settings read and write as the panel's controls show them", CheckDifficultySettings);
        Test("setup commands need an open setup and its current revision", CheckSetupOutsideSetup);
        Test("only unattended setup lets agents answer the game, and only the question asked", CheckAnswerConfirmation);
        Test("ideoligion names follow the dialogs' rules, and precepts sort into the screen's sections", CheckIdeoligionRules);
        Test("disabled groups are refused, and the access endpoint stays reachable", CheckAccessEnforcement);
        Test("single tools turn on or off as exceptions to their group, and settle back into presets", CheckToolAccess);
        Test("a stop asked for during an operation's last native step is reported, not lost", CheckStopAtLastNativeStep);
        Test("the master switch stops every operation, and stopping one follows its own tool", CheckOperationStopsFollowAccess);
        Test("while the game is held for a replacement, changes wait, and retries pass the load guard", CheckHeldGameAndRetries);
        Test("turning off Time ends and pauses a running advance", CheckTimeRevocation);
    }

    private static void CheckDispatcherBudget()
    {
        // Three handlers that each take longer than a 4 ms frame budget: every frame must run
        // exactly one of them and record how long it held the main thread.
        Type dispatcherType = mod.GetType("RiMCP.Bridge.MainThreadDispatcher", true);
        Type responseType = mod.GetType("RiMCP.Bridge.BridgeResponse", true);
        Delegate slow = Expression.Lambda(typeof(Func<>).MakeGenericType(responseType), Expression.Block(
            Expression.Call(typeof(Thread).GetMethod("Sleep", new[] { typeof(int) }), Expression.Constant(10)),
            Expression.Call(responseType.GetMethod("Json", Static), Expression.Constant(200), Expression.Constant("{}")))).Compile();
        object dispatcher = Activator.CreateInstance(dispatcherType, true);
        Func<int> queued = () => (int)dispatcherType.GetProperty("QueuedCount").GetValue(dispatcher);
        Task<object>[] callers = Enumerable.Range(0, 3)
            .Select(_ => Task.Run(() => dispatcherType.GetMethod("Invoke").Invoke(dispatcher, new object[] { slow, 10000 })))
            .ToArray();
        for (int wait = 0; queued() < 3 && wait < 500; wait++) Thread.Sleep(10);
        Thread.Sleep(50);
        Check(queued() == 3, "expected three queued requests");
        for (int expected = 2; expected >= 0; expected--)
        {
            dispatcherType.GetMethod("ProcessQueued").Invoke(dispatcher, new object[] { 16, 4.0 });
            Check(queued() == expected, "each frame must stop after the budget is spent; " + queued() + " left, expected " + expected);
        }
        Check(Task.WaitAll(callers, 5000), "callers must complete");
        foreach (Task<object> caller in callers)
        {
            object ms = responseType.GetField("MainThreadMs").GetValue(caller.Result);
            Check(ms != null && (double)ms >= 9, "response must record main-thread time");
        }
    }

    private static void CheckDispatcherTimeouts()
    {
        Type dispatcherType = mod.GetType("RiMCP.Bridge.MainThreadDispatcher", true);
        Type responseType = mod.GetType("RiMCP.Bridge.BridgeResponse", true);
        Func<int, Delegate> handler = sleepMs => Expression.Lambda(typeof(Func<>).MakeGenericType(responseType),
            Expression.Convert(Expression.Call(typeof(Program).GetMethod("CountedRun", Static), Expression.Constant(sleepMs)), responseType)).Compile();
        object dispatcher = Activator.CreateInstance(dispatcherType, true);
        MethodInfo invoke = dispatcherType.GetMethod("Invoke");
        MethodInfo process = dispatcherType.GetMethod("ProcessQueued");
        Func<int> queued = () => (int)dispatcherType.GetProperty("QueuedCount").GetValue(dispatcher);
        dispatcherRuns = 0;

        object timedOut = invoke.Invoke(dispatcher, new object[] { handler(0), 50 });
        process.Invoke(dispatcher, new object[] { 16, 4.0 });
        Check(Field<int>(timedOut, "StatusCode") == 504 && Field<string>(timedOut, "Body").Contains("did not run") && dispatcherRuns == 0,
            "a request timed out in the queue must say it did not run, and never run: runs " + dispatcherRuns);

        Task<object> caller = Task.Run(() => invoke.Invoke(dispatcher, new object[] { handler(300), 50 }));
        for (int wait = 0; queued() < 1 && wait < 500; wait++) Thread.Sleep(5);
        process.Invoke(dispatcher, new object[] { 16, 4.0 });
        Check(caller.Wait(5000) && Field<int>(caller.Result, "StatusCode") == 200 && dispatcherRuns == 1,
            "a request started before its timeout must return its own reply: runs " + dispatcherRuns);
    }

    private static void CheckIncludeRefusals()
    {
        SetAccess("full", AllGroups());
        MethodInfo handle = mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static);
        Func<string, object> read = path => handle.Invoke(null, new[] { Request(path) });
        object unknown = read("/v1/pawns?include=skills,mood");
        Check(Field<int>(unknown, "StatusCode") == 400 && Field<string>(unknown, "Body").Contains("no include section mood") && Field<string>(unknown, "Body").Contains("thoughts"),
            "an unknown section is refused with the tool's sections: " + Field<string>(unknown, "Body"));
        object none = read("/v1/bills/Bill_1?include=skills");
        Check(Field<int>(none, "StatusCode") == 400 && Field<string>(none, "Body").Contains("get_bill takes no include"), "a tool without sections refuses any: " + Field<string>(none, "Body"));
        object known = read("/v1/pawns?include=Skills");
        Check(Field<int>(known, "StatusCode") != 400, "a listed section passes, in any case: " + Field<int>(known, "StatusCode"));
    }

    private static void CheckOtherGamesForgotten()
    {
        // The harness has no game loaded, so a null game is the current one.
        Type receiptsType = mod.GetType("RiMCP.Command.CommandReceipts", true);
        IList receipts = (IList)receiptsType.GetField("receipts", Static).GetValue(null);
        Type receiptType = receiptsType.GetNestedType("Receipt", BindingFlags.NonPublic);
        Func<object, object> receipt = game =>
        {
            object made = Activator.CreateInstance(receiptType, true);
            receiptType.GetField("Game").SetValue(made, game);
            return made;
        };
        receipts.Clear();
        receipts.Add(receipt(new object()));
        receipts.Add(receipt(null));
        receiptsType.GetMethod("ForgetOtherGames", Static).Invoke(null, null);
        Check(receipts.Count == 1 && receiptType.GetField("Game").GetValue(receipts[0]) == null, "only the loaded game's receipts must be kept: " + receipts.Count);
        receipts.Clear();

        Type interactionsType = mod.GetType("RiMCP.Command.Interactions", true);
        Type interactionType = mod.GetType("RiMCP.Command.Interaction", true);
        IList kept = (IList)interactionsType.GetField("kept", Static).GetValue(null);
        Func<object, string, object> interaction = (game, state) =>
        {
            object made = Activator.CreateInstance(interactionType, true);
            interactionType.GetField("Game").SetValue(made, game);
            interactionType.GetField("State").SetValue(made, state);
            return made;
        };
        kept.Clear();
        kept.Add(interaction(new object(), "ended"));
        kept.Add(interaction(new object(), "open"));
        kept.Add(interaction(null, "answered"));
        interactionsType.GetMethod("ForgetOtherGames", Static).Invoke(null, null);
        Check(kept.Count == 2, "an ended dialog of another game must be dropped, and one still open kept until it is ended: " + kept.Count);
        kept.Clear();
    }

    private static void CheckAdvanceReceipts()
    {
        // FindReceipt is what advance_time consults before starting a run.
        Type runType = mod.GetType("RiMCP.Command.AdvanceRun", true);
        MethodInfo find = mod.GetType("RiMCP.Command.AdvanceRunner", true).GetMethod("FindReceipt");
        string[] stopOn = (string[])runType.GetField("DefaultStopOn").GetValue(null);
        object game = new object();
        object first = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast), requestId: "first", id: 1);
        object second = AdvanceRun(game, Observation(game, 200, TimeSpeed.Superfast), requestId: "second", id: 2);
        Array runs = Array.CreateInstance(runType, 2);
        runs.SetValue(first, 0);
        runs.SetValue(second, 1);
        Func<object, string, float, object> receipt = (forGame, requestId, hours) =>
            find.Invoke(null, new object[] { runs, forGame, requestId, hours, TimeSpeed.Superfast, stopOn });

        Check(receipt(game, "first", 1f) == first, "a retry must find a run that is no longer the latest");
        Check(receipt(game, "third", 1f) == null && receipt(game, null, 1f) == null, "new or missing ids must start a run");
        Check(receipt(new object(), "first", 1f) == null, "runs from another loaded game must not match");
        ExpectCommandError(409, () => receipt(game, "first", 2f));
    }

    private static void CheckAdvanceWaitBinding()
    {
        // Two runs where the requested one is not the latest. Runs belong to the loaded game, which
        // is null in this harness.
        Type runner = mod.GetType("RiMCP.Command.AdvanceRunner", true);
        IList history = (IList)runner.GetField("history", Static).GetValue(null);
        FieldInfo latest = runner.GetField("latest", Static);
        object first = AdvanceRun(null, Observation(null, 100, TimeSpeed.Superfast), id: 1);
        object second = AdvanceRun(null, Observation(null, 200, TimeSpeed.Superfast), id: 2);
        history.Add(first);
        history.Add(second);
        latest.SetValue(null, second);
        Func<object, int> runId = response => (int)((Dictionary<string, object>)Data(Json.Deserialize<Dictionary<string, object>>(
            (string)response.GetType().GetField("Body").GetValue(response)))["run"])["id"];
        try
        {
            object response = Invoke("RiMCP.Command.TimeCommandService", "GetAdvance", Request("/v1/time/advance?runId=1&waitSeconds=5"), Route());
            Check(runId(response) == 1, "runId must select that run, not the latest");
            object deferred = response.GetType().GetField("Deferred").GetValue(response);
            Check(deferred != null, "waiting on a running run must defer the reply");
            Check(runId(((Delegate)deferred.GetType().GetField("Reply").GetValue(deferred)).DynamicInvoke()) == 1, "the deferred reply must describe the same run");
            object unknown = Invoke("RiMCP.Command.TimeCommandService", "GetAdvance", Request("/v1/time/advance?runId=9"), Route());
            Check((int)unknown.GetType().GetField("StatusCode").GetValue(unknown) == 404, "an unknown run must be reported");
        }
        finally
        {
            history.Clear();
            latest.SetValue(null, null);
        }
    }

    private static void CheckDeferredDispatch()
    {
        // The whole bridge path: the request waits off the main thread, returns as soon as its run
        // ends, and the reply is built for that run. The test thread plays the main thread.
        Type runner = mod.GetType("RiMCP.Command.AdvanceRunner", true);
        Type bridge = mod.GetType("RiMCP.Bridge.BridgeRuntime", true);
        IList history = (IList)runner.GetField("history", Static).GetValue(null);
        FieldInfo latest = runner.GetField("latest", Static);
        object first = AdvanceRun(null, Observation(null, 100, TimeSpeed.Superfast), id: 1);
        object second = AdvanceRun(null, Observation(null, 200, TimeSpeed.Superfast), id: 2);
        history.Add(first);
        history.Add(second);
        latest.SetValue(null, second);
        try
        {
            System.Diagnostics.Stopwatch elapsed = System.Diagnostics.Stopwatch.StartNew();
            Task<object> call = Task.Run(() => bridge.GetMethod("Dispatch", Static).Invoke(null, new[] { Request("/v1/time/advance?runId=1&waitSeconds=10") }));
            MethodInfo pump = bridge.GetMethod("ProcessMainThreadQueue", Static);
            bool ended = false;
            while (!call.IsCompleted && elapsed.Elapsed.TotalSeconds < 8)
            {
                pump.Invoke(null, null);
                if (!ended && elapsed.Elapsed.TotalMilliseconds > 300)
                {
                    Field<System.Threading.ManualResetEventSlim>(first, "Ended").Set();
                    ended = true;
                }
                Thread.Sleep(5);
            }
            Check(call.IsCompleted && elapsed.Elapsed.TotalSeconds < 3, "the wait must end when its run ends, not at the timeout");
            object response = call.Result;
            string body = (string)response.GetType().GetField("Body").GetValue(response);
            Check((int)((Dictionary<string, object>)Data(Json.Deserialize<Dictionary<string, object>>(body))["run"])["id"] == 1, "the reply must describe the awaited run: " + body);
        }
        finally
        {
            history.Clear();
            latest.SetValue(null, null);
        }
    }

    private static void CheckObserverFailure()
    {
        Type runner = mod.GetType("RiMCP.Command.AdvanceRunner", true);
        Type observationType = mod.GetType("RiMCP.Command.AdvanceObservation", true);
        FieldInfo observer = runner.GetField("Observer", Static);
        FieldInfo latest = runner.GetField("latest", Static);
        object original = observer.GetValue(null);
        object run = AdvanceRun(null, Observation(null, 100, TimeSpeed.Superfast));
        observer.SetValue(null, Expression.Lambda(typeof(Func<>).MakeGenericType(observationType),
            Expression.Throw(Expression.New(typeof(InvalidOperationException).GetConstructor(new[] { typeof(string) }), Expression.Constant("probe")), observationType)).Compile());
        latest.SetValue(null, run);
        try
        {
            runner.GetMethod("Update", Static).Invoke(null, null);
            Check(Field<string>(run, "Status") == "interrupted" && Field<string>(run, "EndReason").StartsWith("error: InvalidOperationException: probe"), "a failed observation must end the run with the error");
            Check((bool)run.GetType().GetProperty("PausesGameAtEnd").GetValue(run), "a failed run must pause the game it was running");
            Check(Field<System.Threading.ManualResetEventSlim>(run, "Ended").IsSet, "waiting requests must be released");
        }
        finally
        {
            observer.SetValue(null, original);
            latest.SetValue(null, null);
        }

        object game = new object();
        object paused = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast));
        Step(paused, Observation(game, 150, TimeSpeed.Paused));
        Check(!(bool)paused.GetType().GetProperty("PausesGameAtEnd").GetValue(paused), "a pause by someone else must not trigger another pause");
    }

    private static void CheckLoadGuard()
    {
        Type context = mod.GetType("RiMCP.Bridge.GameContext", true);
        Func<string> loadId = () => (string)context.GetProperty("LoadId", Static).GetValue(null);
        MethodInfo handle = mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static);
        Func<string, object> put = body => handle.Invoke(null, new[] { Request("/v1/time/speed", "PUT", body) });
        Func<object, string> bodyOf = response => (string)response.GetType().GetField("Body").GetValue(response);
        try
        {
            Check(loadId() == null, "no game means no load id");
            Current.Game = (Game)FormatterServices.GetUninitializedObject(typeof(Game));
            string first = loadId();
            Check(first != null && loadId() == first, "a load id must stay the same while the game stays loaded");
            Current.Game = (Game)FormatterServices.GetUninitializedObject(typeof(Game));
            string second = loadId();
            Check(second != null && second != first, "another load must get a new id");

            object stale = put("{\"speed\":\"Paused\",\"expectedLoadId\":\"" + first + "\"}");
            Check((int)stale.GetType().GetField("StatusCode").GetValue(stale) == 409 && bodyOf(stale).Contains("Another save was loaded"), "a command planned for an earlier load must be refused: " + bodyOf(stale));
            // The matching id passes the guard and reaches the handler, which needs a playing game.
            Check(!bodyOf(put("{\"speed\":\"Paused\",\"expectedLoadId\":\"" + second + "\"}")).Contains("Another save was loaded"), "the current load id must pass the guard");
            Check(!bodyOf(put("{\"speed\":\"Paused\"}")).Contains("Another save was loaded"), "the guard is optional");
        }
        finally
        {
            Current.Game = null;
        }
    }

    private static void CheckOperationRunner()
    {
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        try
        {
            List<string> log = new List<string>();
            object first = StartOperation("save_game", "gameSetup", null, null, _ => TwoSteps(log));
            Check(OperationState(first) == "queued" && log.Count == 0, "starting queues the operation; its steps run on later frames");
            ExpectCommandError(409, () => StartOperation("load_game", "gameSetup", null, null, _ => Finish()));
            RunnerUpdate();
            Check(OperationState(first) == "running" && Field<string>(first, "Step") == "a", "each frame runs one step");
            RunnerUpdate();
            RunnerUpdate();
            Check(OperationState(first) == "succeeded" && log.SequenceEqual(new[] { "a", "b" }) && (bool)first.GetType().GetProperty("Done").GetValue(first), "the operation succeeds after its last step");

            // A step can end the operation with another outcome.
            Type ended = mod.GetType("RiMCP.Command.OperationEnded", true);
            object failing = StartOperation("save_game", "gameSetup", null, null, _ => Throws((Exception)Activator.CreateInstance(ended, "unverified", "log hidden")));
            RunnerUpdate();
            Check(OperationState(failing) == "unverified" && Field<string>(failing, "Message") == "log hidden", "a step's OperationEnded sets the outcome");

            // Cancelled before it starts, it never runs; cancelling a finished one changes nothing.
            log.Clear();
            object queued = StartOperation("save_game", "gameSetup", null, null, _ => TwoSteps(log));
            MethodInfo cancel = Runner().GetMethod("Cancel", Static);
            Check((bool)cancel.Invoke(null, new object[] { queued, "stop" }) && OperationState(queued) == "cancelled" && log.Count == 0, "a queued operation cancels at once");
            Check(!(bool)cancel.Invoke(null, new object[] { first, "stop" }), "cancelling a finished operation reports that it had finished");

            // A native step cannot be interrupted: cancellation waits for it, then stops before the next.
            log.Clear();
            object native = StartOperation("leave_game", "gameSetup", null, null, operation => NativeThenMore(operation, log));
            RunnerUpdate();
            Check(Field<bool>(native, "InNativeStep"), "the operation is in its native step");
            cancel.Invoke(null, new object[] { native, "stop" });
            RunnerUpdate();
            Check(OperationState(native) == "running" && log.Contains("native done"), "the native step finishes despite the cancellation");
            RunnerUpdate();
            Check(OperationState(native) == "cancelled" && !log.Contains("after"), "the operation stops at the next step boundary");

            // Revocation affects only its group; a queued operation never starts.
            object observe = StartOperation("find_starting_sites", "observe", null, null, _ => TwoSteps(new List<string>()));
            MethodInfo revoke = Runner().GetMethod("Revoke", Static);
            revoke.Invoke(null, new object[] { "gameSetup", "access off" });
            Check(OperationState(observe) == "queued", "revoking Game setup leaves other groups' operations alone");
            revoke.Invoke(null, new object[] { "observe", "access off" });
            Check(OperationState(observe) == "revoked" && Field<string>(observe, "Message") == "access off", "a queued operation of the revoked group never starts");

            // Only finished operations are evicted, oldest first, past the limit.
            Runner().GetMethod("Reset", Static).Invoke(null, null);
            int max = (int)Runner().GetField("MaxCompleted", Static).GetValue(null);
            List<string> ids = new List<string>();
            for (int i = 0; i < max + 8; i++)
            {
                object operation = StartOperation("save_game", "gameSetup", null, null, _ => Finish());
                ids.Add(OperationId(operation));
                RunnerUpdate();
            }
            Check(ids.Take(8).All(id => OperationById(id) == null) && ids.Skip(8).All(id => OperationById(id) != null), "the last " + max + " finished operations are kept");
        }
        finally
        {
            Runner().GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckStopAtLastNativeStep()
    {
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        try
        {
            bool released = false;
            object leaving = StartOperation("leave_game", "gameSetup", null, null, operation => NativeLast(operation, () => released));
            RunnerUpdate();
            Runner().GetMethod("Cancel", Static).Invoke(null, new object[] { leaving, "Cancelled with cancel_operation." });
            Check(OperationState(leaving) == "running", "a native step finishes before a cancellation");
            released = true;
            RunnerUpdate();
            Check(OperationState(leaving) == "cancelled" && Field<string>(leaving, "Message").Contains("already finished"), "a cancellation waiting on the last native step is reported, with what stands: " + OperationState(leaving) + ", " + Field<string>(leaving, "Message"));

            bool loaded = false;
            object loading = StartOperation("load_game", "gameSetup", null, null, operation => NativeLast(operation, () => loaded));
            RunnerUpdate();
            Runner().GetMethod("Revoke", Static).Invoke(null, new object[] { "gameSetup", "Game setup access was turned off." });
            loaded = true;
            RunnerUpdate();
            Check(OperationState(loading) == "revoked" && Field<string>(loading, "Message").Contains("already finished"), "a revocation waiting on the last native step is reported too: " + OperationState(loading));
        }
        finally
        {
            Runner().GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckOperationStopsFollowAccess()
    {
        Type runtime = mod.GetType("RiMCP.Bridge.BridgeRuntime", true);
        MethodInfo handle = mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static);
        Func<object, int> status = response => (int)response.GetType().GetField("StatusCode").GetValue(response);
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        try
        {
            SetAccess("full", AllGroups());
            List<string> log = new List<string>();
            object search = StartOperation("find_starting_sites", "observe", null, null, _ => TwoSteps(log));
            runtime.GetMethod("Disable", Static).Invoke(null, null);
            Check(OperationState(search) == "revoked" && log.Count == 0, "turning agents off stops an Observe operation too, before it runs");
            SetAccess("full", AllGroups());

            MethodInfo apply = runtime.GetMethod("ApplyAccess", Static, null, new[] { typeof(string), typeof(IEnumerable<string>), typeof(IEnumerable<string>), typeof(IEnumerable<string>) }, null);
            apply.Invoke(null, new object[] { "custom", AllGroups().Where(group => group != "gameSetup").ToArray(), new[] { "save_game" }, new string[0] });
            object saving = StartOperation("save_game", "gameSetup", null, null, _ => TwoSteps(log));
            object stopped = handle.Invoke(null, new[] { Request("/v1/operations/" + OperationId(saving) + "/cancel", "POST", "{}") });
            Check(status(stopped) == 200 && OperationState(saving) == "cancelled", "a tool turned on by itself can be stopped, though its group is off");
            object loading = StartOperation("load_game", "gameSetup", null, null, _ => TwoSteps(log));
            object refused = handle.Invoke(null, new[] { Request("/v1/operations/" + OperationId(loading) + "/cancel", "POST", "{}") });
            Check(status(refused) == 403, "stopping a tool that is off is refused");
        }
        finally
        {
            Runner().GetMethod("Reset", Static).Invoke(null, null);
            SetAccess("full", AllGroups());
        }
    }

    private static void CheckHeldGameAndRetries()
    {
        MethodInfo handle = mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static);
        Func<object, int> status = response => (int)response.GetType().GetField("StatusCode").GetValue(response);
        Func<object, string> body = response => (string)response.GetType().GetField("Body").GetValue(response);
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        try
        {
            SetAccess("full", AllGroups());
            bool released = false;
            object holding = StartOperation("load_game", "gameSetup", "held-1", "fp", operation => HoldUntil(operation, () => released));
            RunnerUpdate();
            object change = handle.Invoke(null, new[] { Request("/v1/time/speed", "PUT", "{\"speed\":\"Normal\"}") });
            Check(status(change) == 409 && body(change).Contains("held unchanged"), "changes wait while the game is held for a replacement: " + body(change));
            Check(status(handle.Invoke(null, new[] { Request("/v1/research", "GET", null) })) == 200, "reads still answer");
            object stop = handle.Invoke(null, new[] { Request("/v1/operations/" + OperationId(holding) + "/cancel", "POST", "{}") });
            object again = handle.Invoke(null, new[] { Request("/v1/session/load", "POST", "{\"name\":\"x\",\"requestId\":\"held-1\"}") });
            Check(!body(again).Contains("held unchanged"), "a retry of the holding operation is not refused by the hold: " + body(again));
            Check(status(stop) == 200, "the held operation can still be stopped");
            released = true;
            RunnerUpdate();

            // The operation is recorded for its requestId; a retry naming the earlier load gets past
            // the load guard to the operation registry.
            object retry = handle.Invoke(null, new[] { Request("/v1/session/load", "POST", "{\"name\":\"x\",\"expectedLoadId\":\"an-earlier-load\",\"requestId\":\"held-1\"}") });
            Check(!body(retry).Contains("expected load"), "a retry is not refused by the load guard: " + body(retry));
            object fresh = handle.Invoke(null, new[] { Request("/v1/session/load", "POST", "{\"name\":\"x\",\"expectedLoadId\":\"an-earlier-load\",\"requestId\":\"new-1\"}") });
            Check(status(fresh) == 409 && body(fresh).Contains("expected load"), "a new request naming an earlier load still is");
        }
        finally
        {
            Runner().GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckOperationRetries()
    {
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        MethodInfo recall = Runner().GetMethod("Recall", Static);
        Func<string, string, string, object[]> remember = (tool, requestId, fingerprint) =>
        {
            object[] args = { tool, requestId, fingerprint, null };
            try { return new[] { recall.Invoke(null, args), args[3] }; }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
        };
        try
        {
            object op = StartOperation("load_game", "gameSetup", "r1", "fp1", _ => Finish());
            object[] again = remember("load_game", "r1", "fp1");
            Check(again[0] != null && ReferenceEquals(again[1], op), "a repeated requestId recalls its operation");
            ExpectCommandError(409, () => remember("load_game", "r1", "fp2"));
            ExpectCommandError(409, () => remember("save_game", "r1", "fp1"));
            Check(remember("load_game", "r2", "fp1")[0] == null, "a new requestId is not recalled");
            RunnerUpdate();

            // Once the detailed record is evicted, the compact record still answers, without the operation.
            int max = (int)Runner().GetField("MaxCompleted", Static).GetValue(null);
            for (int i = 0; i < max; i++)
            {
                StartOperation("save_game", "gameSetup", "churn" + i, "fp", _ => Finish());
                RunnerUpdate();
            }
            object[] expired = remember("load_game", "r1", "fp1");
            Check(expired[0] != null && expired[1] == null && Field<string>(expired[0], "Outcome").StartsWith("succeeded"), "an evicted operation's requestId gets its outcome, not a new run");

            // Past the request records' limit, the oldest request is no longer recognised.
            int records = (int)Runner().GetField("MaxRequestRecords", Static).GetValue(null);
            for (int i = max; i < records; i++)
            {
                StartOperation("save_game", "gameSetup", "churn" + i, "fp", _ => Finish());
                RunnerUpdate();
            }
            Check(remember("load_game", "r1", "fp1")[0] == null && remember("save_game", "churn" + (records - 1), "fp")[0] != null, "the last " + records + " requests are recognised, and no more");
        }
        finally
        {
            Runner().GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckSiteFilters()
    {
        Type criteriaType = mod.GetType("RiMCP.Command.SiteCriteria", true);
        Type factsType = mod.GetType("RiMCP.Command.SiteFacts", true);
        Type search = mod.GetType("RiMCP.Command.SiteSearch", true);
        Func<object, string, object, object> set = (target, name, value) => { target.GetType().GetField(name).SetValue(target, value); return target; };
        Func<object> criteria = () => Activator.CreateInstance(criteriaType, true);
        Func<object> tile = () =>
        {
            object facts = Activator.CreateInstance(factsType, true);
            set(facts, "Biome", "TemperateForest");
            set(facts, "Hilliness", "SmallHills");
            set(facts, "Temperature", 14f);
            set(facts, "Rainfall", 1200f);
            set(facts, "River", true);
            return facts;
        };
        Func<object, object, bool> passes = (c, f) => (bool)search.GetMethod("PassesCheap", Static).Invoke(null, new[] { c, f });
        Func<object, float, int, double> score = (c, temperature, days) => (double)search.GetMethod("Score", Static).Invoke(null, new object[] { c, temperature, days });

        Check(passes(criteria(), tile()), "no filters accept any land tile");
        Check(!passes(criteria(), set(tile(), "WaterCovered", true)), "water is never a starting site");
        Check(passes(set(criteria(), "Biomes", new HashSet<string> { "TemperateForest", "BorealForest" }), tile()), "a listed biome passes");
        Check(!passes(set(criteria(), "Biomes", new HashSet<string> { "Desert" }), tile()), "an unlisted biome fails");
        Check(!passes(set(criteria(), "Hilliness", new HashSet<string> { "Flat" }), tile()), "hilliness filters");
        Check(passes(set(set(criteria(), "MinTemperature", (float?)14f), "MaxTemperature", (float?)14f), tile()), "temperature bounds include their ends");
        Check(!passes(set(criteria(), "MinTemperature", (float?)15f), tile()) && !passes(set(criteria(), "MaxRainfall", (float?)1000f), tile()), "temperature and rainfall bounds filter");
        Check(passes(set(criteria(), "River", (bool?)true), tile()) && !passes(set(criteria(), "River", (bool?)false), tile()) && !passes(set(criteria(), "Road", (bool?)true), tile()), "river and road can be wanted or refused");

        object any = criteria();
        Check(score(any, 30f, 60) > score(any, 20f, 55), "a longer growing period comes first");
        Check(score(any, 20f, 40) > score(any, 5f, 40), "with no temperature asked for, nearer 20 C comes first");
        object mild = set(set(criteria(), "MinTemperature", (float?)10f), "MaxTemperature", (float?)20f);
        Check(score(mild, 15f, 40) > score(mild, 19f, 40), "otherwise nearer the middle of the range asked for");
    }

    private static void CheckSettlementDistance()
    {
        Type criteriaType = mod.GetType("RiMCP.Command.SiteCriteria", true);
        MethodInfo passes = mod.GetType("RiMCP.Command.SiteSearch", true).GetMethod("PassesDistance", Static);
        Func<float?, float?, float?, bool> check = (min, max, nearest) =>
        {
            object criteria = Activator.CreateInstance(criteriaType, true);
            criteriaType.GetField("MinSettlementDistance").SetValue(criteria, min);
            criteriaType.GetField("MaxSettlementDistance").SetValue(criteria, max);
            return (bool)passes.Invoke(null, new object[] { criteria, nearest });
        };
        Check(check(null, null, null) && check(null, null, 3f), "no bounds accept any tile");
        Check(check(null, 10f, 10f) && !check(null, 10f, 10.5f), "the maximum includes its end");
        Check(!check(null, 10f, null), "a maximum needs a counted settlement within it");
        Check(check(5f, null, 5f) && !check(5f, null, 4.9f), "the minimum includes its end");
        Check(check(5f, null, null), "with no counted settlement, nothing is too near");
    }

    private static void CheckDifficultySettings()
    {
        Type settings = mod.GetType("RiMCP.Command.DifficultySettings", true);
        IList all = (IList)settings.GetProperty("All", Static).GetValue(null, null);
        Func<string, object> named = name => settings.GetMethod("Named", Static).Invoke(null, new object[] { name });
        Check(all.Count > 40 && named("threatScale") != null && named("THREATSCALE") != null && named("noSuchSetting") == null, "the panel's settings are listed and found by name");
        Func<object, string, Delegate> member = (setting, field) => (Delegate)setting.GetType().GetField(field).GetValue(setting);
        Action<string, Difficulty, float> write = (name, values, value) => member(named(name), "Write").DynamicInvoke(values, value);
        Func<string, Difficulty, float> read = (name, values) => (float)member(named(name), "Read").DynamicInvoke(values);
        Action<string, Difficulty, bool> toggle = (name, values, shown) => member(named(name), "WriteToggle").DynamicInvoke(values, shown);

        Difficulty difficulty = new Difficulty();
        write("threatScale", difficulty, 1.234f);
        Check(Math.Abs(difficulty.threatScale - 1.23f) < 0.0001f, "sliders round to their steps");
        write("colonistMoodOffset", difficulty, 5.6f);
        Check(difficulty.colonistMoodOffset == 6f, "whole-number sliders round to whole numbers");
        write("diseaseIntervalFactor", difficulty, 2f);
        Check(Math.Abs(difficulty.diseaseIntervalFactor - 0.5f) < 0.0001f && Math.Abs(read("diseaseIntervalFactor", difficulty) - 2f) < 0.0001f, "the disease slider shows the reciprocal of the stored interval, as the panel does");
        write("fixedWealthTimeFactor", difficulty, 6f);
        Check(Math.Abs(difficulty.fixedWealthTimeFactor - 2f) < 0.0001f && read("fixedWealthTimeFactor", difficulty) == 6f, "fixed wealth time is shown in twelfths");
        difficulty.peacefulTemples = false;
        toggle("peacefulTemples", difficulty, false);
        Check(difficulty.peacefulTemples, "an inverted checkbox stores the opposite of what it shows");
        Difficulty copy = (Difficulty)settings.GetMethod("Copy", Static).Invoke(null, new object[] { difficulty });
        write("threatScale", copy, 3f);
        Check(Math.Abs(difficulty.threatScale - 1.23f) < 0.0001f && copy.threatScale == 3f, "a request is checked on a copy, so a refusal leaves the screen's values alone");
    }

    private static void CheckSetupOutsideSetup()
    {
        Dictionary<string, object> state = Data(Call("SetupCommandService", "GetSetup", "/v1/setup", ns: "RiMCP.Command."));
        Check(!(bool)state["active"] && (string)state["mode"] == "visible", "at the main menu nothing is set up, and setup is visible unless the player chose otherwise");
        int revision = (int)state["revision"];
        ExpectCommandError(400, () => SetupCall("SetupBack", "/v1/setup/back", "{}"));
        ExpectCommandError(409, () => SetupCall("SetupBack", "/v1/setup/back", "{\"expectedRevision\":" + (revision + 5) + "}"));
        ExpectCommandError(409, () => SetupCall("SetupBack", "/v1/setup/back", "{\"expectedRevision\":" + revision + "}"));
        ExpectCommandError(409, () => SetupCall("SetStoryteller", "/v1/setup/storyteller", "{\"storyteller\":\"Cassandra\",\"difficulty\":\"Rough\",\"commitmentMode\":false,\"expectedRevision\":" + revision + "}"));
        ExpectCommandError(409, () => SetupCall("SetIdeoligion", "/v1/setup/ideoligion", "{\"mode\":\"classic\",\"expectedRevision\":" + revision + "}"));
        Check((int)Data(Call("SetupCommandService", "GetSetup", "/v1/setup", ns: "RiMCP.Command."))["revision"] == revision, "refused commands change nothing");
    }

    private static void CheckIdeoligionRules()
    {
        Type editor = mod.GetType("RiMCP.Command.IdeoEditor", true);
        Func<string, int, bool> valid = (text, max) => (bool)editor.GetMethod("ValidSymbol", Static).Invoke(null, new object[] { text, max });
        Check(valid("Rimmcp Testgrove", 40) && valid("Tree-folk's Way", 40) && valid("Árbol 2", 40), "letters (of any script), digits, spaces, apostrophes and hyphens are allowed");
        Check(!valid("Bad/Name", 40) && !valid("Semi;colon", 40) && !valid(null, 40), "other characters are refused, as the dialogs' text fields refuse them");
        Check(valid(new string('a', 40), 40) && !valid(new string('a', 41), 40) && !valid(new string('a', 33), 32), "names are limited to the dialogs' lengths");
        Func<Type, string> section = type => (string)editor.GetMethod("SectionOf", Static).Invoke(null, new object[] { new PreceptDef { defName = "Regression" + type.Name, preceptClass = type } });
        Check(section(typeof(Precept)) == "precepts" && section(typeof(Precept_Ritual)) == "rituals" && section(typeof(Precept_RoleMulti)) == "roles"
            && section(typeof(Precept_Building)) == "buildings" && section(typeof(Precept_RitualSeat)) == "buildings" && section(typeof(Precept_Relic)) == "relics"
            && section(typeof(Precept_Weapon)) == "weapons" && section(typeof(Precept_Animal)) == "animals" && section(typeof(Precept_Apparel)) == "apparel",
            "each precept class sorts into the section whose Add button offers it");
        Check(section(typeof(Precept_ThingStyle)) == null, "precepts the screen does not list under a section are left out");
    }

    private static void CheckAnswerConfirmation()
    {
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        Type runtime = mod.GetType("RiMCP.Bridge.BridgeRuntime", true);
        object settings = Activator.CreateInstance(mod.GetType("RiMCP.Settings.RiMCPSettings", true));
        const BindingFlags Any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        try
        {
            List<string> log = new List<string>();
            object operation = StartOperation("choose_starting_site", "gameSetup", null, null, _ => TwoSteps(log));
            string id = OperationId(operation);
            Func<string, bool, object> answer = (confirmation, accept) => Invoke("RiMCP.Command.SetupCommandService", "AnswerConfirmation",
                Request("/v1/operations/" + id + "/answer", "POST", "{\"confirmationId\":\"" + confirmation + "\",\"accept\":" + (accept ? "true" : "false") + "}"), Route("operationId", id));
            bool? answered = null;
            operation.GetType().GetField("ConfirmationId", Any).SetValue(operation, "confirm-1");
            operation.GetType().GetField("Answer", Any).SetValue(operation, (Func<bool, string>)(accept => { answered = accept; return null; }));

            ExpectCommandError(404, () => Invoke("RiMCP.Command.SetupCommandService", "AnswerConfirmation", Request("/v1/operations/op-none/answer", "POST", "{}"), Route("operationId", "op-none")));
            ExpectCommandError(409, () => answer("confirm-1", true));
            Check(answered == null, "in visible setup the player answers, so an agent's answer does nothing");

            settings.GetType().GetField("UnattendedSetup").SetValue(settings, true);
            runtime.GetMethod("Configure", Static).Invoke(null, new[] { settings });
            ExpectCommandError(409, () => answer("confirm-2", true));
            Check(answered == null, "an answer to another question does nothing");
            Runner().GetMethod("Update", Static).Invoke(null, null);
            Runner().GetMethod("Cancel", Static).Invoke(null, new object[] { operation, "Cancelled with cancel_operation." });
            operation.GetType().GetField("ConfirmationId", Any).SetValue(operation, "confirm-1");
            ExpectCommandError(409, () => answer("confirm-1", true));
            Check(answered == null, "an answer sent after a cancel, before the operation's next step, does nothing");
            operation.GetType().GetField("CancelRequested", Any).SetValue(operation, null);
            answer("confirm-1", false);
            Check(answered == false, "in unattended setup the answer reaches the question asked");
            Check(OperationState(operation) == "running", "an answered operation goes on");
            ExpectCommandError(409, () => answer("confirm-1", true));
            Check(answered == false, "a question is answered once, so a repeat cannot press the button again");
        }
        finally
        {
            runtime.GetMethod("Configure", Static).Invoke(null, new object[] { null });
            Runner().GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckReplaceRefusal()
    {
        MethodInfo refusal = mod.GetType("RiMCP.Command.SessionCommandService", true).GetMethod("ReplaceRefusal", Static);
        Func<bool, bool, bool, string, string, string> why = (colony, commitment, discard, saveFirst, action) => (string)refusal.Invoke(null, new object[] { colony, commitment, discard, saveFirst, action });
        Check(why(false, false, false, null, "load") == null, "nothing to replace at the main menu");
        Check((why(true, false, false, null, "leave") ?? "").Contains("saveFirst"), "a loaded colony needs saveFirst or discardUnsaved, even with no detectable changes");
        Check(why(true, false, true, null, "leave") == null && why(true, false, false, "Backup", "load") == null, "either choice is enough");
        Check((why(true, false, true, "Backup", "load") ?? "").Contains("not both"), "both at once is refused");
        Check(why(true, true, false, null, "leave") == null, "commitment mode leaves, saving to its own slot");
        Check(why(true, true, true, null, "leave") != null && why(true, true, false, "Other", "leave") != null, "commitment mode takes neither discardUnsaved nor saveFirst");
        Check((why(true, true, false, null, "load") ?? "").Contains("commitment"), "commitment mode refuses loading another save, as in game");
    }

    private static void CheckSaveFileCheck()
    {
        MethodInfo check = mod.GetType("RiMCP.Command.SaveVerifier", true).GetMethod("CheckFile", Static);
        Func<string, DateTime?, string> verdict = (path, before) => (string)check.Invoke(null, new object[] { path, before });
        string dir = Path.Combine(Path.GetTempPath(), "rimmcp-save-check-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string good = Path.Combine(dir, "good.rws");
            string xml = "\uFEFF<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<savegame>\n\t<meta>\n\t\t<gameVersion>1.6.4871 rev591</gameVersion>\n\t</meta>\n\t<game>\n\t\t<info />\n\t</game>\n</savegame>";
            File.WriteAllText(good, xml, new System.Text.UTF8Encoding(false));
            Check(verdict(good, null) == null, "a complete save with its header passes: " + verdict(good, null));
            Check((verdict(good, DateTime.UtcNow.AddHours(1)) ?? "").Contains("not updated"), "a file older than the save attempt was not written by it");
            Check((verdict(Path.Combine(dir, "missing.rws"), null) ?? "").Contains("not written"), "a missing file was not written");

            string cut = Path.Combine(dir, "cut.rws");
            File.WriteAllText(cut, xml.Substring(0, xml.Length - 14), new System.Text.UTF8Encoding(false));
            Check((verdict(cut, null) ?? "").Contains("incomplete"), "a file cut short is incomplete: " + verdict(cut, null));

            string headless = Path.Combine(dir, "headless.rws");
            File.WriteAllText(headless, "<savegame><game /></savegame>");
            Check((verdict(headless, null) ?? "").Contains("meta header"), "a save without its meta header is refused");

            string packed = Path.Combine(dir, "packed.rws");
            File.WriteAllBytes(packed, new byte[] { 0x04, 0x22, 0x4D, 0x18, 0x60, 0x40, 0x82 });
            Check((verdict(packed, null) ?? "").Contains("not plain XML"), "a file in another format cannot be checked, and says so");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static void CheckSaveLogWatch()
    {
        // Built without its constructor, which attaches to Unity's log; OnLog is what Unity calls.
        Type watchType = mod.GetType("RiMCP.Command.SaveVerifier+LogWatch", true);
        object watch = FormatterServices.GetUninitializedObject(watchType);
        BindingFlags any = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        watchType.GetField("thread", any).SetValue(watch, Thread.CurrentThread.ManagedThreadId);
        watchType.GetField("Marker").SetValue(watch, "RimMCP: saving \"Test\" (1)");
        MethodInfo onLog = watchType.GetMethod("OnLog", any);
        Action<string, UnityEngine.LogType> log = (message, type) => onLog.Invoke(watch, new object[] { message, "", type });

        log("unrelated message", UnityEngine.LogType.Log);
        Check(!Field<bool>(watch, "MarkerSeen"), "only the marker shows the log is working");
        log("RimMCP: saving \"Test\" (1)", UnityEngine.LogType.Log);
        Check(Field<bool>(watch, "MarkerSeen") && Field<int>(watch, "Errors") == 0, "the marker is seen and is not an error");
        log("a warning", UnityEngine.LogType.Warning);
        log("Exception while saving Map: boom", UnityEngine.LogType.Error);
        log("second", UnityEngine.LogType.Exception);
        Check(Field<int>(watch, "Errors") == 2 && Field<string>(watch, "FirstError") == "Exception while saving Map: boom", "errors and exceptions count, warnings do not");
        Task.Run(() => log("another thread", UnityEngine.LogType.Error)).Wait();
        Check(Field<int>(watch, "Errors") == 2, "errors from other threads are not the save's");
    }

    private static void CheckSaveHeader()
    {
        Type header = mod.GetType("RiMCP.Command.SaveHeader", true);
        MethodInfo read = header.GetMethod("Read", Static);
        string dir = Path.Combine(Path.GetTempPath(), "rimmcp-save-header-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string path = Path.Combine(dir, "commit.rws");
            File.WriteAllText(path, "<?xml version=\"1.0\" encoding=\"utf-8\"?><savegame><meta><gameVersion>1.6.4871 rev591</gameVersion><modIds><li>ludeon.rimworld</li><li>Rakanssh.RimCP</li></modIds><modNames><li>Core</li><li>RimMCP</li></modNames></meta><game><currentMapIndex>0</currentMapIndex><info><permadeathMode>True</permadeathMode><permadeathModeUniqueName>Colony</permadeathModeUniqueName></info><world>" + new string('x', 200) + "</world></game></savegame>");
            object parsed = read.Invoke(null, new object[] { path });
            Check(Field<string>(parsed, "GameVersion") == "1.6.4871 rev591" && Field<bool>(parsed, "CommitmentMode") && Field<string>(parsed, "Problem") == null, "version and commitment mode come from the header");
            Check(((IList)header.GetField("ModIds").GetValue(parsed)).Cast<string>().SequenceEqual(new[] { "ludeon.rimworld", "Rakanssh.RimCP" }), "mod ids come from meta/modIds only, not modNames");
            MethodInfo match = header.GetMethod("ModsMatch");
            Check((bool)match.Invoke(parsed, new object[] { new List<string> { "Ludeon.RimWorld", "rakanssh.rimcp" }, new List<string> { "Core", "RimMCP" } }), "mods match in order, ignoring case");
            Check(!(bool)match.Invoke(parsed, new object[] { new List<string> { "rakanssh.rimcp", "ludeon.rimworld" }, new List<string>() }), "a different order does not match, as the game checks");

            string plain = Path.Combine(dir, "plain.rws");
            File.WriteAllText(plain, "<savegame><meta><gameVersion>1.6</gameVersion></meta><game><info><realPlayTimeInteracting>10</realPlayTimeInteracting></info></game></savegame>");
            Check(!Field<bool>(read.Invoke(null, new object[] { plain }), "CommitmentMode"), "without permadeathMode it is not commitment mode");
            string broken = Path.Combine(dir, "broken.rws");
            File.WriteAllText(broken, "not xml");
            Check(Field<string>(read.Invoke(null, new object[] { broken }), "Problem") != null, "an unreadable header reports a problem");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static void CheckBusyRouterAndCancel()
    {
        MethodInfo handle = mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static);
        Func<string, string, object> send = (method, path) => handle.Invoke(null, new[] { Request(path, method, method == "GET" ? null : "{}") });
        Func<object, int> status = response => (int)response.GetType().GetField("StatusCode").GetValue(response);
        Func<object, string> body = response => (string)response.GetType().GetField("Body").GetValue(response);
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        try
        {
            SetAccess("full", AllGroups());
            bool released = false;
            object loading = StartOperation("load_game", "gameSetup", null, null, operation => LoadingUntil(operation, () => released));
            string id = OperationId(loading);
            RunnerUpdate();

            object read = send("GET", "/v1/research");
            Check(status(read) == 503 && body(read).Contains("changing games") && body(read).Contains(id), "while the game is replaced, game reads wait: " + body(read));
            object progress = send("GET", "/v1/operations/" + id);
            Dictionary<string, object> data = Data(Json.Deserialize<Dictionary<string, object>>(body(progress)));
            Check(status(progress) == 200 && (string)data["state"] == "running" && (string)data["step"] == "loading", "operation status still answers: " + body(progress));
            Check(status(send("GET", "/v1/operations/op-none")) == 404, "an unknown operation is not found");

            // Stopping a Game setup operation needs Game setup, although the tool itself is Observe.
            // Turning Game setup off also revokes the load, which waits for its native step.
            SetAccess("readOnly", new[] { "observe", "diagnostics" });
            object refused = send("POST", "/v1/operations/" + id + "/cancel");
            Check(status(refused) == 403 && body(refused).Contains("Game setup"), "an Observe-only agent cannot stop a load: " + body(refused));
            SetAccess("full", AllGroups());
            RunnerUpdate();
            Check(OperationState(loading) == "running", "revocation waits for the native step");
            released = true;
            RunnerUpdate();
            RunnerUpdate();
            Check(OperationState(loading) == "revoked" && Field<string>(loading, "Step") == "loaded", "revoked at the step after the native one: " + OperationState(loading) + " at " + Field<string>(loading, "Step"));
            Check(status(send("GET", "/v1/research")) == 200, "game reads answer again");

            // Cancelling during a native step waits for it too, then stops before the next step.
            bool done = false;
            object second = StartOperation("load_game", "gameSetup", null, null, operation => LoadingUntil(operation, () => done));
            RunnerUpdate();
            object stopping = send("POST", "/v1/operations/" + OperationId(second) + "/cancel");
            Check(status(stopping) == 200 && body(stopping).Contains("cannot be interrupted"), "cancelling during the native step says it waits for it: " + body(stopping));
            RunnerUpdate();
            Check(OperationState(second) == "running", "the native step keeps running");
            done = true;
            RunnerUpdate();
            RunnerUpdate();
            Check(OperationState(second) == "cancelled" && Field<string>(second, "Step") == "loaded", "cancelled at the step after the native one: " + OperationState(second) + " at " + Field<string>(second, "Step"));

            // An Observe operation can be stopped with Observe alone.
            object search = StartOperation("find_starting_sites", "observe", null, null, _ => TwoSteps(new List<string>()));
            SetAccess("readOnly", new[] { "observe", "diagnostics" });
            Check(status(send("POST", "/v1/operations/" + OperationId(search) + "/cancel")) == 200 && OperationState(search) == "cancelled", "an Observe-only agent can stop its own search");
        }
        finally
        {
            SetAccess("full", AllGroups());
            Runner().GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckAccessPresets()
    {
        Type presets = mod.GetType("RiMCP.Settings.AccessPresets", true);
        Func<string, string[]> groups = preset => (string[])presets.GetMethod("Groups").Invoke(null, new object[] { preset });
        Func<string, bool, string> migrate = (saved, legacy) => (string)presets.GetMethod("Migrate").Invoke(null, new object[] { saved, legacy });
        Check(groups("full").SequenceEqual(AllGroups()), "Full control must enable every group");
        Check(groups("control").SequenceEqual(AllGroups().Where(group => group != "gameSettings" && group != "gameSetup")), "Control must leave out game settings and game setup");
        Check(groups("administration").SequenceEqual(new[] { "observe", "diagnostics", "time", "administration" }), "Administration must include time control");
        Check(groups("readOnly").SequenceEqual(new[] { "observe", "diagnostics" }), "Read only must allow reads only");
        Check(migrate(null, true) == "full" && migrate(null, false) == "readOnly", "Allow changes on or off must become Full control or Read only");
        Check(migrate("administration", false) == "administration", "a saved preset must win over the old setting");
        Check(migrate("bogus", true) == "readOnly", "an unrecognised preset must fail closed");

        // Changing one group switches to Custom, unless the result is a named preset.
        Type settingsType = mod.GetType("RiMCP.Settings.RiMCPSettings", true);
        object settings = Activator.CreateInstance(settingsType);
        settingsType.GetField("AccessPreset").SetValue(settings, "full");
        MethodInfo setGroup = settingsType.GetMethod("SetGroup", BindingFlags.Instance | BindingFlags.NonPublic);
        setGroup.Invoke(settings, new object[] { "gameSettings", false });
        setGroup.Invoke(settings, new object[] { "gameSetup", false });
        Check((string)settingsType.GetField("AccessPreset").GetValue(settings) == "control", "turning off game settings and game setup from Full control is the Control preset");
        setGroup.Invoke(settings, new object[] { "orders", false });
        string[] enabled = (string[])settingsType.GetProperty("EnabledGroups", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(settings);
        Check((string)settingsType.GetField("AccessPreset").GetValue(settings) == "custom" && !enabled.Contains("orders") && enabled.Contains("time"), "a hand-picked set must be Custom: " + string.Join(", ", enabled));
    }

    private static void CheckAccessEnforcement()
    {
        MethodInfo handle = mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static);
        Func<string, string, object> send = (method, path) => handle.Invoke(null, new[] { Request(path, method, method == "GET" ? null : "{\"speed\":\"Paused\"}") });
        Func<object, int> status = response => (int)response.GetType().GetField("StatusCode").GetValue(response);
        Func<object, string> body = response => (string)response.GetType().GetField("Body").GetValue(response);
        try
        {
            int revision = AccessRevision();
            SetAccess("full", AllGroups());
            Check(AccessRevision() == revision, "re-applying the same access must keep the revision");

            SetAccess("readOnly", new[] { "observe", "diagnostics" });
            Check(AccessRevision() == revision + 1, "changing access must change the revision");
            object speed = send("PUT", "/v1/time/speed");
            Check(status(speed) == 403 && body(speed).Contains("set_game_speed is disabled: the Time group is off") && body(speed).Contains("Read only"), "a disabled tool must say which setting enables it: " + body(speed));
            Check(status(send("GET", "/v1/research")) == 200, "enabled groups must keep working");

            SetAccess("custom", new string[0]);
            Check(status(send("GET", "/v1/research")) == 403, "reads are gated too");
            object tools = send("GET", "/v1/tools");
            Check(status(tools) == 200, "the access endpoint must stay reachable with every group off");
            Dictionary<string, object> manifest = Json.Deserialize<Dictionary<string, object>>(body(tools));
            Dictionary<string, object> access = (Dictionary<string, object>)manifest["access"];
            Check((string)access["preset"] == "custom" && Rows(access["groups"]).Count == 0 && access.ContainsKey("instance"), "the access summary must describe the settings");
            Check(Rows(manifest["tools"]).Cast<Dictionary<string, object>>().Where(tool => tool.ContainsKey("group")).All(tool => !(bool)tool["enabled"]), "every grouped tool must report itself disabled");

            // Disabling RimMCP refuses what is still waiting for the main thread, whatever its
            // group, and enabling it again restores the saved access.
            SetAccess("full", AllGroups());
            revision = AccessRevision();
            mod.GetType("RiMCP.Bridge.BridgeRuntime", true).GetMethod("Disable", Static).Invoke(null, null);
            Check(AccessRevision() == revision + 1, "disabling must change the revision");
            foreach (object waiting in new[] { send("PUT", "/v1/time/speed"), send("GET", "/v1/research"), send("GET", "/v1/tools") })
            {
                Check(status(waiting) == 403 && body(waiting).Contains("RimMCP is disabled"), "a request reaching the router after disabling must be refused: " + body(waiting));
            }
            SetAccess("full", AllGroups());
            Check(status(send("GET", "/v1/research")) == 200 && AccessRevision() == revision + 2, "enabling again must restore access with a new revision");
        }
        finally
        {
            SetAccess("full", AllGroups());
        }
    }

    private static void CheckToolAccess()
    {
        const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Type settingsType = mod.GetType("RiMCP.Settings.RiMCPSettings", true);
        object settings = Activator.CreateInstance(settingsType);
        settingsType.GetMethod("EnsureAccess", Members).Invoke(settings, null);
        IEnumerable tools = (IEnumerable)mod.GetType("RiMCP.Shared.ToolManifest", true).GetProperty("McpTools", Static).GetValue(null);
        Func<string, object> spec = name => tools.Cast<object>().First(tool => Field<string>(tool, "Name") == name);
        Action<string> preset = name => settingsType.GetMethod("SetPreset", Members).Invoke(settings, new object[] { name });
        Action<string, bool> group = (name, on) => settingsType.GetMethod("SetGroup", Members).Invoke(settings, new object[] { name, on });
        Action<string, bool> tool = (name, on) => settingsType.GetMethod("SetTool", Members).Invoke(settings, new object[] { spec(name), on });
        Func<string, bool> isOn = name => (bool)settingsType.GetMethod("IsToolOn", Members).Invoke(settings, new object[] { spec(name) });
        Func<string> current = () => (string)settingsType.GetField("AccessPreset").GetValue(settings);
        Func<string, IList> list = field => (IList)settingsType.GetField(field).GetValue(settings);

        preset("control");
        tool("designate", false);
        Check(current() == "custom" && !isOn("designate") && isOn("place_blueprint") && list("ToolsOff").Contains("designate"), "turning one tool off leaves the rest of its group on, under Custom");
        tool("designate", true);
        Check(current() == "control" && list("ToolsOff").Count == 0, "turning it back on returns to the preset, with no exceptions left");
        tool("save_game", true);
        Check(current() == "custom" && isOn("save_game") && !isOn("load_game"), "a tool can be on while its group is off");
        group("gameSetup", true);
        Check(isOn("load_game") && list("ToolsOn").Count == 0, "turning its group on drops the group's exceptions");
        group("gameSettings", true);
        Check(current() == "full", "choices that amount to a preset are that preset");
        foreach (string name in new[] { "designate", "designate_animal", "designate_animals", "launch_gravship", "land_gravship", "place_blueprint", "install_building", "order_caravan", "form_caravan", "load_transporters", "launch_transporters", "set_plan" })
        {
            tool(name, false);
        }
        IEnumerable<string> groups = ((IEnumerable)settingsType.GetProperty("EnabledGroups", Members).GetValue(settings, null)).Cast<string>();
        Check(!groups.Contains("orders") && list("ToolsOff").Count == 0, "a group whose every tool is off is the group off, not a list of exceptions");
        preset("readOnly");
        Check(list("ToolsOn").Count == 0 && list("ToolsOff").Count == 0 && !isOn("designate"), "choosing a preset clears every exception");

        MethodInfo apply = mod.GetType("RiMCP.Bridge.BridgeRuntime", true).GetMethod("ApplyAccess", Static, null, new[] { typeof(string), typeof(IEnumerable<string>), typeof(IEnumerable<string>), typeof(IEnumerable<string>) }, null);
        try
        {
            apply.Invoke(null, new object[] { "custom", AllGroups(), new string[0], new[] { "designate" } });
            object access = mod.GetType("RiMCP.Bridge.BridgeRuntime", true).GetProperty("Access", Static).GetValue(null);
            object response = Invoke("RiMCP.Read.ToolReadService", "GetAccess", access);
            var data = Json.Deserialize<Dictionary<string, object>>((string)response.GetType().GetField("Body").GetValue(response));
            var on = ((ArrayList)data["tools"]).Cast<string>().ToList();
            Check(!on.Contains("designate") && on.Contains("place_blueprint") && data.ContainsKey("revision") && data.ContainsKey("instance"), "the access endpoint lists only the tools that are on, with its version");
            object refused = Invoke("RiMCP.Bridge.BridgeRouter", "Handle", Request("/v1/designations", "PUT", "{\"kind\":\"forbid\"}"));
            Check((int)refused.GetType().GetField("StatusCode").GetValue(refused) == 403 && ((string)refused.GetType().GetField("Body").GetValue(refused)).Contains("designate is turned off"), "the router refuses a tool turned off on its own, by name");
        }
        finally
        {
            SetAccess("full", AllGroups());
        }
    }

    private static void CheckTimeRevocation()
    {
        FieldInfo latest = mod.GetType("RiMCP.Command.AdvanceRunner", true).GetField("latest", Static);
        object run = AdvanceRun(null, Observation(null, 100, TimeSpeed.Superfast));
        latest.SetValue(null, run);
        try
        {
            SetAccess("administration", new[] { "observe", "diagnostics", "time", "administration" });
            Check(Field<string>(run, "Status") == "running", "keeping Time must leave the run alone");
            SetAccess("readOnly", new[] { "observe", "diagnostics" });
            Check(Field<string>(run, "Status") == "interrupted" && Field<string>(run, "EndReason").Contains("Time access was turned off"), "removing Time must end the run with the reason");
            Check((bool)run.GetType().GetProperty("PausesGameAtEnd").GetValue(run), "the run owned time, so revoking it must pause");
            Check(Field<System.Threading.ManualResetEventSlim>(run, "Ended").IsSet, "waiting requests must be released");
        }
        finally
        {
            latest.SetValue(null, null);
            SetAccess("full", AllGroups());
        }
    }
}
