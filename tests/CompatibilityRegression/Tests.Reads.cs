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

// Reads, events, dialogs and the agent log.
internal static partial class Program
{
    private static void ReadsTests()
    {
        Test("room cleanliness counts what the game counts and says whether to clean or lay a floor", () =>
        {
            // RoomStatWorker_Cleanliness: buildings, items, filth and plants; not pawns or projectiles.
            foreach (ThingCategory counted in new[] { ThingCategory.Building, ThingCategory.Item, ThingCategory.Filth, ThingCategory.Plant })
                Check((bool)Invoke("RiMCP.Read.RoomReadService", "Counts", counted), counted + " counts");
            foreach (ThingCategory left in new[] { ThingCategory.Pawn, ThingCategory.Projectile, ThingCategory.Mote })
                Check(!(bool)Invoke("RiMCP.Read.RoomReadService", "Counts", left), left + " does not count");
            string filthOnly = (string)Invoke("RiMCP.Read.RoomReadService", "Next", -10f, 0f);
            string floorOnly = (string)Invoke("RiMCP.Read.RoomReadService", "Next", 0f, -8f);
            Check(filthOnly.Contains("order=clean") && !filthOnly.Contains("floor"), "filth only: clean");
            Check(floorOnly.Contains("floor") && !floorOnly.Contains("order=clean"), "floors only: lay a floor");
            Check(Invoke("RiMCP.Read.RoomReadService", "Next", 0f, 0f) == null, "nothing lowers it: no advice");
        });
        Test("list_quests shows what the Quests tab shows and never a quest part's class", () =>
        {
            Quest quest = new Quest { id = 9001, name = "Regression refugees" };
            quest.description = "They ask to stay a while.";
            typeof(Quest).GetField("acceptanceTick", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).SetValue(quest, 0);
            quest.AddPart(new QuestPart_Letter());
            quest.AddPart(new QuestPart_QuestEnd());
            quest.AddPart(new QuestPart_AddQuest_RefugeeBetrayal());
            Dictionary<string, object> dto;
            try { dto = (Dictionary<string, object>)mod.GetType("RiMCP.Read.QuestWorldReadService", true).GetMethod("SerializeQuest", Static)
                .Invoke(null, new object[] { quest, Enum.Parse(mod.GetType("RiMCP.Read.ReadDetail", true), "Normal") }); }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
            List<string> words = new List<string>();
            Action<object> walk = null;
            walk = value =>
            {
                if (value is string text) words.Add(text);
                else if (value is IDictionary map) foreach (DictionaryEntry entry in map) { words.Add(entry.Key.ToString()); walk(entry.Value); }
                else if (value is IEnumerable list) foreach (object item in list) walk(item);
            };
            walk(dto);
            Check((string)dto["description"] == "They ask to stay a while.", "the description is given");
            Check(!dto.ContainsKey("parts"), "no parts list");
            string[] leaked = words.Where(word => word.Contains("QuestPart") || word.Contains("Betrayal")).ToArray();
            Check(leaked.Length == 0, "no quest part class in the reply: " + string.Join(", ", leaked));
        });
        Test("unhauled food: haul when storage that takes it has room, noRoom when full, noStorage when none takes it", () =>
        {
            Check((string)Invoke("RiMCP.Read.FoodSummary", "Verdict", 2, 6) == "haul", "free cells: haul");
            Check((string)Invoke("RiMCP.Read.FoodSummary", "Verdict", 1, 0) == "noRoom", "full: noRoom");
            Check((string)Invoke("RiMCP.Read.FoodSummary", "Verdict", 0, 0) == "noStorage", "nothing accepts it: noStorage");
        });
        Test("start_ritual fills the window's defaults with the fields its PostOpen uses", () =>
        {
            Type service = mod.GetType("RiMCP.Command.RitualService", true);
            foreach (string name in new[] { "DialogFilter", "DialogTarget", "DialogOutcome", "Assignments" })
            {
                Check(service.GetField(name, Static).GetValue(null) != null, "Dialog_BeginRitual field behind " + name + " is found");
            }
        });
        Test("reads refuse an unknown detail and a limit or cursor that is not a whole number", () =>
        {
            Type read = mod.GetType("RiMCP.Read.ReadRequest", true);
            MethodInfo parse = read.GetMethod("FromUri", BindingFlags.Static | BindingFlags.Public);
            Func<string, int> status = query =>
            {
                try
                {
                    parse.Invoke(null, new object[] { new Uri("http://localhost/v1/pawns?" + query) });
                    return 200;
                }
                catch (TargetInvocationException ex)
                {
                    return (int)ex.InnerException.GetType().GetField("StatusCode").GetValue(ex.InnerException);
                }
            };
            Check(status("detail=normal&limit=5&cursor=10") == 200 && status("detail=SUMMARY") == 200 && status("detail=") == 200, "valid values pass");
            Check(status("detail=verbose") == 400, "an unknown detail is refused");
            Check(status("limit=ten") == 400 && status("cursor=abc") == 400 && status("cursor=-1") == 400, "a limit or cursor that is not a whole number is refused");
        });
        Test("one lookup by ThingID or load id, and the reads that moved to Read answer their routes", () =>
        {
            Thing thing = (Thing)Activator.CreateInstance(typeof(Thing));
            thing.def = new ThingDef { defName = "Lookup" };
            thing.thingIDNumber = 7;
            Func<string, bool> matches = id => (bool)Invoke("RiMCP.Read.Lookup", "Is", thing, id);
            Check(matches("Lookup7") && matches(" Lookup7 ") && matches("Thing_Lookup7"), "ThingID and load id match, trimmed");
            Check(!matches("Lookup8") && !matches("") && !matches(null), "another id, empty or null does not");
            foreach (string name in new[] { "Trade", "Caravan", "Surgery", "Policy", "Gravship", "Transporter", "Entity", "Plan", "MechGroup" })
            {
                Check(mod.GetType("RiMCP.Read." + name + "ReadService") != null, name + "ReadService is in Read");
            }
        });
        Test("every private game member RimMCP reaches by reflection exists in this game build", () =>
        {
            List<string> missing = new List<string>();
            int checkedCount = 0;
            // Held in static fields: each must have resolved.
            foreach (Type type in mod.GetTypes())
            {
                foreach (FieldInfo field in type.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).Where(each => typeof(MemberInfo).IsAssignableFrom(each.FieldType) && !each.IsLiteral))
                {
                    object value;
                    try
                    {
                        value = field.GetValue(null);
                    }
                    catch (TargetInvocationException ex)
                    {
                        missing.Add(type.Name + "." + field.Name + " (its type failed to start: " + ex.InnerException.GetType().Name + ")");
                        continue;
                    }
                    checkedCount++;
                    if (value == null)
                    {
                        missing.Add(type.Name + "." + field.Name);
                    }
                }
            }
            // Looked up in place by name: typeof(T).GetField("name") and the like in the mod's source.
            string source = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(modPath), "..", "Source"));
            Assembly game = typeof(Pawn).Assembly;
            Func<string, Type> resolve = name => name == "object" ? typeof(object) : mod.GetTypes().Concat(game.GetTypes()).Concat(typeof(UnityEngine.Vector3).Assembly.GetTypes()).Concat(typeof(object).Assembly.GetTypes()).FirstOrDefault(each => each.Name == name || each.FullName == name);
            System.Text.RegularExpressions.Regex inline = new System.Text.RegularExpressions.Regex(@"typeof\(([\w.]+)\)\.Get(Field|Method|Property|NestedType)\(""(\w+)""\s*[,)]");
            foreach (string file in Directory.GetFiles(source, "*.cs", SearchOption.AllDirectories))
            {
                foreach (System.Text.RegularExpressions.Match match in inline.Matches(File.ReadAllText(file)))
                {
                    Type owner = resolve(match.Groups[1].Value);
                    string name = match.Groups[3].Value;
                    const BindingFlags all = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
                    bool found = owner != null && (match.Groups[2].Value == "Field" ? owner.GetField(name, all) != null
                        : match.Groups[2].Value == "Method" ? owner.GetMethods(all).Any(method => method.Name == name)
                        : match.Groups[2].Value == "Property" ? owner.GetProperty(name, all) != null
                        : owner.GetNestedType(name, all) != null);
                    checkedCount++;
                    if (!found)
                    {
                        missing.Add(Path.GetFileName(file) + ": " + match.Groups[1].Value + "." + name);
                    }
                }
            }
            Console.WriteLine("  reflected members checked: " + checkedCount);
            Check(checkedCount > 60, "the reflected members were found to check (" + checkedCount + ")");
            Check(missing.Count == 0, "missing in this game build: " + string.Join(", ", missing));
        });
        Test("research listing at main menu retains definitions without colony progress", () =>
        {
            Dictionary<string, object> data = Data(Call("ResearchReadService", "GetResearch", "/v1/research?detail=full"));
            var rows = Rows(data["projects"]);
            Check(rows.Count == 3, "expected three seeded research definitions");
            foreach (Dictionary<string, object> row in rows) CheckResearchMetadata(row);
            Check(!data.ContainsKey("current"), "no selected colony project exists");
            Check(!data.ContainsKey("blockers"), "blockers describe a colony, so there are none at the main menu");
            ExpectBridgeError(409, () => Invoke("RiMCP.Read.ResearchReadService", "GetResearch", Request("/v1/research?availableOnly=true"), Route(null, null)));
        });
        Test("research definition lookup at main menu", () =>
        {
            var data = Data(Call("DefReadService", "GetDef", "/v1/defs/RegressionAlpha?kind=research", "defName", alpha.defName));
            CheckResearchMetadata((Dictionary<string, object>)data["research"]);
        });
        Test("research definition search at main menu", () =>
        {
            var data = Data(Call("DefReadService", "SearchDefs", "/v1/defs?kind=ResearchProject&query=Regression&limit=10"));
            var rows = Rows(data["defs"]);
            Check(rows.Count == 3, "research search must include every seeded match");
            foreach (Dictionary<string, object> row in rows) CheckResearchMetadata((Dictionary<string, object>)row["research"]);
        });
        Test("quest listing at main menu is empty", () =>
        {
            Check(Rows(Data(Call("QuestWorldReadService", "ListQuests", "/v1/quests"))["quests"]).Count == 0, "quests must be empty");
            Check(Rows(Data(Call("QuestWorldReadService", "ListQuests", "/v1/quests?tab=available"))["quests"]).Count == 0, "a tab of no quests must be empty");
            ExpectBridgeError(400, () => Invoke("RiMCP.Read.QuestWorldReadService", "ListQuests", Request("/v1/quests?tab=finished"), Route()));
        });
        Test("events need a loaded game", () =>
        {
            ExpectBridgeError(409, () => Invoke("RiMCP.Read.EventReadService", "GetEvents", Request("/v1/events"), Route()));
        });
        Test("History pages by message id and by tick, reports repeats once, starts over after a load, and flags recorded losses after the cursor", CheckHistoryPaging);
        Test("the History watch, on the game's own archive, sees culled entries go and flags arrivals culled between looks", CheckHistoryWatch);
        Test("dialog answers name the page they read, and the player answering, closing, cancel, and revoked access end the interaction", CheckInteractionPages);
        Test("a count dialog takes a value within its range, and other dialogs take none", CheckCountDialog);
        Test("a player's answer that leaves the dialog open ends the agent's part, and changed options make a new page", CheckDialogTakeover);
        Test("dialog answers follow the press rules and keep their receipts after the dialog is forgotten", CheckDialogPressRules);
        Test("an answer to options that shrank since they were read is refused before its option's code is looked up", CheckLateAnswer);
        Test("a press that fails cancels the targeting it started and settles its dialog, and none runs while the player targets", CheckPressFailure);
        Test("the agent log keeps one entry per change with its outcome: refusals, failures, partial batches, replays, and busy calls", CheckAgentLogEntries);
        Test("agent log entries waiting on an operation, an advance, or a dialog finish in place when it ends", CheckAgentLogPending);
        Test("dialog answers through the router are logged once with their client, and a failing listener never fails the call", CheckAgentLogRouter);
        Test("notes are limited to one every 10 seconds and 3 letters per in-game day per loaded game, and are logged apart from actions", CheckNotes);
        Test("letter revisions belong to one loaded game", CheckLetterRevision);
        Test("every right-click menu provider and button type in the game is classified", CheckGameActionTables);
        Test("options and buttons are the game's only when their code is, and the audited ones are refused", CheckActionOrigins);
        Test("the audit tables name launching, trade ship calls, ceremonies, and permits", CheckAuditedOrigins);
        Test("game buttons and options are refused by the code they compose: ritual ability parts, a bed's owner code, and the Recombine button; a comms call and a sealable's targeting are not", CheckComposedAudit);
        Test("ideology enumeration without a world is empty", () =>
        {
            // This is the exact enumerable used by both ideology endpoints.
            // Calling it directly avoids ModsConfig's native-engine startup.
            var ideos = (IEnumerable)Invoke("RiMCP.Read.IdeoligionReadService", "Ideos");
            Check(!ideos.Cast<object>().Any(), "ideologies must be empty");
        });
        Test("world listing at main menu is empty", () =>
        {
            var data = Data(Call("QuestWorldReadService", "ListWorld", "/v1/world"));
            Check(!data.ContainsKey("playerFaction"), "no player faction exists");
            Check(Rows(data["factions"]).Count == 0, "factions must be empty");
            Check(Rows(data["worldObjects"]).Count == 0, "world objects must be empty");
        });
        Test("research write at main menu rejects with 409", () =>
        {
            ExpectCommandError(409, () => Invoke("RiMCP.Command.ResearchCommandService", "SetCurrent",
                Request("/v1/research/current", "PUT", "{\"projectDefName\":\"RegressionAlpha\"}"), Route()));
        });
        Test("numeric cursor survives JSON and selects the next page", () =>
        {
            const string path = "/v1/defs?kind=workType&query=RegressionWork&limit=1";
            var first = Call("DefReadService", "SearchDefs", path);
            Check(first["nextCursor"] is int, "nextCursor must be a JSON number, not a string");
            Check((bool)first["truncated"], "first page must be truncated");
            int cursor = (int)first["nextCursor"];
            var second = Call("DefReadService", "SearchDefs", path + "&cursor=" + cursor);
            var firstRow = (Dictionary<string, object>)Rows(Data(first)["defs"])[0];
            var secondRow = (Dictionary<string, object>)Rows(Data(second)["defs"])[0];
            Check((string)firstRow["defName"] == "RegressionWorkAlpha" && (string)secondRow["defName"] == "RegressionWorkBeta", "cursor skipped or repeated a definition");
            var last = Call("DefReadService", "SearchDefs", path + "&cursor=" + (int)second["nextCursor"]);
            Check(!(bool)last["truncated"] && !last.ContainsKey("nextCursor"), "last page must finish pagination");
        });
        Test("def subclass kinds search their ancestor's database", () =>
        {
            // Subclass defs live in DefDatabase<WorkTypeDef>; DefDatabase<ProbeWorkTypeDef> stays empty.
            // Adding after earlier searches also checks that cached def indexes pick up new defs.
            DefDatabase<WorkTypeDef>.Add(new ProbeWorkTypeDef { defName = "SubclassProbe", label = "Subclass probe" });
            var rows = Rows(Data(Call("DefReadService", "SearchDefs", "/v1/defs?kind=probeWorkType&limit=10"))["defs"]);
            Check(rows.Count == 1 && (string)((Dictionary<string, object>)rows[0])["defName"] == "SubclassProbe", "subclass kind must find its defs");
            Check(Rows(Data(Call("DefReadService", "SearchDefs", "/v1/defs?kind=workType&query=SubclassProbe"))["defs"]).Count == 1, "parent kind must include subclass defs");
            Data(Call("DefReadService", "GetDef", "/v1/defs/SubclassProbe?kind=probeWorkType", "defName", "SubclassProbe"));
        });
    }

    private static void CheckResearchMetadata(Dictionary<string, object> row)
    {
        Check(row.ContainsKey("defName") && row.ContainsKey("baseCost"), "definition metadata is missing");
        Check(!row.ContainsKey("finished") && !row.ContainsKey("progress"), "unavailable colony research state must be omitted");
    }

    private static void CheckHistoryPaging()
    {
        // Message_5 was loaded from a save, so its frame is from the session that made it.
        var entries = new List<object> { HistoryEntry("Letter_1", 10), HistoryEntry("Message_5", 12, 5, 999999), HistoryEntry("Letter_2", 20), HistoryEntry("Message_6", 20, 6, 110) };
        object first = HistoryPage(entries, null, 3, "load-a", 200, 20);
        Check(HistoryIds(first, "Entries").SequenceEqual(new[] { "Message_5", "Letter_2", "Message_6" }), "without a cursor, the latest entries come oldest first: " + string.Join(",", HistoryIds(first, "Entries")));
        Check(!Field<bool>(first, "More") && !Field<bool>(first, "Reset"), "the first page covers everything there");

        // Letter_0, a quest's letter numbered early, arrives late; Letter_9 arrives at the cursor's
        // own tick while paused.
        entries.Add(HistoryEntry("Letter_0", 30));
        entries.Add(HistoryEntry("Message_7", 25, 7, 300));
        entries.Add(HistoryEntry("Message_8", 31, 8, 310));
        entries.Add(HistoryEntry("Letter_9", 20));
        object second = HistoryPage(entries, HistoryCursor(first), 2, "load-a", 400, 31);
        Check(HistoryIds(second, "Entries").SequenceEqual(new[] { "Letter_9", "Message_7" }) && Field<bool>(second, "More"), "the first new page, oldest first, with more to come: " + string.Join(",", HistoryIds(second, "Entries")));
        object third = HistoryPage(entries, HistoryCursor(second), 2, "load-a", 410, 31);
        Check(HistoryIds(third, "Entries").SequenceEqual(new[] { "Letter_0", "Message_8" }) && !Field<bool>(third, "More"), "the next page continues without gaps or repeats: " + string.Join(",", HistoryIds(third, "Entries")));
        object quiet = HistoryPage(entries, HistoryCursor(third), 2, "load-a", 420, 31);
        Check(HistoryIds(quiet, "Entries").Length == 0 && HistoryIds(quiet, "Repeated").Length == 0, "with nothing new, nothing is returned");

        // The game repeats Message_6 while it shows: same id, a later tick and frame.
        entries[3] = HistoryEntry("Message_6", 40, 6, 500);
        object repeat = HistoryPage(entries, HistoryCursor(quiet), 20, "load-a", 510, 40);
        Check(HistoryIds(repeat, "Entries").Length == 0 && HistoryIds(repeat, "Repeated").SequenceEqual(new[] { "Message_6" }), "a repeated message comes back as repeated, not as a new entry");
        object after = HistoryPage(entries, HistoryCursor(repeat), 20, "load-a", 520, 40);
        Check(HistoryIds(after, "Entries").Length == 0 && HistoryIds(after, "Repeated").Length == 0, "a repeat is reported once");

        // Paused at the cursor's tick, a repeat moves only the frame; a frame from another
        // session at that tick is not a repeat.
        entries[5] = HistoryEntry("Message_7", 40, 7, 530);
        entries[6] = HistoryEntry("Message_8", 40, 8, 999999);
        object paused = HistoryPage(entries, HistoryCursor(after), 20, "load-a", 540, 40);
        Check(HistoryIds(paused, "Repeated").SequenceEqual(new[] { "Message_7" }), "a repeat while paused shows by its frame, counting only this session's frames: " + string.Join(",", HistoryIds(paused, "Repeated")));

        object other = HistoryPage(entries, HistoryCursor(after), 2, "load-b", 600, 40);
        Check(Field<bool>(other, "Reset") && HistoryIds(other, "Entries").SequenceEqual(new[] { "Message_7", "Message_8" }), "a cursor from another load starts over with the latest entries");

        object loss = Activator.CreateInstance(mod.GetType("RiMCP.Read.HistoryLoss", true));
        MethodInfo record = loss.GetType().GetMethod("Record");
        record.Invoke(loss, new[] { HistoryEntry("Letter_1", 10) });
        record.Invoke(loss, new[] { HistoryEntry("Message_5", 12, 5, 999999) });
        Check(!Field<bool>(HistoryPage(entries, HistoryCursor(after), 20, "load-a", 700, 40, loss), "Incomplete"), "losing entries already read is no gap");
        record.Invoke(loss, new[] { HistoryEntry("Message_9", 41, 9, 600) });
        Check(Field<bool>(HistoryPage(entries, HistoryCursor(after), 20, "load-a", 700, 41, loss), "Incomplete"), "losing a message after the cursor is a gap, though entries read are still there");
        object late = Activator.CreateInstance(mod.GetType("RiMCP.Read.HistoryLoss", true));
        late.GetType().GetMethod("Record").Invoke(late, new[] { HistoryEntry("Letter_20", 45) });
        Check(Field<bool>(HistoryPage(entries, HistoryCursor(after), 20, "load-a", 700, 46, late), "Incomplete"), "losing a letter after the cursor is a gap");
        ExpectBridgeError(400, () => HistoryPage(entries, "not-a-cursor", 20, "load-a", 0, 0));
    }

    private static void CheckInteractionPages()
    {
        Type runner = mod.GetType("RiMCP.Command.Interactions", true);
        runner.GetMethod("Reset", Static).Invoke(null, null);
        Func<FakeDialog, object> start = fake => runner.GetMethod("Start", Static).Invoke(null, new object[] { "answer_letter", "Test letter", FakeAdapter(fake), null, null });
        Action<object, int, string> answer = (interaction, page, option) => AnswerPage(interaction, page, option, null);

        var fake = new FakeDialog();
        fake.OnChoose = id => fake.Key = "second";
        object first = start(fake);
        int page1 = Field<int>(first, "Page");
        answer(first, page1, "1");
        int page2 = Field<int>(first, "Page");
        Check(page2 > page1 && Field<string>(first, "State") == "open" && fake.Chosen.SequenceEqual(new[] { "1" }), "answering moves the dialog on to a new page");
        ExpectCommandError(409, () => answer(first, page1, "1"));
        Check(fake.Chosen.Count == 1, "an answer for a page no longer showing chooses nothing");
        ExpectCommandError(400, () => answer(first, page2, "9"));

        fake.Options[0][2] = "Yes, now";
        ExpectCommandError(409, () => answer(first, page2, "1"));
        fake.Options[0][2] = "Yes";
        mod.GetType("RiMCP.Command.Interactions", true).GetMethod("Update", Static).Invoke(null, null);
        int page3 = Field<int>(first, "Page");
        Check(page3 > page2, "options that change, and change back, are new pages to read");
        fake.NotReady = "still counting down";
        ExpectCommandError(409, () => answer(first, page3, "1"));
        fake.NotReady = null;
        fake.Covered = true;
        ExpectCommandError(409, () => answer(first, page3, "1"));
        fake.Covered = false;
        var disabled = new FakeDialog();
        disabled.Options[1][3] = "Nobody can go.";
        object refused = start(disabled);
        ExpectCommandError(409, () => answer(refused, Field<int>(refused, "Page"), "2"));
        Check(fake.Chosen.Count == 1 && disabled.Chosen.Count == 0, "refused answers choose nothing");

        fake.OnChoose = id => fake.Open = false;
        answer(first, page3, "2");
        Check(Field<string>(first, "State") == "answered", "an answer that closes the dialog ends it");
        ExpectCommandError(409, () => answer(first, page3, "2"));

        var taken = new FakeDialog();
        object byPlayer = start(taken);
        taken.Key = "the player's next question";
        ExpectCommandError(409, () => answer(byPlayer, Field<int>(byPlayer, "Page"), "1"));
        Check(Field<string>(byPlayer, "State") == "answeredByPlayer" && taken.Chosen.Count == 0, "the player answering first ends the interaction");
        var closing = new FakeDialog();
        object closed = start(closing);
        closing.Open = false;
        runner.GetMethod("Update", Static).Invoke(null, null);
        Check(Field<string>(closed, "State") == "closed", "a dialog closed by the player ends the interaction");

        var cancelling = new FakeDialog();
        object cancel = start(cancelling);
        ExpectCommandError(409, () => Invoke("RiMCP.Command.Interactions", "Cancel", cancel, Field<int>(cancel, "Page")));
        cancelling.CanCancel = true;
        Invoke("RiMCP.Command.Interactions", "Cancel", cancel, Field<int>(cancel, "Page"));
        Check(Field<string>(cancel, "State") == "cancelled" && cancelling.Cancelled, "a dialog that allows it is cancelled as Escape does");
        object revoked = start(new FakeDialog());
        Type interactionType = mod.GetType("RiMCP.Command.Interaction", true);
        ParameterExpression each = Expression.Parameter(interactionType);
        Delegate all = Expression.Lambda(typeof(Func<,>).MakeGenericType(interactionType, typeof(bool)), Expression.Constant(true), each).Compile();
        runner.GetMethod("Revoke", Static).Invoke(null, new object[] { all, "Turned off." });
        Check(Field<string>(revoked, "State") == "revoked", "turning the tool off revokes its open dialogs");
        ExpectCommandError(409, () => answer(revoked, Field<int>(revoked, "Page"), "1"));
        int newest = Field<int>(start(new FakeDialog()), "Page");
        Check(newest > page3, "page numbers are never reused");
        runner.GetMethod("Reset", Static).Invoke(null, null);
    }

    private static void CheckCountDialog()
    {
        Type runner = mod.GetType("RiMCP.Command.Interactions", true);
        runner.GetMethod("Reset", Static).Invoke(null, null);
        var fake = new FakeDialog();
        fake.Options = new List<string[]> { new[] { "ok", "0", "OK", null } };
        fake.OnChoose = id => fake.Open = false;
        object adapter = FakeAdapter(fake);
        int set = -1;
        adapter.GetType().GetField("Min").SetValue(adapter, 1);
        adapter.GetType().GetField("Max").SetValue(adapter, 75);
        adapter.GetType().GetField("SetValue").SetValue(adapter, (Action<int>)(value => set = value));
        object count = runner.GetMethod("Start", Static).Invoke(null, new object[] { "choose_pawn_action", "Pick up some", adapter, null, null });
        int page = Field<int>(count, "Page");
        ExpectCommandError(400, () => AnswerPage(count, page, "ok", null));
        ExpectCommandError(400, () => AnswerPage(count, page, "ok", 76));
        Check(set == -1 && fake.Chosen.Count == 0, "a missing or out-of-range count chooses nothing");
        AnswerPage(count, page, "ok", 30);
        Check(set == 30 && fake.Chosen.SequenceEqual(new[] { "ok" }) && Field<string>(count, "State") == "answered", "the count is set, then OK chosen");
        object plain = runner.GetMethod("Start", Static).Invoke(null, new object[] { "answer_letter", "A letter", FakeAdapter(new FakeDialog()), null, null });
        ExpectCommandError(400, () => AnswerPage(plain, Field<int>(plain, "Page"), "1", 3));
        runner.GetMethod("Reset", Static).Invoke(null, null);
    }

    private static void CheckGameActionTables()
    {
        Type actions = mod.GetType("RiMCP.Command.GameActions", true);
        Type[] types;
        try
        {
            types = typeof(Pawn).Assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException e)
        {
            // Types that need Unity modules this harness does not load are left out.
            types = e.Types.Where(type => type != null).ToArray();
        }
        List<string> providers = types.Where(type => typeof(FloatMenuOptionProvider).IsAssignableFrom(type) && !type.IsAbstract).Select(type => type.Name).ToList();
        List<string> classified = ((IDictionary)actions.GetField("Providers", Static).GetValue(null)).Keys.Cast<string>().ToList();
        Check(providers.Count > 40 && providers.All(classified.Contains), "unclassified providers: " + string.Join(", ", providers.Where(name => !classified.Contains(name)).ToArray()));
        Check(classified.All(providers.Contains), "the audit names providers the game lacks: " + string.Join(", ", classified.Where(name => !providers.Contains(name)).ToArray()));
        List<string> buttons = types.Where(type => typeof(Command).IsAssignableFrom(type) && !type.IsAbstract && !typeof(Designator).IsAssignableFrom(type) && type.IsPublic).Select(type => type.Name).ToList();
        List<string> kinds = ((IDictionary)actions.GetField("ButtonTypes", Static).GetValue(null)).Keys.Cast<string>().ToList();
        Check(buttons.All(kinds.Contains), "unclassified button types: " + string.Join(", ", buttons.Where(name => !kinds.Contains(name)).ToArray()));
    }

    private static void CheckActionOrigins()
    {
        Type actions = mod.GetType("RiMCP.Command.GameActions", true);
        MethodInfo forOption = actions.GetMethod("ForOption", Static);
        MethodInfo forButton = actions.GetMethod("ForButton", Static, null, new[] { typeof(Command) }, null);
        Func<object, string> modOf = origin => Field<string>(origin, "Mod");
        Func<object, string> unsupported = origin => Field<string>(origin, "Unsupported");
        Action fromHere = () => { };
        Action fromGame = Log.Clear;
        FloatMenuOptionProvider strip = (FloatMenuOptionProvider)Activator.CreateInstance(typeof(FloatMenuOptionProvider_Strip));
        FloatMenuOptionProvider trade = (FloatMenuOptionProvider)Activator.CreateInstance(typeof(FloatMenuOptionProvider_Trade));
        // Made without the constructor, which needs the game's own runtime.
        Func<Action, FloatMenuOption> option = action =>
        {
            FloatMenuOption made = (FloatMenuOption)FormatterServices.GetUninitializedObject(typeof(FloatMenuOption));
            made.action = action;
            return made;
        };
        object mine = forOption.Invoke(null, new object[] { strip, option(fromHere), null });
        Check(modOf(mine) != null && unsupported(mine) == null, "an option running a mod's code is mod content, even from a game provider");
        object game = forOption.Invoke(null, new object[] { trade, option(fromGame), null });
        Check(modOf(game) == null && unsupported(game) != null, "trading is the game's own and refused: " + unsupported(game));
        object button = forButton.Invoke(null, new object[] { new Command_Action { action = fromHere } });
        Check(modOf(button) != null, "a button running a mod's code is mod content");
        object designator = forButton.Invoke(null, new object[] { FormatterServices.GetUninitializedObject(typeof(Designator_Cancel)) });
        Check(modOf(designator) == null && unsupported(designator) != null, "designator buttons are refused, for designate");
        object pressed = forButton.Invoke(null, new object[] { new CustomPress { action = fromGame } });
        Check(modOf(pressed) != null, "a button whose own press handling is a mod's is mod content");
    }

    private static void CheckDialogTakeover()
    {
        Type runner = mod.GetType("RiMCP.Command.Interactions", true);
        runner.GetMethod("Reset", Static).Invoke(null, null);
        Func<FakeDialog, object> start = fake => runner.GetMethod("Start", Static).Invoke(null, new object[] { "use_gizmo", "A box", FakeAdapter(fake), null, null });
        Action<object, int, string> answer = (interaction, page, option) => AnswerPage(interaction, page, option, null);

        var box = new FakeDialog();
        object taken = start(box);
        box.Activations++;
        ExpectCommandError(409, () => answer(taken, Field<int>(taken, "Page"), "1"));
        Check(Field<string>(taken, "State") == "answeredByPlayer" && box.Chosen.Count == 0, "a player's answer that leaves the box open is still the player's");

        var mine = new FakeDialog();
        object own = start(mine);
        answer(own, Field<int>(own, "Page"), "1");
        runner.GetMethod("Update", Static).Invoke(null, null);
        Check(Field<string>(own, "State") == "open", "the agent's own answer keeps the dialog the agent's");

        var changing = new FakeDialog();
        object dialog = start(changing);
        int first = Field<int>(dialog, "Page");
        changing.Options[1][2] = "No, never";
        runner.GetMethod("Update", Static).Invoke(null, null);
        int second = Field<int>(dialog, "Page");
        Check(second > first, "changed options make a new page");
        var described = (Dictionary<string, object>)runner.GetMethod("Describe", Static).Invoke(null, new[] { dialog });
        Check(((object[])described["options"]).Cast<Dictionary<string, object>>().Any(option => (string)option["text"] == "No, never"), "reading again shows the changed options");
        ExpectCommandError(409, () => answer(dialog, first, "2"));
        answer(dialog, second, "2");
        Check(changing.Chosen.SequenceEqual(new[] { "2" }), "the new page can be answered");
        runner.GetMethod("Reset", Static).Invoke(null, null);
    }

    private static void CheckDialogPressRules()
    {
        Type runner = mod.GetType("RiMCP.Command.Interactions", true);
        runner.GetMethod("Reset", Static).Invoke(null, null);
        Func<object> origin = () => Activator.CreateInstance(mod.GetType("RiMCP.Command.ActionOrigin", true));
        var fake = new FakeDialog();
        object dialog = runner.GetMethod("Start", Static).Invoke(null, new object[] { "answer_letter", "A letter", FakeAdapter(fake), null, null });
        string id = Field<string>(dialog, "Id");
        string body = "{\"page\":" + Field<int>(dialog, "Page") + ",\"option\":\"1\",\"requestId\":\"retry-1\"}";
        Func<object> send = () => Invoke("RiMCP.Command.DecisionCommandService", "AnswerDialog", Request("/v1/interactions/" + id + "/answer", "POST", body), Route("interactionId", id));
        object first = send();
        Check((int)first.GetType().GetField("StatusCode").GetValue(first) == 200 && fake.Chosen.Count == 1, "the answer runs once");
        runner.GetMethod("Reset", Static).Invoke(null, null);
        object again = send();
        var json = Json.Deserialize<Dictionary<string, object>>((string)again.GetType().GetField("Body").GetValue(again));
        Check((int)again.GetType().GetField("StatusCode").GetValue(again) == 200 && !(bool)json["changed"] && fake.Chosen.Count == 1, "a retry gets its receipt after the dialog is forgotten, without answering again");

        Type runtime = mod.GetType("RiMCP.Bridge.BridgeRuntime", true);
        FieldInfo settingsField = runtime.GetField("settings", Static);
        object saved = settingsField.GetValue(null);
        object settings = Activator.CreateInstance(mod.GetType("RiMCP.Settings.RiMCPSettings", true));
        settings.GetType().GetField("AllowModActions").SetValue(settings, false);
        try
        {
            settingsField.SetValue(null, settings);
            object modded = origin();
            modded.GetType().GetField("Mod").SetValue(modded, "Some mod");
            var modFake = new FakeDialog();
            object modDialog = runner.GetMethod("Start", Static).Invoke(null, new object[] { "use_gizmo", "A mod's menu", FakeAdapter(modFake), null, modded });
            string modId = Field<string>(modDialog, "Id");
            string modBody = "{\"page\":" + Field<int>(modDialog, "Page") + ",\"option\":\"1\"}";
            ExpectCommandError(403, () => Invoke("RiMCP.Command.DecisionCommandService", "AnswerDialog", Request("/v1/interactions/" + modId + "/answer", "POST", modBody), Route("interactionId", modId)));
            Check(modFake.Chosen.Count == 0, "a mod's dialog is not answered while mods' content is off");
        }
        finally
        {
            settingsField.SetValue(null, saved);
            runner.GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckLetterRevision()
    {
        Letter letter = (Letter)FormatterServices.GetUninitializedObject(typeof(StandardLetter));
        letter.ID = 7;
        Type choiceType = mod.GetType("RiMCP.Read.LetterChoice", true);
        IList choices = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(choiceType));
        choices.Add(Activator.CreateInstance(choiceType, 0, "1", "Accept", null));
        MethodInfo revision = mod.GetType("RiMCP.Read.LetterChoices", true).GetMethod("Revision", Static);
        string a = (string)revision.Invoke(null, new object[] { "session-1", letter, choices });
        string b = (string)revision.Invoke(null, new object[] { "session-2", letter, choices });
        Check(a != b, "the same letter and options in another loaded game have another revision");
        Check(a == (string)revision.Invoke(null, new object[] { "session-1", letter, choices }), "a revision is stable within one loaded game");
    }

    private static void CheckAuditedOrigins()
    {
        Type actions = mod.GetType("RiMCP.Command.GameActions", true);
        Func<string, string> button = type => (string)actions.GetMethod("ButtonOriginReason", Static).Invoke(null, new object[] { type });
        Func<string, string> option = type => (string)actions.GetMethod("OptionOriginReason", Static).Invoke(null, new object[] { type, null });
        Check(button("CompLaunchable") != null, "launching pods or shuttles goes on to the world map");
        Check(button("RoyalTitlePermitWorker_CallShuttle") != null, "royal permits go on to a target");
        Check(option("Faction") == null && option("PassingShip") == null && option("TradeShip") != null, "comms calls open a conversation answer_dialog takes, but a trade ship's opens the trade window");
        Check(option("LordToil_BestowingCeremony_Wait") != null, "a bestowing ceremony opens the ritual window");
        Check(button("Command_Action") == null && option("Building_Door") == null, "ordinary code is not refused");

        object verbButton = forButton(new Command_VerbTarget { verb = new ModVerb() });
        Check(Field<string>(verbButton, "Mod") != null, "a mod's verb in a stock button is mod content");
    }

    private static void CheckHistoryWatch()
    {
        Type watcherType = mod.GetType("RiMCP.Read.HistoryWatcher", true);
        object watcher = Activator.CreateInstance(watcherType, true);
        object loss = Field<object>(watcher, "Loss");
        Archive archive = new Archive();
        Func<int, System.Collections.IList> arrivals = tick => (System.Collections.IList)watcherType.GetMethod("Look").Invoke(watcher, new object[] { archive, tick });
        Action<int> look = tick => arrivals(tick);
        Func<List<object>> entries = () => archive.ArchivablesListForReading.Select(each => Invoke("RiMCP.Read.HistoryEntry", "Of", each)).ToList();
        for (int i = 0; i < 200; i++) archive.Add(new FakeArchivable("Old_" + i, i));
        Check(arrivals(1000).Count == 0, "the first look reports nothing as arrived: what is there was there before");
        string read = HistoryCursor(HistoryPage(entries(), null, 20, "load-a", 0, 1000, loss));

        archive.Add(new FakeArchivable("New_0", 1000));
        System.Collections.IList came = arrivals(1000);
        Check(came.Count == 1 && ((IArchivable)came[0]).GetUniqueLoadID() == "New_0", "the next look reports what arrived since, for the notification lines");
        object one = HistoryPage(entries(), read, 300, "load-a", 0, 1000, loss);
        Check(archive.ArchivablesListForReading.All(each => each.GetUniqueLoadID() != "Old_0") && Field<int>(loss, "Unseen") < 0 && !Field<bool>(one, "Incomplete"),
            "an arrival that culls an entry already read is seen go, and the entries left show nothing else went");
        Check(HistoryIds(one, "Entries").SequenceEqual(new[] { "New_0" }), "the arrival is read: " + string.Join(",", HistoryIds(one, "Entries")));

        // More arrivals between two looks than the tab keeps: the game culls every older entry, and
        // one of the new ones before the watch sees it.
        string caughtUp = HistoryCursor(one);
        for (int i = 1; i <= 201; i++) archive.Add(new FakeArchivable("New_" + i, 1001));
        look(1001);
        Check(archive.ArchivablesListForReading.Count == 200, "the game keeps only its limit");
        Check(Field<bool>(HistoryPage(entries(), caughtUp, 300, "load-a", 0, 1001, loss), "Incomplete"), "a reader caught up before the burst is told entries may be missing");
        FieldInfo unseen = loss.GetType().GetField("Unseen");
        object flagged = unseen.GetValue(loss);
        unseen.SetValue(loss, -1);
        Check(!Field<bool>(HistoryPage(entries(), caughtUp, 300, "load-a", 0, 1001, loss), "Incomplete"), "every entry the watch saw go had been read, so only the unseen one makes the gap");
        unseen.SetValue(loss, flagged);

        string after = HistoryCursor(HistoryPage(entries(), null, 20, "load-a", 0, 1001, loss));
        look(1001);
        Check(!Field<bool>(HistoryPage(entries(), after, 300, "load-a", 0, 1001, loss), "Incomplete"), "a reader caught up after the burst is not told again while nothing changes");
    }

    private static void CheckLateAnswer()
    {
        Type runner = mod.GetType("RiMCP.Command.Interactions", true);
        runner.GetMethod("Reset", Static).Invoke(null, null);
        Type optionType = mod.GetType("RiMCP.Command.DialogOption", true);
        var fake = new FakeDialog();
        fake.Options.Add(new[] { "3", "2", "Later", null });
        object adapter = FakeAdapter(fake);
        // As in a node tree, an option's code is found by its place among the options showing now.
        FieldInfo callback = adapter.GetType().GetField("Callback");
        callback.SetValue(adapter, Typed(callback.FieldType, args => fake.Options[(int)optionType.GetField("Index").GetValue(args[0])] == null ? null : (Action)(() => { })));
        object dialog = runner.GetMethod("Start", Static).Invoke(null, new object[] { "answer_letter", "A letter", adapter, null, null });
        string id = Field<string>(dialog, "Id");
        string body = "{\"page\":" + Field<int>(dialog, "Page") + ",\"option\":\"3\"}";
        fake.Options.RemoveRange(1, 2);
        ExpectCommandError(409, () => Invoke("RiMCP.Command.DecisionCommandService", "AnswerDialog", Request("/v1/interactions/" + id + "/answer", "POST", body), Route("interactionId", id)));
        Check(fake.Chosen.Count == 0, "nothing is chosen");
        runner.GetMethod("Reset", Static).Invoke(null, null);
    }

    private static void CheckPressFailure()
    {
        Type targets = mod.GetType("RiMCP.Command.Targets", true);
        FieldInfo active = targets.GetField("Active", Static);
        FieldInfo cancel = targets.GetField("Cancel", Static);
        object savedActive = active.GetValue(null);
        object savedCancel = cancel.GetValue(null);
        Type runner = mod.GetType("RiMCP.Command.Interactions", true);
        runner.GetMethod("Reset", Static).Invoke(null, null);
        bool targeting = false;
        int cancels = 0;
        try
        {
            active.SetValue(null, (Func<bool>)(() => targeting));
            cancel.SetValue(null, (Action)(() => { targeting = false; cancels++; }));
            var fake = new FakeDialog();
            fake.OnChoose = option => { targeting = true; throw new InvalidOperationException("the option failed"); };
            object dialog = runner.GetMethod("Start", Static).Invoke(null, new object[] { "use_gizmo", "A box", FakeAdapter(fake), null, null });
            string id = Field<string>(dialog, "Id");
            Func<int, object> answer = page => Invoke("RiMCP.Command.DecisionCommandService", "AnswerDialog",
                Request("/v1/interactions/" + id + "/answer", "POST", "{\"page\":" + page + ",\"option\":\"1\"}"), Route("interactionId", id));
            int first = Field<int>(dialog, "Page");
            bool failed = false;
            try
            {
                answer(first);
            }
            catch (InvalidOperationException)
            {
                failed = true;
            }
            Check(failed, "the option's failure reaches the caller");
            Check(!targeting && cancels == 1, "targeting the failed press started is cancelled");
            int settled = Field<int>(dialog, "Page");
            Check(settled > first && Field<string>(dialog, "State") == "open", "the dialog is settled on a new page, so the failed answer is not taken for the player's");

            targeting = true;
            ExpectCommandError(409, () => answer(settled));
            Check(fake.Chosen.Count == 1 && Field<int>(dialog, "Page") == settled && cancels == 1, "while the player targets, nothing runs and their targeting is left alone");
        }
        finally
        {
            active.SetValue(null, savedActive);
            cancel.SetValue(null, savedCancel);
            runner.GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckComposedAudit()
    {
        const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        MethodInfo withAbility = mod.GetType("RiMCP.Command.GameActions", true).GetMethod("ForButton", Static, null, new[] { typeof(Command), typeof(Ability) }, null);
        foreach (Type part in new[] { typeof(CompAbilityEffect_StartRitual), typeof(CompAbilityEffect_StartAnimaLinking) })
        {
            Ability ability = (Ability)FormatterServices.GetUninitializedObject(typeof(Ability));
            ability.comps = new List<AbilityComp> { (AbilityComp)FormatterServices.GetUninitializedObject(part) };
            VerbTracker verbs = (VerbTracker)FormatterServices.GetUninitializedObject(typeof(VerbTracker));
            typeof(VerbTracker).GetField("verbs", Fields).SetValue(verbs, new List<Verb>());
            typeof(Ability).GetField("verbTracker", Fields).SetValue(ability, verbs);
            object ritual = withAbility.Invoke(null, new object[] { new Command_Action(), ability });
            Check(Field<string>(ritual, "Mod") == null && Field<string>(ritual, "Unsupported") != null, "a button whose ability has a part (" + part.Name + ") that opens the ritual window is refused");
        }

        CompSealable sealable = (CompSealable)FormatterServices.GetUninitializedObject(typeof(CompSealable));
        object seal = forButton(new Command_Action { action = (Action)Delegate.CreateDelegate(typeof(Action), sealable, "Seal") });
        Check(Field<string>(seal, "Mod") == null && Field<string>(seal, "Unsupported") == null && Field<bool>(seal, "Targets"), "an action button running a sealable's code is pressed with the target asked for, checked by the game's targeting");
        foreach (string name in (HashSet<string>)mod.GetType("RiMCP.Command.GameActions", true).GetField("TargetingOrigins", Static).GetValue(null))
        {
            Check(typeof(Designator).Assembly.GetType("RimWorld." + name) != null, name + " must be a game type");
        }
        CompAssignableToPawn_Bed bed = (CompAssignableToPawn_Bed)FormatterServices.GetUninitializedObject(typeof(CompAssignableToPawn_Bed));
        object assign = forButton(new Command_Action { action = (Action)Delegate.CreateDelegate(typeof(Action), bed, "PostExposeData") });
        Check(Field<string>(assign, "Mod") == null && Field<string>(assign, "Unsupported") != null, "an action button running a bed's owner code is refused by its base type's entry");

        Faction faction = (Faction)FormatterServices.GetUninitializedObject(typeof(Faction));
        FloatMenuOption call = (FloatMenuOption)FormatterServices.GetUninitializedObject(typeof(FloatMenuOption));
        call.action = (Action)Delegate.CreateDelegate(typeof(Action), faction, "RemoveAllRelations");
        object comms = Invoke("RiMCP.Command.GameActions", "ForOption", new FloatMenuOptionProvider_FromThing(), call, null);
        Check(Field<string>(comms, "Mod") == null && Field<string>(comms, "Unsupported") == null, "a thing's option running a faction's code, a comms call, is allowed: its conversation is answered with answer_dialog");

        Check(Field<string>(forButton(new Command_Action { action = Log.Clear }), "Unsupported") == null, "an ordinary game button is not refused");

        Building_GeneAssembler assembler = (Building_GeneAssembler)FormatterServices.GetUninitializedObject(typeof(Building_GeneAssembler));
        Action reset = (Action)Delegate.CreateDelegate(typeof(Action), assembler, typeof(Building_GeneAssembler).GetMethod("Reset", BindingFlags.Instance | BindingFlags.NonPublic));
        string recombine = Field<string>(forButton(new Command_Action { action = reset, defaultLabel = "Recombine".Translate() + "..." }), "Unsupported");
        Check(recombine != null && recombine.Contains("create_xenogerm"), "the gene assembler's Recombine button points at create_xenogerm: " + recombine);
        Check(Field<string>(forButton(new Command_Action { action = reset, defaultLabel = "Cancel" }), "Unsupported") == null, "the gene assembler's other buttons are not refused");
    }

    private static void CheckAgentLogEntries()
    {
        object[] none = new object[0];
        LogCall("Reset");
        try
        {
            LogCall("Begin", "set_pawn_drafted", "Codex 3f2a");
            LogCall("About", "Draft Big", none);
            LogCall("Done", "Drafted Big", none);
            LogCall("End", 200, null, (bool?)true);
            object drafted = LogEntries().Last();
            Check(Field<string>(drafted, "Outcome") == "done" && Field<string>(drafted, "Line") == "Drafted Big" && Field<string>(drafted, "Client") == "Codex 3f2a", "a change is one entry with its client: " + Describe(drafted));

            LogCall("Begin", "set_pawn_drafted", null);
            LogCall("Replayed");
            LogCall("End", 200, null, (bool?)false);
            Check(LogEntries().Count == 1, "a retry answered from its receipt adds nothing");

            LogCall("Begin", "set_pawn_work_priority", null);
            LogCall("About", "Set Big's Mining to 1", none);
            LogCall("End", 409, "Pawn cannot do this work type.", null);
            object refused = LogEntries().Last();
            Check(Field<string>(refused, "Outcome") == "refused" && Field<string>(refused, "Line") == "Set Big's Mining to 1" && Field<string>(refused, "Detail") == "Pawn cannot do this work type.", "a refusal names what was asked and why: " + Describe(refused));

            LogCall("Begin", "use_gizmo", null);
            LogCall("About", "Big: Fire", none);
            LogCall("Done", "Big: Fire", none);
            LogCall("End", 500, "NullReferenceException: broken", null);
            object failed = LogEntries().Last();
            Check(Field<string>(failed, "Outcome") == "failed" && Field<string>(failed, "Line") == "Big: Fire" && Field<string>(failed, "Detail").Contains("may have partly run"), "a failure is not a refusal, and may have partly run: " + Describe(failed));

            int before = LogEntries().Count;
            LogCall("Begin", "designate", null);
            LogCall("End", 503, "RimWorld is loading.", null);
            Check(LogEntries().Count == before, "a busy game adds nothing");

            LogCall("Begin", "place_blueprint", null);
            LogCall("Counted", "Placed 9 wall blueprints", "Place wall", 9, 0, 3, "Blocked by a wall.", none);
            LogCall("End", 200, null, (bool?)true);
            object partly = LogEntries().Last();
            Check(Field<string>(partly, "Outcome") == "partlyDone" && Field<string>(partly, "Line") == "Placed 9 wall blueprints; 3 rejected" && Field<string>(partly, "Detail").Contains("Blocked by a wall."), "a partial batch says what was applied and what was rejected: " + Describe(partly));

            LogCall("Begin", "place_blueprint", null);
            LogCall("Counted", "Placed 0 wall blueprints", "Place wall", 0, 0, 2, "Blocked.", none);
            LogCall("End", 200, null, (bool?)false);
            object allRejected = LogEntries().Last();
            Check(Field<string>(allRejected, "Outcome") == "refused" && Field<string>(allRejected, "Line") == "Place wall", "a batch that answered normally but applied nothing is refused: " + Describe(allRejected));

            LogCall("Begin", "set_game_speed", null);
            LogCall("End", 200, null, (bool?)false);
            object quiet = LogEntries().Last();
            Check(Field<string>(quiet, "Outcome") == "noChange", "a call that changed nothing says so: " + Describe(quiet));

            for (int i = 0; i < 210; i++)
            {
                LogCall("Begin", "set_game_speed", null);
                LogCall("Done", "Set the speed " + i, none);
                LogCall("End", 200, null, (bool?)true);
            }
            Check(LogEntries().Count == (int)AgentLogType().GetField("MaxEntries").GetValue(null), "the log keeps only its newest entries");

            Check((string)Invoke("RiMCP.Bridge.AgentClients", "Describe", "codex-mcp-client", "3f2a") == "Codex 3f2a" && (string)Invoke("RiMCP.Bridge.AgentClients", "Describe", "my\nclient", null) == "myclient", "clients are named plainly");
        }
        finally
        {
            LogCall("Reset");
        }
    }

    private static void CheckAgentLogPending()
    {
        object[] none = new object[0];
        LogCall("Reset");
        Runner().GetMethod("Reset", Static).Invoke(null, null);
        Type interactions = mod.GetType("RiMCP.Command.Interactions", true);
        interactions.GetMethod("Reset", Static).Invoke(null, null);
        try
        {
            List<string> steps = new List<string>();
            LogCall("Begin", "save_game", null);
            LogCall("Expect", "Save as 'Colony 3'", "Saved as 'Colony 3'", none);
            object saving = StartOperation("save_game", "gameSetup", null, null, _ => TwoSteps(steps));
            LogCall("WaitFor", OperationId(saving), null);
            LogCall("End", 200, null, (bool?)true);
            object save = LogEntries().Last();
            Check(Field<string>(save, "Outcome") == "pending" && Field<string>(save, "Line") == "Save as 'Colony 3'", "an operation's entry waits: " + Describe(save));
            for (int i = 0; i < 5 && OperationState(saving) != "succeeded"; i++)
            {
                RunnerUpdate();
            }
            Check(Field<string>(save, "Outcome") == "done" && Field<string>(save, "Line") == "Saved as 'Colony 3'", "it finishes in place when the operation does, without polling: " + Describe(save));

            LogCall("Begin", "load_game", null);
            LogCall("Expect", "Load 'Colony 3'", "Loaded 'Colony 3'", none);
            object loading = StartOperation("load_game", "gameSetup", null, null, _ => TwoSteps(steps));
            LogCall("WaitFor", OperationId(loading), null);
            LogCall("End", 200, null, (bool?)true);
            Runner().GetMethod("Cancel", Static).Invoke(null, new object[] { loading, "Stopped by the agent." });
            object load = LogEntries().Last();
            Check(Field<string>(load, "Outcome") == "cancelled" && Field<string>(load, "Line") == "Load 'Colony 3'" && Field<string>(load, "Detail") == "Stopped by the agent.", "a cancelled operation's entry says so: " + Describe(load));

            object game = new object();
            object run = AdvanceRun(game, Observation(game, 100, TimeSpeed.Superfast), id: 7);
            LogCall("Begin", "advance_time", null);
            LogCall("Done", "Running time for 1 hour", none);
            LogCall("WaitFor", "advance-7", null);
            LogCall("End", 200, null, (bool?)true);
            object advance = LogEntries().Last();
            run.GetType().GetMethod("End").Invoke(run, new object[] { "stopped", "hostiles", 100 + 575 });
            Check(Field<string>(advance, "Outcome") == "done" && Field<string>(advance, "Line") == "Advanced 14 minutes; stopped for hostiles", "an advance's entry ends with what happened: " + Describe(advance));

            object finishedEarly = AdvanceRun(game, Observation(game, 200, TimeSpeed.Superfast), id: 8);
            LogCall("Begin", "advance_time", null);
            LogCall("Done", "Running time for 1 hour", none);
            LogCall("WaitFor", "advance-8", null);
            finishedEarly.GetType().GetMethod("End").Invoke(finishedEarly, new object[] { "completed", "completed", 200 + 2500 });
            LogCall("End", 200, null, (bool?)true);
            object early = LogEntries().Last();
            Check(Field<string>(early, "Outcome") == "done" && Field<string>(early, "Line") == "Advanced 1 hour", "work that ends before its call is recorded still finishes the entry: " + Describe(early));

            var fake = new FakeDialog();
            fake.OnChoose = id => fake.Open = false;
            object dialog = interactions.GetMethod("Start", Static).Invoke(null, new object[] { "use_gizmo", "For colonists", FakeAdapter(fake), null, null });
            LogCall("Begin", "use_gizmo", null);
            LogCall("Done", "Bed: For colonists", none);
            LogCall("WaitFor", Field<string>(dialog, "Id"), null);
            LogCall("End", 200, null, (bool?)true);
            object press = LogEntries().Last();
            Check(Field<string>(press, "Outcome") == "pending", "a press that opened a dialog waits for it: " + Describe(press));
            AnswerPage(dialog, Field<int>(dialog, "Page"), "1", null);
            Check(Field<string>(press, "Outcome") == "done" && Field<string>(press, "Detail") == "Answered.", "it finishes when the dialog is answered: " + Describe(press));

            var other = new FakeDialog { CanCancel = true };
            object closing = interactions.GetMethod("Start", Static).Invoke(null, new object[] { "use_gizmo", "For colonists", FakeAdapter(other), null, null });
            LogCall("Begin", "use_gizmo", null);
            LogCall("Done", "Bed: For colonists", none);
            LogCall("WaitFor", Field<string>(closing, "Id"), null);
            LogCall("End", 200, null, (bool?)true);
            object cancelled = LogEntries().Last();
            Invoke("RiMCP.Command.Interactions", "Cancel", closing, Field<int>(closing, "Page"));
            Check(Field<string>(cancelled, "Outcome") == "cancelled", "a dialog closed without an answer cancels its entry: " + Describe(cancelled));
        }
        finally
        {
            LogCall("Reset");
            Runner().GetMethod("Reset", Static).Invoke(null, null);
            interactions.GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckAgentLogRouter()
    {
        Type interactions = mod.GetType("RiMCP.Command.Interactions", true);
        interactions.GetMethod("Reset", Static).Invoke(null, null);
        LogCall("Reset");
        EventInfo recorded = AgentLogType().GetEvent("Recorded", Static);
        Delegate failing = Typed(recorded.EventHandlerType, args => { throw new InvalidOperationException("a listener broke"); });
        recorded.AddEventHandler(null, failing);
        SetAccess("full", AllGroups());
        try
        {
            var fake = new FakeDialog();
            object dialog = interactions.GetMethod("Start", Static).Invoke(null, new object[] { "answer_letter", "A letter", FakeAdapter(fake), null, null });
            string id = Field<string>(dialog, "Id");
            int page = Field<int>(dialog, "Page");
            Func<string, object> send = body => mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static).Invoke(null, new[] {
                Activator.CreateInstance(mod.GetType("RiMCP.Bridge.BridgeRequest", true), new object[] { "POST", new Uri("http://127.0.0.1/v1/interactions/" + id + "/answer"), body, "Claude Code 9e1c" }) });
            Func<object, int> status = response => (int)response.GetType().GetField("StatusCode").GetValue(response);
            string answer = "{\"page\":" + page + ",\"option\":\"1\",\"requestId\":\"log-1\"}";
            object first = send(answer);
            Check(status(first) == 200 && fake.Chosen.Count == 1, "the answer runs, though a listener of the log fails");
            List<object> entries = LogEntries();
            Check(entries.Count == 1 && Field<string>(entries[0], "Line") == "Answered \"Yes\" (A letter)" && Field<string>(entries[0], "Client") == "Claude Code 9e1c" && Field<string>(entries[0], "Tool") == "answer_dialog", "the answer is one entry with its client: " + string.Join(" | ", entries.Select(Describe).ToArray()));
            send(answer);
            Check(LogEntries().Count == 1 && fake.Chosen.Count == 1, "its retry adds nothing");
            object stale = send("{\"page\":" + page + ",\"option\":\"2\"}");
            object refused = LogEntries().Last();
            Check(status(stale) == 409 && Field<string>(refused, "Outcome") == "refused" && Field<string>(refused, "Line") == "Answer 'A letter'", "a refused answer is logged with what was asked: " + Describe(refused));
            object read = mod.GetType("RiMCP.Bridge.BridgeRouter", true).GetMethod("Handle", Static).Invoke(null, new[] { Request("/v1/agent-log?limit=1") });
            var json = Json.Deserialize<Dictionary<string, object>>((string)read.GetType().GetField("Body").GetValue(read));
            Check(((ArrayList)json["entries"]).Count == 1 && (string)((Dictionary<string, object>)((ArrayList)json["entries"])[0])["outcome"] == "refused", "the log reads back newest first");
        }
        finally
        {
            recorded.RemoveEventHandler(null, failing);
            LogCall("Reset");
            interactions.GetMethod("Reset", Static).Invoke(null, null);
        }
    }

    private static void CheckNotes()
    {
        Type limits = mod.GetType("RiMCP.Command.NoteLimits", true);
        Func<string, int, bool, DateTime, string> refusal = (load, day, attention, now) => (string)limits.GetMethod("Refusal", Static).Invoke(null, new object[] { load, day, attention, now });
        Action<string, int, bool, DateTime> use = (load, day, attention, now) => limits.GetMethod("Use", Static).Invoke(null, new object[] { load, day, attention, now });
        limits.GetMethod("Reset", Static).Invoke(null, null);
        LogCall("Reset");
        try
        {
            DateTime start = new DateTime(2026, 10, 28, 12, 0, 0, DateTimeKind.Utc);
            Check(refusal("load-a", 3, false, start) == null, "a first note is allowed");
            use("load-a", 3, false, start);
            string soon = refusal("load-b", 3, false, start.AddSeconds(4));
            Check(soon != null && soon.Contains("6 seconds"), "the next within 10 seconds of real time is refused, across loads: " + soon);
            Check(refusal("load-a", 3, false, start.AddSeconds(10)) == null, "after 10 seconds it is allowed");

            DateTime later = start;
            for (int i = 0; i < 3; i++)
            {
                later = later.AddSeconds(11);
                Check(refusal("load-a", 3, true, later) == null, "letter " + (i + 1) + " of the day is allowed");
                use("load-a", 3, true, later);
            }
            later = later.AddSeconds(11);
            Check(refusal("load-a", 3, true, later) != null, "a fourth letter the same in-game day is refused");
            Check(refusal("load-a", 3, false, later) == null, "a plain note still is not");
            Check(refusal("load-a", 4, true, later) == null && refusal("load-b", 3, true, later) == null, "the next in-game day, or another loaded game, has its own allowance");

            object[] none = new object[0];
            LogCall("Begin", "tell_player", "Codex 3f2a");
            LogCall("About", "Tell the player: \"Building a freezer\"", none);
            LogCall("Note", "Building a freezer", false, none);
            LogCall("End", 200, null, (bool?)true);
            object note = LogEntries().Last();
            Check(Field<bool>(note, "Note") && Field<string>(note, "Line") == "\"Building a freezer\"" && Field<string>(note, "Text") == "Building a freezer", "a note is logged as the agent's words: " + Describe(note));
            LogCall("Begin", "tell_player", "Codex 3f2a");
            LogCall("About", "Tell the player: \"Again\"", none);
            LogCall("End", 429, "One note every 10 seconds.", null);
            object limited = LogEntries().Last();
            Check(!Field<bool>(limited, "Note") && Field<string>(limited, "Outcome") == "refused", "a note over a limit is refused and shows nothing: " + Describe(limited));

            object noGame = Invoke("RiMCP.Bridge.BridgeRouter", "Handle", Request("/v1/notes", "POST", "{\"text\":\"Hello\"}"));
            Check((int)noGame.GetType().GetField("StatusCode").GetValue(noGame) == 409 && Field<string>(LogEntries().Last(), "Line") == "Tell the player: \"Hello\"", "a note needs a loaded game, and the refusal is logged with what was said");
            object tooLong = Invoke("RiMCP.Bridge.BridgeRouter", "Handle", Request("/v1/notes", "POST", "{\"text\":\"" + new string('a', 281) + "\"}"));
            Check((int)tooLong.GetType().GetField("StatusCode").GetValue(tooLong) == 400, "a note over 280 characters is refused");
        }
        finally
        {
            limits.GetMethod("Reset", Static).Invoke(null, null);
            LogCall("Reset");
        }
    }
}
