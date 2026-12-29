using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Settings;
using RiMCP.Shared;
using RiMCP.Util;
using UnityEngine;
using Verse;

namespace RiMCP
{
    public sealed class RiMCPMod : Mod
    {
        public static RiMCPSettings Settings;
        private static string modRootPath;

        // The agent reference shipped with the mod: its index of game-rules files.
        public static string AgentReferencePath
        {
            get { return modRootPath == null ? null : System.IO.Path.GetFullPath(System.IO.Path.Combine(modRootPath, "Docs", "agent-reference", "README.md")); }
        }

        // The rimcp-events skill shipped with the mod: how to read the watch log's lines.
        public static string EventsSkillPath
        {
            get { return modRootPath == null ? null : System.IO.Path.GetFullPath(System.IO.Path.Combine(modRootPath, "Skills", "rimcp-events", "SKILL.md")); }
        }

        public RiMCPMod(ModContentPack content) : base(content)
        {
            modRootPath = content.RootDir;
            Settings = GetSettings<RiMCPSettings>();
            Settings.EnsureToken();
            BridgeRuntime.Configure(Settings);
            RiMCPUnityDriver.EnsureStarted();
            BridgeRuntime.ApplySettings();
            Util.BuildInfo.LogAtStartup();
        }

        public override string SettingsCategory()
        {
            return "RimMCP";
        }

        private enum SettingsTab
        {
            Connection,
            Access,
            Activity,
            Safety
        }

        private const float HeaderHeight = 34f;
        private const float TabHeight = 30f;
        private const float GroupRowHeight = 30f;
        private const float ToolRowHeight = 46f;

        // Until an agent has made a request, the settings open on Connection; after that, on the
        // tab last used.
        private static SettingsTab? tab;
        private static string selectedGroup = ToolGroups.Observe;
        private static string search = "";
        private static Vector2 toolScroll;
        private static Vector2 activityScroll;
        private static string holdBuffer;
        private static string gapBuffer;

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Settings.EnsureToken();
            Settings.EnsureAccess();
            DoHeader(new Rect(inRect.x, inRect.y, inRect.width, HeaderHeight));
            Rect tabs = new Rect(inRect.x, inRect.y + HeaderHeight + 6f, inRect.width, TabHeight);
            DoTabs(tabs);
            Rect body = new Rect(inRect.x, tabs.yMax + 10f, inRect.width, inRect.yMax - tabs.yMax - 10f);
            switch (CurrentTab)
            {
                case SettingsTab.Access:
                    DoAccessTab(body);
                    break;
                case SettingsTab.Connection:
                    DoConnectionTab(body);
                    break;
                case SettingsTab.Activity:
                    DoActivityTab(body);
                    break;
                default:
                    DoSafetyTab(body);
                    break;
            }
            base.DoSettingsWindowContents(inRect);
        }

        private static SettingsTab CurrentTab
        {
            get
            {
                if (!tab.HasValue)
                {
                    tab = BridgeRuntime.LastRequestUtc.HasValue ? SettingsTab.Access : SettingsTab.Connection;
                }
                return tab.Value;
            }
        }

        // The status line and the master switch, Agents on or off. The window already shows the
        // mod's name above.
        private static void DoHeader(Rect rect)
        {
            Text.Font = GameFont.Small;
            string status = !Settings.BridgeEnabled ? "Agents are off"
                : !BridgeRuntime.IsRunning ? "Not running; see Activity"
                : "Running · " + BridgeRuntime.RecentClientCount + (BridgeRuntime.RecentClientCount == 1 ? " client" : " clients") + " · last request " + BridgeRuntime.LastRequestDescription;
            GUI.color = Settings.BridgeEnabled && BridgeRuntime.IsRunning ? new Color(0.55f, 0.85f, 0.55f) : Color.gray;
            LabelMiddle(new Rect(rect.x, rect.y, rect.width - 200f, rect.height), status);
            GUI.color = Color.white;
            bool enabled = Settings.BridgeEnabled;
            Widgets.CheckboxLabeled(new Rect(rect.xMax - 150f, rect.y + 5f, 150f, 24f), "Agents on", ref enabled);
            TooltipHandler.TipRegion(new Rect(rect.xMax - 150f, rect.y, 150f, rect.height), "The master switch. Off stops the bridge, so no agent can read or change anything, and a running advance or operation stops. Your access choices are kept.");
            if (enabled != Settings.BridgeEnabled)
            {
                Settings.BridgeEnabled = enabled;
                BridgeRuntime.ApplySettings();
            }
        }

