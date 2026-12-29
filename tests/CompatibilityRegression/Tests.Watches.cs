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

// Watches and notification lines.
internal static partial class Program
{
    private static void WatchesTests()
    {
        Test("the agent reference ships beside the mod, its index and links resolve, and it quotes no game sentence at length", () =>
        {
            string folder = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(modPath), "..", "Docs", "agent-reference"));
            string index = Path.Combine(folder, "README.md");
            Check(File.Exists(index), "the reference index is at " + index);
            string[] files = Directory.GetFiles(folder, "*.md").Select(Path.GetFileName).ToArray();
            string indexText = File.ReadAllText(index);
            string[] unlisted = files.Where(name => name != "README.md" && !indexText.Contains("(" + name + ")")).ToArray();
            Check(unlisted.Length == 0, "the index lists every file: missing " + string.Join(", ", unlisted));
            // Every relative Markdown link, in the reference and in the skill, names a file that exists.
            string skill = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(modPath), "..", "Skills", "rimcp-events", "SKILL.md"));
            List<string> broken = new List<string>();
            foreach (string file in files.Select(name => Path.Combine(folder, name)).Concat(new[] { skill }))
            {
                foreach (System.Text.RegularExpressions.Match link in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(file), "\\]\\(([^)#:]+\\.md)(#[^)]*)?\\)"))
                {
                    if (!File.Exists(Path.Combine(Path.GetDirectoryName(file), link.Groups[1].Value)))
                    {
                        broken.Add(Path.GetFileName(file) + " -> " + link.Groups[1].Value);
                    }
                }
            }
            Check(broken.Count == 0, "links resolve: " + string.Join(", ", broken));
            // No run of 7 or more words the same as the game's English text (its Keyed and
            // DefInjected strings and Defs), so no on-screen sentence is quoted at length. Needs the
            // game's Data folder, which a reference-assembly build does not have.
            string data = Path.Combine(gameFolder, "Data");
            if (!Directory.Exists(data))
            {
                Console.WriteLine("  (no game Data folder at " + data + ": the quoting check is skipped)");
                return;
            }
            Func<string, string[]> words = text => System.Text.RegularExpressions.Regex.Matches(text.ToLowerInvariant(), "[a-z0-9']+").Cast<System.Text.RegularExpressions.Match>().Select(match => match.Value).ToArray();
            HashSet<string> grams = new HashSet<string>();
            IEnumerable<string> sources = Directory.GetDirectories(data).SelectMany(dlc => new[] { Path.Combine(dlc, "Languages", "English"), Path.Combine(dlc, "Defs") })
                .Where(Directory.Exists).SelectMany(dir => Directory.GetFiles(dir, "*.xml", SearchOption.AllDirectories));
            foreach (string source in sources)
            {
                foreach (System.Text.RegularExpressions.Match text in System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(source), ">([^<]{20,})<"))
                {
                    string[] w = words(System.Text.RegularExpressions.Regex.Replace(text.Groups[1].Value, "\\{[^}]*\\}|\\[[^\\]]*\\]", " "));
                    for (int i = 0; i + 7 <= w.Length; i++)
                    {
                        grams.Add(string.Join(" ", w, i, 7));
                    }
                }
            }
            List<string> quoted = new List<string>();
            foreach (string name in files)
            {
                foreach (string line in File.ReadAllLines(Path.Combine(folder, name)))
                {
                    string[] w = words(line);
                    for (int i = 0; i + 7 <= w.Length; i++)
                    {
                        if (grams.Contains(string.Join(" ", w, i, 7)))
                        {
                            quoted.Add(name + ": " + string.Join(" ", w, i, 7));
                            break;
                        }
                    }
                }
            }
            Check(quoted.Count == 0, "no 7-word run of the game's text: " + string.Join(" | ", quoted.Take(10)));
        });
        Test("the game-over letter is critical, and the work types that take emergency work first follow the game's rule", () =>
        {
            Check((string)Invoke("RiMCP.Watch.NotificationFeed", "LetterSeverity", new LetterDef { defName = "GameEnded" }) == "critical", "the game-over letter is critical");
            // Pawn_WorkSettings.CacheWorkGiversInOrder: the best priority is taken over work types
            // with an ordinary giver; emergency givers in types at least that good come first.
            Func<string, bool, bool, WorkTypeDef> type = (name, ordinary, emergency) =>
            {
                WorkTypeDef def = new WorkTypeDef { defName = name, naturalPriority = 100 };
                def.workGiversByPriority = new List<WorkGiverDef>();
                if (ordinary) def.workGiversByPriority.Add(new WorkGiverDef { defName = name + "Work" });
                if (emergency) def.workGiversByPriority.Add(new WorkGiverDef { defName = name + "Emergency", emergency = true });
                return def;
            };
            WorkTypeDef firefighter = type("Firefighter", true, true), doctor = type("Doctor", true, true), patient = type("Patient", false, true), hauling = type("Hauling", true, false);
            Dictionary<WorkTypeDef, int> priority = new Dictionary<WorkTypeDef, int> { { firefighter, 2 }, { doctor, 3 }, { patient, 4 }, { hauling, 1 } };
            Func<List<WorkTypeDef>> urgent = () => ((IEnumerable<WorkTypeDef>)mod.GetType("RiMCP.Read.WorkReadService", true).GetMethod("Urgent", Static).Invoke(null, new object[] { priority.Keys.ToList(), (Func<WorkTypeDef, int>)(def => priority[def]) })).ToList();
            Check(urgent().Count == 0, "hauling at 1 is the best: no emergency work at 2 or worse comes first");
            priority[hauling] = 3;
            Check(urgent().Select(def => def.defName).SequenceEqual(new[] { "Firefighter" }), "firefighting at 2, as good as the best, comes first; doctoring at 3 does not: " + string.Join(",", urgent().Select(def => def.defName)));
            priority[hauling] = 4;
            priority[firefighter] = 4;
            Check(urgent().Select(def => def.defName).SequenceEqual(new[] { "Doctor" }), "doctoring at 3, the best ordinary priority, comes first; firefighting at 4 waits: " + string.Join(",", urgent().Select(def => def.defName)));
            priority[doctor] = 4;
            Check(urgent().Count == 3, "all at 4 with the best at 4: every emergency type comes first: " + string.Join(",", urgent().Select(def => def.defName)));
        });
        Test("the rimcp-events skill ships with the mod, parses, and names only tools and fields the mod has", () =>
        {
            string skill = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(modPath), "..", "Skills", "rimcp-events", "SKILL.md"));
            Check(File.Exists(skill), "the skill is at " + skill);
            string text = File.ReadAllText(skill).Replace("\r\n", "\n");
            // Agent Skills frontmatter: name (its folder's name, lowercase and hyphens) and description.
            Check(text.StartsWith("---\n"), "the skill starts with YAML frontmatter");
            int end = text.IndexOf("\n---\n", 4, StringComparison.Ordinal);
            Check(end > 0, "the frontmatter is closed");
            Dictionary<string, string> front = text.Substring(4, end - 4).Split('\n').Where(line => line.Contains(':'))
                .ToDictionary(line => line.Substring(0, line.IndexOf(':')).Trim(), line => line.Substring(line.IndexOf(':') + 1).Trim());
            Check(front.ContainsKey("name") && front["name"] == "rimcp-events", "name is the folder's name");
            Check(front.ContainsKey("description") && front["description"].Length > 50 && front["description"].Length <= 1024, "description says when to use it, within 1024 characters");
            // Every inline code identifier outside code blocks: a tool name (with an underscore) is a
            // tool in the manifest; any other is a string literal of the mod (a field, line type,
            // event or value the feed writes), so a renamed field cannot leave the skill stale.
            byte[] dll = File.ReadAllBytes(modPath);
            Func<string, bool> literal = word =>
            {
                byte[] chars = System.Text.Encoding.Unicode.GetBytes(word);
                byte[] entry = new byte[chars.Length + 1];
                entry[0] = (byte)(chars.Length + 1);
                Array.Copy(chars, 0, entry, 1, chars.Length);
                for (int i = 0; i + entry.Length < dll.Length; i++)
                {
                    int j = 0;
                    while (j < entry.Length && dll[i + j] == entry[j])
                    {
                        j++;
                    }
                    if (j == entry.Length && dll[i + j] <= 1)
                    {
                        return true;
                    }
                }
                return false;
            };
            string body = System.Text.RegularExpressions.Regex.Replace(text.Substring(end + 5), "```.*?```", "", System.Text.RegularExpressions.RegexOptions.Singleline);
            string[] words = System.Text.RegularExpressions.Regex.Matches(body, "`([A-Za-z][A-Za-z0-9_]*)`").Cast<System.Text.RegularExpressions.Match>().Select(match => match.Groups[1].Value).Distinct().ToArray();
            Check(words.Length > 40, "the check reads the skill's names: " + words.Length);
            string[] tools = ((IEnumerable)mod.GetType("RiMCP.Shared.ToolManifest", true).GetProperty("McpTools", Static).GetValue(null)).Cast<object>().Select(tool => Field<string>(tool, "Name")).ToArray();
            string[] stale = words.Where(word => word.Contains('_') ? !tools.Contains(word) : !literal(word)).ToArray();
            Check(stale.Length == 0, "every tool and field the skill names exists: missing " + string.Join(", ", stale));
        });
        Test("watches refuse conditions that could never fire, compare as declared, and log one JSON line each to their own file", () =>
        {
            Type service = mod.GetType("RiMCP.Watch.WatchService", true);
            Type bodyType = service.GetNestedType("Body", BindingFlags.NonPublic | BindingFlags.Public);
            MethodInfo build = service.GetMethod("Build", Static);
            Func<string, object> body = json =>
            {
                var serializer = new System.Runtime.Serialization.Json.DataContractJsonSerializer(bodyType);
                using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json)))
                    return serializer.ReadObject(stream);
            };
            foreach (string bad in new[]
            {
                "{\"kind\":\"weather\",\"field\":\"x\"}",
                "{\"kind\":\"pawn\",\"field\":\"happiness\",\"op\":\"lt\",\"value\":\"30\"}",
                "{\"kind\":\"pawn\",\"field\":\"mood\",\"op\":\"lt\",\"value\":\"low\"}",
                "{\"kind\":\"pawn\",\"field\":\"job\",\"op\":\"lt\",\"value\":\"Sow\"}",
                "{\"kind\":\"pawn\",\"field\":\"downed\",\"value\":\"maybe\"}",
                "{\"kind\":\"pawn\",\"field\":\"mood\",\"op\":\"changes\",\"holdHours\":2}",
                "{\"kind\":\"letter\",\"field\":\"arrives\",\"holdHours\":2}",
                "{\"kind\":\"pawn\",\"field\":\"mood\",\"op\":\"lt\",\"value\":\"30\",\"mode\":\"sometimes\"}"
            })
            {
                ExpectCommandError(400, () => { try { build.Invoke(null, new object[] { body(bad), null }); } catch (TargetInvocationException ex) { throw ex.InnerException; } });
            }
            Type watchType = mod.GetType("RiMCP.Watch.Watch", true);
            Type fieldType = mod.GetType("RiMCP.Watch.WatchField", true);
            Type kinds = mod.GetType("RiMCP.Watch.ValueKind", true);
            MethodInfo holds = mod.GetType("RiMCP.Watch.WatchEval", true).GetMethod("Holds", Static);
            Func<string, string, string, object, bool> test = (kind, op, value, now) =>
            {
                object watch = Activator.CreateInstance(watchType);
                watchType.GetField("Field").SetValue(watch, Activator.CreateInstance(fieldType, "f", Enum.Parse(kinds, kind), "help"));
                watchType.GetField("Op").SetValue(watch, op);
                watchType.GetField("Value").SetValue(watch, value);
                return (bool)holds.Invoke(null, new[] { watch, now });
            };
            Check(test("Number", "lt", "30", 25.5f) && !test("Number", "lt", "30", 30f) && test("Number", "ge", "1", 1) && test("Number", "gt", "0", 2), "number fields compare as numbers");
            Check(test("Flag", "eq", "true", true) && !test("Flag", "eq", "true", false) && test("Flag", "ne", "true", false), "flag fields compare as true or false");
            Check(test("Text", "eq", "Sow", "sow") && test("Text", "ne", "Sow", "Harvest"), "text fields compare without case");
            Check(!test("Number", "lt", "30", null), "a value that cannot be read does not hold");

            Type log = mod.GetType("RiMCP.Watch.WatchLog", true);
            string folder = Path.Combine(Path.GetTempPath(), "rimcp-watch-" + Guid.NewGuid().ToString("N"));
            log.GetMethod("UseFolder", Static).Invoke(null, new object[] { folder });
            long first = (long)log.GetMethod("Write", Static).Invoke(null, new object[] { "fired", new Dictionary<string, object> { { "watchId", "w1" }, { "now", 12.5f } } });
            log.GetMethod("Write", Static).Invoke(null, new object[] { "gameLoaded", new Dictionary<string, object> { { "loadId", "x-2" } } });
            log.GetMethod("Flush", Static).Invoke(null, new object[] { 3000 });
            Thread.Sleep(300);
            string[] lines = File.ReadAllLines(Path.Combine(folder, "watch-events.jsonl"));
            Check(lines.Length == 2 && lines[0].StartsWith("{\"seq\":" + first) && lines[0].Contains("\"type\":\"fired\"") && lines[0].Contains("\"watchId\":\"w1\"") && lines[1].Contains("\"gameLoaded\""), "each event is one JSON line in the watch log: " + string.Join(" | ", lines));
            object[] args = { first, null, 50, false };
            var after = (System.Collections.IList)log.GetMethod("Since", Static).Invoke(null, args);
            Check(after.Count == 1 && !(bool)args[3], "list_watch_events returns the lines after the cursor");
            object[] stale = { first, "another-run", 50, false };
            log.GetMethod("Since", Static).Invoke(null, stale);
            Check((bool)stale[3], "a cursor from another run of the game is reset");
            Directory.Delete(folder, true);
        });
        Test("notification lines carry the game's own severity and follow the kinds and minimum set", () =>
        {
            Type feed = mod.GetType("RiMCP.Watch.NotificationFeed", true);
            Func<string, object[], object> call = (name, args) => feed.GetMethod(name, Static).Invoke(null, args);
            Func<string, AutomaticPauseMode, string> letter = (defName, pause) => (string)call("LetterSeverity", new object[] { new LetterDef { defName = defName, pauseMode = pause } });
            Check(letter("ThreatBig", AutomaticPauseMode.MajorThreat) == "critical" && letter("Bossgroup", AutomaticPauseMode.MajorThreat) == "critical", "a letter that pauses for a major threat is critical");
            Check(letter("ThreatSmall", AutomaticPauseMode.AnyThreat) == "high", "a small threat is high");
            Check(letter("Death", AutomaticPauseMode.Never) == "medium" && letter("NegativeEvent", AutomaticPauseMode.Never) == "medium", "death and negative events are medium");
            Check(letter("PositiveEvent", AutomaticPauseMode.Never) == "low" && (string)call("LetterSeverity", new object[] { null }) == "low", "the rest are low");
            Func<string, string> message = defName => (string)call("MessageSeverity", new object[] { new MessageTypeDef { defName = defName } });
            Check(message("ThreatBig") == "critical" && message("ThreatSmall") == "high" && message("PawnDeath") == "high" && message("NegativeHealthEvent") == "medium" && message("RejectInput") == "low" && message("TaskCompletion") == "low", "messages map by their type");
            Check((string)call("AlertSeverity", new object[] { AlertPriority.Critical }) == "critical" && (string)call("AlertSeverity", new object[] { AlertPriority.High }) == "high" && (string)call("AlertSeverity", new object[] { AlertPriority.Medium }) == "medium", "alerts map by their priority");
            Check((string)call("Severity", new object[] { " HIGH " }) == "high" && call("Severity", new object[] { "urgent" }) == null, "a minimum severity is one of the four");

            Type modType = mod.GetType("RiMCP.RiMCPMod", true);
            FieldInfo settingsField = modType.GetField("Settings", Static);
            object saved = settingsField.GetValue(null);
            try
            {
                MethodInfo on = feed.GetMethod("On", Static);
                settingsField.SetValue(null, null);
                Check((bool)on.Invoke(null, new object[] { "message", "low" }), "with no settings every notification is written");
                object settings = Activator.CreateInstance(mod.GetType("RiMCP.Settings.RiMCPSettings", true));
                settings.GetType().GetField("NotifyMessages").SetValue(settings, false);
                settings.GetType().GetField("NotifyMinSeverity").SetValue(settings, "high");
                settingsField.SetValue(null, settings);
                Check(!(bool)on.Invoke(null, new object[] { "message", "critical" }), "a kind turned off writes nothing");
                Check(!(bool)on.Invoke(null, new object[] { "alert", "medium" }) && (bool)on.Invoke(null, new object[] { "alert", "high" }) && (bool)on.Invoke(null, new object[] { "letter", "critical" }), "lines below the minimum are left out");
            }
            finally
            {
                settingsField.SetValue(null, saved);
            }
            Check(Tool("set_notifications") != null && Field<string>(Tool("set_notifications"), "PathTemplate") == "/v1/watches/notifications", "set_notifications is registered");
        });
        Test("alert lines wait out a hold, sum up flapping, and say when one alert hands its culprits to another", () =>
        {
            Type filterType = mod.GetType("RiMCP.Watch.AlertFilter", true);
            Type obsType = mod.GetType("RiMCP.Watch.AlertObs", true);
            Func<int, int, bool, object> make = (hold, gap, raw) =>
            {
                object made = Activator.CreateInstance(filterType, true);
                filterType.GetField("HoldTicks").SetValue(made, hold);
                filterType.GetField("GapTicks").SetValue(made, gap);
                filterType.GetField("Raw").SetValue(made, raw);
                return made;
            };
            Func<string, int, string, object> alert = (key, priority, culprit) =>
            {
                object obs = Activator.CreateInstance(obsType, true);
                obsType.GetField("Key").SetValue(obs, key);
                obsType.GetField("Type").SetValue(obs, key);
                obsType.GetField("Label").SetValue(obs, key);
                obsType.GetField("Priority").SetValue(obs, priority);
                obsType.GetField("Culprits").SetValue(obs, new HashSet<string> { culprit });
                return obs;
            };
            Func<object, int, int, object[], List<string>> step = (filter, tick, frame, showing) =>
            {
                IList list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(obsType));
                foreach (object each in showing) list.Add(each);
                var lines = (IList)filterType.GetMethod("Step").Invoke(filter, new object[] { tick, frame, list });
                return lines.Cast<object>().Select(line => Field<string>(line, "Event") + ":" + Field<object>(line, "Alert").GetType().GetField("Key").GetValue(Field<object>(line, "Alert"))
                    + (Field<int>(line, "Appearances") > 0 ? "x" + Field<int>(line, "Appearances") : "") + (Field<int>(line, "Brief") > 0 ? " brief" + Field<int>(line, "Brief") : "")
                    + (Field<object>(line, "From") == null ? "" : " from " + Field<object>(line, "From").GetType().GetField("Key").GetValue(Field<object>(line, "From")))).ToList();
            };
            object low = alert("LowFood", 0, "map");
            object f = make(417, 2500, false);
            Check(step(f, 0, 0, new[] { low }).Count == 0 && step(f, 200, 200, new[] { low }).Count == 0, "an alert is not written before the hold");
            Check(step(f, 230, 230, new object[0]).Count == 0, "one that clears before the hold is never written, nor its clearing");
            Check(step(f, 300, 300, new[] { low }).Count == 0, "back again, its hold starts over");
            List<string> held = step(f, 717, 717, new[] { low });
            Check(held.SequenceEqual(new[] { "appeared:LowFood brief1" }), "written once it has shown for the hold, counting the brief showing: " + string.Join(",", held));

            object raid = alert("Raid", 2, "raider");
            Check(step(make(417, 2500, false), 0, 0, new[] { raid }).SequenceEqual(new[] { "appeared:Raid" }), "a critical alert skips the hold");

            List<string> cleared = step(f, 1000, 1000, new object[0]).Concat(step(f, 1000, 1040, new object[0])).ToList();
            Check(cleared.SequenceEqual(new[] { "cleared:LowFood" }), "a written alert that clears is written as cleared: " + string.Join(",", cleared));
            Check(step(f, 1500, 1500, new[] { low }).SequenceEqual(new[] { "flapping:LowFoodx2" }), "back within the gap, it is flapping");
            Check(step(f, 1600, 1600, new object[0]).Count == 0 && step(f, 1700, 1700, new[] { low }).Count == 0 && step(f, 1800, 1800, new[] { low }).Count == 0, "while flapping, its comings and goings are not written");
            List<string> steady = step(f, 4200, 4200, new[] { low });
            Check(steady.SequenceEqual(new[] { "steady:LowFoodx3" }), "once it stays one way for the gap, one line says so with the count: " + string.Join(",", steady));

            object minor = alert("MinorBreakRisk", 1, "Kitten");
            object major = alert("MajorBreakRisk", 2, "Kitten");
            object g = make(417, 2500, false);
            step(g, 0, 0, new[] { minor });
            Check(step(g, 500, 500, new[] { minor }).SequenceEqual(new[] { "appeared:MinorBreakRisk" }), "minor break risk is written after the hold");
            Check(step(g, 600, 600, new[] { minor, major }).Count == 0, "major break risk for the same pawn waits a moment for minor to clear, critical or not");
            List<string> moved = step(g, 600, 610, new[] { major });
            Check(moved.SequenceEqual(new[] { "escalated:MajorBreakRisk from MinorBreakRisk" }), "the move is one line: " + string.Join(",", moved));
            Check(step(g, 700, 700, new[] { major }).Count == 0 && step(g, 700, 700, new[] { major }).Count == 0, "and neither is written again");
            List<string> back = step(g, 800, 800, new object[0]).Concat(step(g, 800, 805, new[] { minor })).ToList();
            Check(back.SequenceEqual(new[] { "deescalated:MinorBreakRisk from MajorBreakRisk" }), "back down is one line too: " + string.Join(",", back));

            object r = make(417, 2500, true);
            Check(step(r, 0, 0, new[] { low }).SequenceEqual(new[] { "appeared:LowFood" }) && step(r, 10, 10, new object[0]).SequenceEqual(new[] { "cleared:LowFood" }), "raw writes every add and removal at once");
        });
    }
}