        private static void DoTabs(Rect rect)
        {
            float x = rect.x;
            foreach (SettingsTab each in new[] { SettingsTab.Connection, SettingsTab.Access, SettingsTab.Activity, SettingsTab.Safety })
            {
                Rect button = new Rect(x, rect.y, 130f, rect.height);
                if (Button(button, each.ToString()))
                {
                    tab = each;
                }
                if (each == CurrentTab)
                {
                    Widgets.DrawBoxSolid(new Rect(button.x, button.yMax - 3f, button.width, 3f), new Color(0.85f, 0.85f, 0.85f));
                }
                x += button.width + 6f;
            }
            Widgets.DrawLineHorizontal(rect.x, rect.yMax + 2f, rect.width);
        }

        private static void DoAccessTab(Rect rect)
        {
            float y = rect.y;
            LabelMiddle(new Rect(rect.x, y, 110f, 30f), "Access level");
            float x = rect.x + 110f;
            foreach (string preset in AccessPresets.Named.Concat(new[] { AccessPresets.Custom }))
            {
                Rect button = new Rect(x, y, 128f, 30f);
                bool current = Settings.AccessPreset == preset;
                if (Button(button, AccessPresets.Label(preset), preset != AccessPresets.Custom) && preset != AccessPresets.Custom && !current)
                {
                    Settings.SetPreset(preset);
                    BridgeRuntime.ApplySettings();
                }
                if (current)
                {
                    Widgets.DrawBox(button, 2);
                }
                TooltipHandler.TipRegion(button, AccessPresets.Description(preset));
                x += button.width + 4f;
            }
            y += 36f;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), Settings.BridgeEnabled ? AccessPresets.Description(Settings.AccessPreset) : "Agents are off. Nothing runs until you turn them back on; these choices apply then.");
            GUI.color = Color.white;
            y += 30f;

            LabelMiddle(new Rect(rect.x, y, 60f, 28f), "Search");
            search = Widgets.TextField(new Rect(rect.x + 60f, y, 300f, 28f), search ?? "");
            if (!string.IsNullOrEmpty(search) && Button(new Rect(rect.x + 366f, y, 70f, 28f), "Clear"))
            {
                search = "";
            }
            y += 36f;

            float footer = 24f;
            Rect groups = new Rect(rect.x, y, 240f, rect.yMax - y - footer);
            Rect tools = new Rect(groups.xMax + 12f, y, rect.xMax - groups.xMax - 12f, groups.height);
            DoGroups(groups);
            DoTools(tools);

            List<ToolSpec> all = ToolManifest.McpTools.ToList();
            int on = all.Count(Settings.IsToolOn);
            GUI.color = Color.gray;
            Widgets.Label(new Rect(rect.x, rect.yMax - footer + 4f, rect.width, footer), on + " of " + all.Count + " tools on. Agents see only the tools that are on, so the list they load stays short.");
            GUI.color = Color.white;
        }

        // Each group with how many of its tools are on; its checkbox turns the whole group on or off.
        private static void DoGroups(Rect rect)
        {
            Widgets.DrawMenuSection(rect);
            Rect inner = rect.ContractedBy(4f);
            float y = inner.y;
            foreach (string group in ToolGroups.All)
            {
                List<ToolSpec> members = ToolManifest.McpTools.Where(spec => spec.Group == group).ToList();
                if (members.Count == 0)
                {
                    continue;
                }
                int on = members.Count(Settings.IsToolOn);
                Rect row = new Rect(inner.x, y, inner.width, GroupRowHeight);
                if (group == selectedGroup && string.IsNullOrEmpty(search))
                {
                    Widgets.DrawHighlightSelected(row);
                }
                Widgets.DrawHighlightIfMouseover(row);
                MultiCheckboxState state = on == members.Count ? MultiCheckboxState.On : on == 0 ? MultiCheckboxState.Off : MultiCheckboxState.Partial;
                Rect box = new Rect(row.x + 4f, row.y + 3f, 24f, 24f);
                if (Widgets.CheckboxMulti(box, state) != state)
                {
                    Settings.SetGroup(group, state != MultiCheckboxState.On);
                    BridgeRuntime.ApplySettings();
                }
                Rect label = new Rect(box.xMax + 8f, row.y, row.width - box.width - 60f, row.height);
                LabelMiddle(label, ToolGroups.Label(group));
                GUI.color = Color.gray;
                LabelRight(new Rect(row.xMax - 52f, row.y, 48f, row.height), on + "/" + members.Count);
                GUI.color = Color.white;
                if (Widgets.ButtonInvisible(label))
                {
                    selectedGroup = group;
                    search = "";
                    toolScroll = Vector2.zero;
                }
                TooltipHandler.TipRegion(row, ToolGroups.Description(group));
                y += GroupRowHeight + 2f;
            }
        }

        // The selected group's tools, or every tool matching the search, each with its own checkbox.
        private static void DoTools(Rect rect)
        {
            string query = (search ?? "").Trim();
            List<ToolSpec> shown = string.IsNullOrEmpty(query)
                ? ToolManifest.McpTools.Where(spec => spec.Group == selectedGroup).ToList()
                : ToolManifest.McpTools.Where(spec => spec.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 || (spec.Description ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            float y = rect.y;
            Text.Font = GameFont.Medium;
            LabelMiddle(new Rect(rect.x, y, rect.width - 200f, 30f), string.IsNullOrEmpty(query) ? ToolGroups.Label(selectedGroup) : shown.Count + (shown.Count == 1 ? " matching tool" : " matching tools"));
            Text.Font = GameFont.Small;
            if (string.IsNullOrEmpty(query))
            {
                if (Button(new Rect(rect.xMax - 196f, y, 94f, 28f), "All on"))
                {
                    Settings.SetGroup(selectedGroup, true);
                    BridgeRuntime.ApplySettings();
                }
                if (Button(new Rect(rect.xMax - 96f, y, 94f, 28f), "All off"))
                {
                    Settings.SetGroup(selectedGroup, false);
                    BridgeRuntime.ApplySettings();
                }
                y += 32f;
                GUI.color = Color.gray;
                Widgets.Label(new Rect(rect.x, y, rect.width, 24f), ToolGroups.Description(selectedGroup));
                GUI.color = Color.white;
                y += 26f;
            }
            else
            {
                y += 34f;
            }
            Rect outRect = new Rect(rect.x, y, rect.width, rect.yMax - y);
            Rect view = new Rect(0f, 0f, outRect.width - 16f, shown.Count * ToolRowHeight);
            Widgets.BeginScrollView(outRect, ref toolScroll, view);
            float rowY = 0f;
            foreach (ToolSpec spec in shown)
            {
                DoToolRow(new Rect(0f, rowY, view.width, ToolRowHeight), spec, !string.IsNullOrEmpty(query));
                rowY += ToolRowHeight;
            }
            Widgets.EndScrollView();
        }

        private static void DoToolRow(Rect row, ToolSpec spec, bool showGroup)
        {
            Widgets.DrawHighlightIfMouseover(row);
            bool on = Settings.IsToolOn(spec);
            bool next = on;
            Widgets.Checkbox(new Vector2(row.x + 2f, row.y + 11f), ref next);
            if (next != on)
            {
                Settings.SetTool(spec, next);
                BridgeRuntime.ApplySettings();
            }
            float x = row.x + 34f;
            Widgets.Label(new Rect(x, row.y + 2f, row.width - 34f, 22f), spec.Name);
            float after = x + Text.CalcSize(spec.Name).x + 10f;
            object destructive;
            if (spec.Annotations.TryGetValue("destructiveHint", out destructive) && destructive is bool && (bool)destructive)
            {
                GUI.color = new Color(0.95f, 0.7f, 0.3f);
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(after, row.y + 4f, 140f, 20f), "can undo player work");
                after += 130f;
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
            }
            if (showGroup)
            {
                GUI.color = Color.gray;
                Text.Font = GameFont.Tiny;
                Widgets.Label(new Rect(after, row.y + 4f, 160f, 20f), ToolGroups.Label(spec.Group));
                Text.Font = GameFont.Small;
                GUI.color = Color.white;
            }
            GUI.color = Color.gray;
            Text.Font = GameFont.Tiny;
            Widgets.Label(new Rect(x, row.y + 23f, row.width - 34f, 20f), Summary(spec.Description).Truncate(row.width - 40f));
            Text.Font = GameFont.Small;
            GUI.color = Color.white;
            TooltipHandler.TipRegion(row, spec.Name + "\n\n" + spec.Description);
        }

        // Labels centred vertically, or also right-aligned, measured rather than anchored, which keeps
        // to the Unity modules the mod already references.
        // A button drawn from the game's button graphic, without the text-anchor parameter of
        // Widgets.ButtonText. An inactive button is dimmed and does nothing.
        private static bool Button(Rect rect, string label, bool active = true)
        {
            Color previous = GUI.color;
            if (!active)
            {
                GUI.color = new Color(1f, 1f, 1f, 0.5f);
            }
            Widgets.DrawButtonGraphic(rect);
            float width = Math.Min(rect.width, Text.CalcSize(label).x + 1f);
            LabelMiddle(new Rect(rect.center.x - width / 2f, rect.y, width, rect.height), label);
            GUI.color = previous;
            if (!active)
            {
                return false;
            }
            Widgets.DrawHighlightIfMouseover(rect);
            return Widgets.ButtonInvisible(rect);
        }

        private static void LabelMiddle(Rect rect, string text)
        {
            Widgets.Label(new Rect(rect.x, rect.y + (rect.height - Text.LineHeight) / 2f, rect.width, Text.LineHeight), text);
        }

        private static void LabelRight(Rect rect, string text)
        {
            float width = Math.Min(rect.width, Text.CalcSize(text).x + 1f);
            Widgets.Label(new Rect(rect.xMax - width, rect.y + (rect.height - Text.LineHeight) / 2f, width, Text.LineHeight), text);
        }

        // A tool's description up to its first sentence.
        private static string Summary(string description)
        {
            if (string.IsNullOrEmpty(description))
            {
                return "";
            }
            int end = description.IndexOf(". ", StringComparison.Ordinal);
            return end > 0 ? description.Substring(0, end + 1) : description;
        }

        // Connecting an agent: whether one is connected, the config to give it, and the details
        // most people never need.
        private static void DoConnectionTab(Rect rect)
        {
            float y = rect.y;
            bool connected = Settings.BridgeEnabled && BridgeRuntime.IsRunning && BridgeRuntime.RecentClientCount > 0;
            string status;
            Color color;
            if (!Settings.BridgeEnabled)
            {
                status = "Agents are off. Turn on Agents on, above, to connect one.";
                color = Color.gray;
            }
            else if (!BridgeRuntime.IsRunning)
            {
                status = "RimMCP isn't running; the Activity tab shows why.";
                color = new Color(0.95f, 0.45f, 0.4f);
            }
            else if (connected)
            {
                status = "Connected: " + BridgeRuntime.RecentClientCount + (BridgeRuntime.RecentClientCount == 1 ? " agent" : " agents") + ", last request " + BridgeRuntime.LastRequestDescription + ".";
                color = new Color(0.55f, 0.85f, 0.55f);
            }
            else
            {
                status = "Waiting for an agent to connect.";
                color = new Color(0.95f, 0.75f, 0.3f);
            }
            Text.Font = GameFont.Medium;
            GUI.color = color;
            Widgets.Label(new Rect(rect.x, y, rect.width, 34f), status);
            GUI.color = Color.white;
            Text.Font = GameFont.Small;
            y += 44f;

            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "1. Copy the MCP config.");
            y += 28f;
            if (Button(new Rect(rect.x + 18f, y, 320f, 40f), "Copy MCP config"))
            {
                GUIUtility.systemCopyBuffer = BuildMcpConfig();
                Messages.Message("RimMCP config copied.", MessageTypeDefOf.PositiveEvent, false);
            }
            y += 50f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "2. Add it to your agent's MCP servers, or paste it into the agent's chat and ask it to add it.");
            y += 28f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "3. The agent shows as connected here, and its tools follow the Access tab.");
            y += 28f;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "The config includes the token, so keep it private. Agents connect through the RimMCP helper, which it starts.");
            GUI.color = Color.white;
            y += 44f;

            Widgets.DrawLineHorizontal(rect.x, y, rect.width);
            y += 10f;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "Advanced");
            GUI.color = Color.white;
            y += 28f;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "Local address: http://127.0.0.1:" + Settings.Port);
            y += 28f;
            if (Button(new Rect(rect.x, y, 200f, 30f), "Regenerate token"))
            {
                Settings.RegenerateToken();
                BridgeRuntime.ApplySettings();
                Messages.Message("RimMCP token regenerated. Copy MCP config again.", MessageTypeDefOf.NeutralEvent, false);
            }
            GUI.color = Color.gray;
            LabelMiddle(new Rect(rect.x + 212f, y, rect.width - 212f, 30f), "Connected agents need the new config afterwards.");
            GUI.color = Color.white;
            y += 40f;
            GUI.color = Color.gray;
            Widgets.Label(new Rect(rect.x, y, rect.width, 24f), "RimWorld config folder: " + GenFilePaths.ConfigFolderPath);
            GUI.color = Color.white;
        }

        private static void DoActivityTab(Rect rect)
        {
            Rect shown = new Rect(rect.x, rect.y, rect.width, 64f);
            Widgets.Label(new Rect(shown.x, shown.y, 260f, 30f), "Show agent changes in game:");
            if (Button(new Rect(shown.x + 264f, shown.y, 200f, 28f), AgentMessagesLabel(Settings.AgentMessages)))
            {
                Find.WindowStack.Add(new FloatMenu(new[] { UI.AgentActivity.MessagesOff, UI.AgentActivity.DecisionsAndNotes, UI.AgentActivity.EveryChange }
                    .Select(mode => new FloatMenuOption(AgentMessagesLabel(mode), () => Settings.AgentMessages = mode)).ToList()));
            }
            Listing_Standard where = new Listing_Standard();
            where.Begin(new Rect(shown.x, shown.y + 34f, 464f, 30f));
            where.CheckboxLabeled("Show where agents act", ref Settings.ShowWhereAgentsAct, "An agent cursor glides to where an agent just changed something, and a short pulse marks it on the map.");
            where.End();
            float row = shown.y + 72f;
            Widgets.Label(new Rect(shown.x, row, 260f, 30f), "Notifications in the watch log:");
            Widgets.CheckboxLabeled(new Rect(shown.x + 264f, row, 100f, 28f), "Letters", ref Settings.NotifyLetters);
            Widgets.CheckboxLabeled(new Rect(shown.x + 376f, row, 116f, 28f), "Messages", ref Settings.NotifyMessages);
            Widgets.CheckboxLabeled(new Rect(shown.x + 504f, row, 90f, 28f), "Alerts", ref Settings.NotifyAlerts);
            TooltipHandler.TipRegion(new Rect(shown.x, row, 600f, 30f), "Every letter, on-screen message and alert you get is written as a line to watch-events.jsonl in the game's save-data folder, for agents to follow without setting a watch.");
            string minimum = Watch.NotificationFeed.Severity(Settings.NotifyMinSeverity) ?? "low";
            if (Button(new Rect(shown.x + 606f, row, 170f, 28f), "At least: " + minimum))
            {
                Find.WindowStack.Add(new FloatMenu(Watch.NotificationFeed.Severities
                    .Select(level => new FloatMenuOption(level, () => Settings.NotifyMinSeverity = level)).ToList()));
            }
            row += 34f;
            Widgets.Label(new Rect(shown.x, row, 260f, 30f), "Alerts that flap:");
            Widgets.Label(new Rect(shown.x + 264f, row, 120f, 28f), "Hold (game min)");
            Widgets.TextFieldNumeric(new Rect(shown.x + 386f, row, 50f, 28f), ref Settings.NotifyAlertHoldMinutes, ref holdBuffer, 0f, 1440f);
            Widgets.Label(new Rect(shown.x + 448f, row, 110f, 28f), "Gap (game min)");
            Widgets.TextFieldNumeric(new Rect(shown.x + 560f, row, 50f, 28f), ref Settings.NotifyAlertGapMinutes, ref gapBuffer, 0f, 1440f);
            Widgets.CheckboxLabeled(new Rect(shown.x + 622f, row, 170f, 28f), "Critical at once", ref Settings.NotifyCriticalBypassesHold);
            Widgets.CheckboxLabeled(new Rect(shown.x + 804f, row, 140f, 28f), "Write all raw", ref Settings.NotifyAlertsRaw);
            TooltipHandler.TipRegion(new Rect(shown.x, row, 950f, 30f), "An alert is written only once it has shown for the hold without a break (critical ones at once if ticked). One back within the gap after clearing is written once as flapping, then again once it has stayed one way that long. A move between two alerts for the same colonists, such as minor to major break risk, is one line. Write all raw writes every change as the game makes it.");
            rect = new Rect(rect.x, rect.y + 144f, rect.width, rect.height - 144f);
            float half = (rect.width - 12f) / 2f;
            Rect calls = new Rect(rect.x, rect.y, half, rect.height);
            Rect recent = new Rect(calls.xMax + 12f, rect.y, half, rect.height);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(calls.x, calls.y, calls.width, 30f), "Tool calls");
            Widgets.Label(new Rect(recent.x, recent.y, recent.width, 30f), "Recent requests");
            Text.Font = GameFont.Small;
            List<KeyValuePair<string, int>> counts = BridgeRuntime.ToolCalls.OrderByDescending(pair => pair.Value).ThenBy(pair => pair.Key).ToList();
            Rect outRect = new Rect(calls.x, calls.y + 34f, calls.width, calls.height - 34f);
            Rect view = new Rect(0f, 0f, outRect.width - 16f, Math.Max(1, counts.Count) * 24f);
            Widgets.BeginScrollView(outRect, ref activityScroll, view);
            if (counts.Count == 0)
            {
                GUI.color = Color.gray;
                Widgets.Label(new Rect(0f, 0f, view.width, 24f), "No tool calls since RimWorld started.");
                GUI.color = Color.white;
            }
            for (int i = 0; i < counts.Count; i++)
            {
                Widgets.Label(new Rect(0f, i * 24f, view.width - 60f, 24f), counts[i].Key);
                LabelRight(new Rect(view.width - 60f, i * 24f, 56f, 24f), counts[i].Value.ToString());
            }
            Widgets.EndScrollView();
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(new Rect(recent.x, recent.y + 34f, recent.width, recent.height - 34f));
            foreach (string entry in BridgeRuntime.RecentLogLines)
            {
                listing.Label(entry);
            }
            listing.End();
        }

        private static string AgentMessagesLabel(int mode)
        {
            return mode == UI.AgentActivity.MessagesOff ? "Off" : mode == UI.AgentActivity.EveryChange ? "Every change" : "Decisions and notes";
        }

        private static void DoSafetyTab(Rect rect)
        {
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(rect);
            listing.CheckboxLabeled("Unattended game setup", ref Settings.UnattendedSetup, "Lets agents answer the game's questions while setting up a new game, and start the colony without asking you.");
            GUI.color = Color.gray;
            listing.Label("Off: you approve the start of a new colony and answer the game's questions on screen.");
            GUI.color = Color.white;
            listing.Gap();
            listing.CheckboxLabeled("Mods' menu options and buttons", ref Settings.AllowModActions, "Lets agents use the right-click options and buttons that mods add. RimMCP cannot check them before they run: they run as your click would, and a target is checked against the mod's own rules before it is given.");
            GUI.color = Color.gray;
            listing.Label("Off: agents use only the game's own options and buttons, each checked before it runs.");
            GUI.color = Color.white;
            listing.Gap();
            listing.CheckboxLabeled("RimMCP button in game", ref Settings.ShowQuickControl, "The button on the bottom bar that shows whether agents are on and working, and pauses them or changes the access level in a click.");
            GUI.color = Color.gray;
            listing.Label("Shows whether agents are on and working; click it to pause them or change the access level.");
            GUI.color = Color.white;
            listing.Gap();
            GUI.color = Color.gray;
            listing.Label("During a Multiplayer session, agents can read but never change the game or control time.");
            GUI.color = Color.white;
            listing.End();
        }

        public override void WriteSettings()
        {
            base.WriteSettings();
            Settings.EnsureToken();
            BridgeRuntime.ApplySettings();
        }

        private static string BuildMcpConfig()
        {
            string command = IsWindowsPlatform() ? "cmd.exe" : "/bin/sh";
            string args = IsWindowsPlatform()
                ? Json.Array(new[] { Json.String("/c"), Json.String(LauncherPath("rimcp-proxy.cmd")) })
                : Json.Array(new[] { Json.String(LauncherPath("rimcp-proxy")) });
            string url = "http://127.0.0.1:" + Settings.Port;
            return "{\n" +
                   "  \"mcpServers\": {\n" +
                   "    \"rimcp\": {\n" +
                   "      \"command\": " + Json.String(command) + ",\n" +
                   "      \"args\": " + args + ",\n" +
                   "      \"env\": {\n" +
                   "        \"RIMCP_URL\": " + Json.String(url) + ",\n" +
                   "        \"RIMCP_TOKEN\": " + Json.String(Settings.Token) + "\n" +
                   "      }\n" +
                   "    }\n" +
                   "  }\n" +
                   "}";
        }

        private static string LauncherPath(string fileName)
        {
            return Path.GetFullPath(Path.Combine(modRootPath, "Tools/McpProxy", fileName));
        }

        private static bool IsWindowsPlatform()
        {
            return Application.platform == RuntimePlatform.WindowsPlayer ||
                   Application.platform == RuntimePlatform.WindowsEditor;
        }
    }
}
