using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using RiMCP.Command;
using RiMCP.Read;
using RiMCP.Util;
using UnityEngine;
using Verse;

namespace RiMCP.Watch
{
    // Every notification the player gets, as lines in the watch log with no watch set: each letter as
    // it arrives (seen by the History watch, as the game archives every letter it receives), each
    // on-screen message and each time the game shows one again, and each alert as it appears,
    // clears, or changes while showing.
    //
    // What the game does, and what this follows:
    // - A message the game is asked to show while the same text for the same targets is still on
    //   screen is not added again: the one showing restarts its timer, flashes and plays its sound
    //   (Messages.AcceptsMessage, Message.ResetTimer). That moves its startingFrame, which is how a
    //   repeat is seen here. The same text again in the same frame is dropped by the game itself.
    // - The alerts readout rechecks each alert every 24 frames (quest, precept and scenario alerts
    //   every 20) and adds or removes it from its list. An alert that starts again is added again
    //   and, at High or Critical, bounces in and rings the bell (Alert.Notify_Started); the game
    //   does nothing on screen when culprits or the label change, but the readout shows the new label
    //   and culprits, so those are lines too.
    // Messages and the alert list are looked at every frame, which sees every add and removal; alert
    // labels and culprits are compared every half second. AlertFilter turns the adds and removals
    // into lines: held until an alert has shown a while, flapping ones summed up, and a move between
    // two alerts for the same culprits (minor to major break risk) as one line.
    internal static class NotificationFeed
    {
        public static readonly string[] Severities = { "low", "medium", "high", "critical" };
        // A message the game keeps repeating gets at most one line a second; the repeats in between
        // are counted in the next line, or a last one when the message leaves the screen.
        private const float RepeatSeconds = 1f;
        private const int ContentFrames = 30;
        private const int MaxExplanation = 600;
        private const int MaxCulprits = 10;

        private static object game;
        private static Dictionary<Message, Shown> messages = new Dictionary<Message, Shown>();
        private static Dictionary<Alert, Showing> alerts = new Dictionary<Alert, Showing>();
        private static Dictionary<string, int> appearances = new Dictionary<string, int>();
        private static string lastLetterKey;
        private static int frames;
        private static int firstFrame;
        private static AlertFilter filter = new AlertFilter();

        private sealed class Shown
        {
            public int Frame;
            public int Count = 1;
            public int Pending;
            public float LastReal;
        }

        private sealed class Showing
        {
            public string Label;
            public string Priority;
            public HashSet<string> CulpritKeys = new HashSet<string>();
            public Dictionary<string, string> CulpritLabels = new Dictionary<string, string>();
            public int Since;
            public string Key;
            public AlertObs Obs;
        }

        public static string Severity(string value)
        {
            string text = (value ?? "").Trim().ToLowerInvariant();
            return Severities.Contains(text) ? text : null;
        }

        public static int Rank(string severity)
        {
            int index = Array.IndexOf(Severities, severity);
            return index < 0 ? 0 : index;
        }

        // A letter's def as the game treats it: the pause mode it sets (big threats, any threat) and
        // the stock negative letters.
        public static string LetterSeverity(LetterDef def)
        {
            if (def == null)
            {
                return "low";
            }
            if (def.pauseMode == AutomaticPauseMode.MajorThreat || def.defName == "ThreatBig")
            {
                return "critical";
            }
            if (def.pauseMode == AutomaticPauseMode.AnyThreat || def.defName == "ThreatSmall")
            {
                return "high";
            }
            switch (def.defName)
            {
                case "GameEnded":
                    return "critical";
                case "Death":
                case "NegativeEvent":
                case "RansomDemand":
                case "BetrayVisitors":
                case "RitualOutcomeNegative":
                    return "medium";
                default:
                    return "low";
            }
        }

        public static string MessageSeverity(MessageTypeDef def)
        {
            switch (def == null ? "" : def.defName)
            {
                case "ThreatBig":
                    return "critical";
                case "ThreatSmall":
                case "PawnDeath":
                    return "high";
                case "NegativeHealthEvent":
                case "NegativeEvent":
                    return "medium";
                default:
                    return "low";
            }
        }

        public static string AlertSeverity(AlertPriority priority)
        {
            return priority == AlertPriority.Critical ? "critical" : priority == AlertPriority.High ? "high" : "medium";
        }

        public static object Settings()
        {
            RiMCP.Settings.RiMCPSettings settings = RiMCPMod.Settings;
            return Dto.Obj(
                Dto.Field("letters", settings == null || settings.NotifyLetters),
                Dto.Field("messages", settings == null || settings.NotifyMessages),
                Dto.Field("alerts", settings == null || settings.NotifyAlerts),
                Dto.Field("minSeverity", MinSeverity()),
                Dto.Field("severities", Severities),
                Dto.Field("alertHoldMinutes", settings == null ? DefaultHoldMinutes : Math.Max(0, settings.NotifyAlertHoldMinutes)),
                Dto.Field("alertGapMinutes", settings == null ? DefaultGapMinutes : Math.Max(0, settings.NotifyAlertGapMinutes)),
                Dto.Field("criticalBypassesHold", settings == null || settings.NotifyCriticalBypassesHold),
                Dto.Field("rawAlerts", settings != null && settings.NotifyAlertsRaw),
                Dto.Field("notTold", NotTold(settings)));
        }

        // What a reader of the log is not told under these settings, in words.
        private static string[] NotTold(RiMCP.Settings.RiMCPSettings settings)
        {
            List<string> notes = new List<string>();
            if (settings == null)
            {
                settings = new RiMCP.Settings.RiMCPSettings();
            }
            if (!settings.NotifyLetters) notes.Add("letters are off");
            if (!settings.NotifyMessages) notes.Add("messages are off");
            if (!settings.NotifyAlerts) notes.Add("alerts are off");
            string minimum = MinSeverity();
            if (minimum != "low") notes.Add("lines below " + minimum + " are left out");
            if (settings.NotifyAlerts && !settings.NotifyAlertsRaw)
            {
                if (settings.NotifyAlertHoldMinutes > 0)
                {
                    notes.Add("an alert that shows for less than " + settings.NotifyAlertHoldMinutes + " game minutes is not written" + (settings.NotifyCriticalBypassesHold ? " (critical ones are written at once)" : "") + "; the next line for it counts them in briefShowings");
                }
                if (settings.NotifyAlertGapMinutes > 0)
                {
                    notes.Add("an alert back within " + settings.NotifyAlertGapMinutes + " game minutes of clearing is written once as flapping, then as steady or cleared once it has stayed one way that long");
                }
                notes.Add("an alert that hands its culprits to another (minor to major break risk) is one line, escalated, deescalated or moved, not cleared and appeared");
            }
            return notes.ToArray();
        }

        private static string MinSeverity()
        {
            RiMCP.Settings.RiMCPSettings settings = RiMCPMod.Settings;
            return settings == null ? "low" : Severity(settings.NotifyMinSeverity) ?? "low";
        }

        private static bool On(string kind, string severity)
        {
            RiMCP.Settings.RiMCPSettings settings = RiMCPMod.Settings;
            if (settings != null)
            {
                bool on = kind == "letter" ? settings.NotifyLetters : kind == "message" ? settings.NotifyMessages : settings.NotifyAlerts;
                if (!on)
                {
                    return false;
                }
            }
            return Rank(severity) >= Rank(MinSeverity());
        }

        private static void Write(string kind, string severity, Dictionary<string, object> fields, bool anySeverity = false)
        {
            if (anySeverity ? On(kind, "critical") : On(kind, severity))
            {
                fields["severity"] = severity;
                WatchLog.Write(kind, fields);
            }
        }

        // From the History watch: what the archive got since its last look.
        public static void Arrived(List<IArchivable> arrived)
        {
            if (!Same())
            {
                return;
            }
            foreach (Letter letter in arrived.OfType<Letter>())
            {
                try
                {
                    WriteLetter(letter);
                }
                catch (Exception ex)
                {
                    Log.ErrorOnce("RimMCP: a letter line failed: " + ex, 0x52a1d1);
                }
            }
        }

        private static void WriteLetter(Letter letter)
        {
            ChoiceLetter choice = letter as ChoiceLetter;
            Quest quest = choice == null || choice.quest == null || choice.quest.hidden ? null : choice.quest;
            string label = EventReadService.Clean(letter.Label.ToString());
            string text = EventReadService.Clean(choice != null ? choice.Text.ToString() : ((IArchivable)letter).ArchivedTooltip);
            string def = letter.def == null ? null : letter.def.defName;
            // The same letter made twice in one tick is one notification to the reader.
            string key = letter.arrivalTick + "\n" + def + "\n" + label + "\n" + text;
            if (key == lastLetterKey)
            {
                return;
            }
            lastLetterKey = key;
            // A letter that expires (LetterWithTimeout with a timeout: joiners, visitors, quest
            // offers, growth moments) leaves the stack unanswered at expiresAtTick, so it passes
            // minSeverity whatever its severity.
            LetterWithTimeout timed = letter as LetterWithTimeout;
            int? expires = timed != null && timed.TimeoutActive ? (int?)timed.disappearAtTick : null;
            Write("letter", LetterSeverity(letter.def), Dto.Obj(
                Dto.Field("letterId", letter.ID),
                Dto.Field("letterDef", def),
                Dto.Field("label", label),
                Dto.Field("text", text == label ? null : text),
                Dto.Field("tick", letter.arrivalTick),
                Dto.Field("loadId", GameContext.LoadId),
                Dto.Field("waiting", Find.LetterStack != null && Find.LetterStack.LettersListForReading.Contains(letter) ? (object)true : null),
                Dto.Field("quest", quest == null ? null : Dto.Obj(Dto.Field("id", quest.id), Dto.Field("name", EventReadService.Clean(quest.name)))),
                Dto.Field("faction", letter.relatedFaction == null ? null : letter.relatedFaction.Name),
                Dto.Field("targets", EventReadService.Targets(letter.lookTargets)),
                Dto.Field("expiresAtTick", expires)), expires.HasValue);
        }

        // After the feed was paused: the next Update starts from what shows then, as after a load.
        public static void Restart()
        {
            game = null;
        }

        // Called every frame while a game is being played, after the watch log's load lines.
        public static void Update()
        {
            frames++;
            bool fresh = !Same();
            if (fresh)
            {
                game = Current.Game;
                messages = new Dictionary<Message, Shown>();
                alerts = new Dictionary<Alert, Showing>();
                appearances = new Dictionary<string, int>();
                filter = new AlertFilter();
                lastLetterKey = null;
                firstFrame = frames;
            }
            int tick = Find.TickManager.TicksGame;
            try
            {
                LookAtMessages(tick, fresh);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("RimMCP: message lines failed: " + ex, 0x52a1d2);
            }
            try
            {
                LookAtAlerts(tick);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("RimMCP: alert lines failed: " + ex, 0x52a1d3);
            }
        }

        private static bool Same()
        {
            return game != null && ReferenceEquals(game, Current.Game);
        }

        private static void LookAtMessages(int tick, bool baseline)
        {
            List<Message> live = GameMessages.LiveNow();
            float real = Time.realtimeSinceStartup;
            foreach (Message message in live)
            {
                Shown shown;
                if (!messages.TryGetValue(message, out shown))
                {
                    shown = new Shown { Frame = message.startingFrame, LastReal = real };
                    messages[message] = shown;
                    if (!baseline)
                    {
                        WriteMessage(message, shown, false, tick);
                    }
                    continue;
                }
                if (message.startingFrame != shown.Frame)
                {
                    shown.Frame = message.startingFrame;
                    shown.Count++;
                    shown.Pending++;
                }
                if (shown.Pending > 0 && real - shown.LastReal >= RepeatSeconds)
                {
                    WriteMessage(message, shown, true, tick);
                }
            }
            if (messages.Count > live.Count)
            {
                HashSet<Message> now = new HashSet<Message>(live);
                foreach (KeyValuePair<Message, Shown> gone in messages.Where(pair => !now.Contains(pair.Key)).ToList())
                {
                    if (gone.Value.Pending > 0)
                    {
                        WriteMessage(gone.Key, gone.Value, true, tick);
                    }
                    messages.Remove(gone.Key);
                }
            }
        }

        private static void WriteMessage(Message message, Shown shown, bool repeat, int tick)
        {
            int folded = shown.Pending;
            shown.Pending = 0;
            shown.LastReal = Time.realtimeSinceStartup;
            Quest quest = message.quest == null || message.quest.hidden ? null : message.quest;
            Write("message", MessageSeverity(message.def), Dto.Obj(
                Dto.Field("messageId", HistoryEntry.Of(message).MessageId),
                Dto.Field("text", EventReadService.Clean(message.text)),
                Dto.Field("messageType", message.def == null ? null : message.def.defName),
                Dto.Field("tick", tick),
                Dto.Field("loadId", GameContext.LoadId),
                Dto.Field("repeat", repeat ? (object)true : null),
                Dto.Field("count", repeat ? (object)shown.Count : null),
                Dto.Field("repeatsInLine", repeat && folded > 1 ? (object)folded : null),
                // The History tab keeps it; otherwise it is only on screen, as get_events onScreen.
                Dto.Field("history", Find.Archive != null && Find.Archive.ArchivablesListForReading.Contains(message)),
                Dto.Field("quest", quest == null ? null : Dto.Obj(Dto.Field("id", quest.id), Dto.Field("name", EventReadService.Clean(quest.name)))),
                Dto.Field("targets", EventReadService.Targets(message.lookTargets))));
        }

        private static void LookAtAlerts(int tick)
        {
            List<Alert> active = EventReadService.ActiveAlertList();
            if (active == null)
            {
                return;
            }
            Configure(filter);
            HashSet<Alert> now = new HashSet<Alert>(active);
            List<Alert> appeared = active.Where(alert => !alerts.ContainsKey(alert)).ToList();
            List<Alert> cleared = alerts.Keys.Where(alert => !now.Contains(alert)).ToList();
            foreach (Alert alert in appeared)
            {
                // Quest and precept alerts are remade by the game while they show: one gone and one
                // like it come in the same frame is the same alert to the player.
                Alert before = cleared.FirstOrDefault(old => old.GetType() == alert.GetType() && alerts[old].Label == Label(alert));
                if (before != null)
                {
                    alerts[alert] = alerts[before];
                    alerts[alert].Obs.Source = alert;
                    alerts.Remove(before);
                    cleared.Remove(before);
                    continue;
                }
                Showing showing = new Showing { Since = tick };
                alerts[alert] = showing;
                Read(alert, showing);
                string type = alert.GetType().Name;
                // Several alerts of one class (from quests or precepts) are told apart by label.
                showing.Key = active.Count(other => other.GetType() == alert.GetType()) > 1 ? type + "|" + showing.Label : type;
                showing.Obs = new AlertObs { Key = showing.Key, Type = type, Source = alert };
                int times;
                appearances.TryGetValue(type, out times);
                appearances[type] = times + 1;
            }
            foreach (Alert alert in cleared)
            {
                alerts.Remove(alert);
            }
            List<AlertObs> showingNow = new List<AlertObs>();
            foreach (Alert alert in active)
            {
                Showing showing;
                if (alerts.TryGetValue(alert, out showing))
                {
                    showing.Obs.Label = showing.Label;
                    showing.Obs.Priority = (int)Priority(showing.Priority);
                    showing.Obs.Culprits = showing.CulpritKeys;
                    showingNow.Add(showing.Obs);
                }
            }
            foreach (AlertLine line in filter.Step(tick, frames, showingNow))
            {
                WriteAlertLine(line);
            }
            if (frames % ContentFrames != 0)
            {
                return;
            }
            foreach (Alert alert in active)
            {
                Showing showing;
                if (!alerts.TryGetValue(alert, out showing) || !filter.Told(showing.Key))
                {
                    continue;
                }
                string label = showing.Label;
                string priority = showing.Priority;
                HashSet<string> keys = showing.CulpritKeys;
                Dictionary<string, string> labels = showing.CulpritLabels;
                if (!Read(alert, showing))
                {
                    continue;
                }
                List<string> changed = new List<string>();
                if (label != showing.Label)
                {
                    changed.Add("label");
                }
                if (priority != showing.Priority)
                {
                    changed.Add("priority");
                }
                string[] added = showing.CulpritKeys.Where(key => !keys.Contains(key)).Select(key => showing.CulpritLabels[key]).ToArray();
                string[] removed = keys.Where(key => !showing.CulpritKeys.Contains(key)).Select(key => labels[key]).ToArray();
                if (added.Length > 0 || removed.Length > 0)
                {
                    changed.Add("culprits");
                }
                if (changed.Count == 0)
                {
                    continue;
                }
                WriteAlert(alert, showing, "changed", tick, changed, Dto.Obj(
                    Dto.Field("before", label == showing.Label ? null : label),
                    Dto.Field("culpritsAdded", added.Length == 0 ? null : added.Take(MaxCulprits).ToArray()),
                    Dto.Field("culpritsRemoved", removed.Length == 0 ? null : removed.Take(MaxCulprits).ToArray())));
            }
        }

        public const float TicksPerMinute = 2500f / 60f;

        // The filter's settings from the mod's: game minutes to ticks.
        internal static void Configure(AlertFilter target)
        {
            RiMCP.Settings.RiMCPSettings settings = RiMCPMod.Settings;
            target.HoldTicks = settings == null ? (int)(DefaultHoldMinutes * TicksPerMinute) : (int)(Math.Max(0, settings.NotifyAlertHoldMinutes) * TicksPerMinute);
            target.GapTicks = settings == null ? (int)(DefaultGapMinutes * TicksPerMinute) : (int)(Math.Max(0, settings.NotifyAlertGapMinutes) * TicksPerMinute);
            target.CriticalBypass = settings == null || settings.NotifyCriticalBypassesHold;
            target.Raw = settings != null && settings.NotifyAlertsRaw;
        }

        public const int DefaultHoldMinutes = 10;
        public const int DefaultGapMinutes = 60;

        private static void WriteAlertLine(AlertLine line)
        {
            AlertObs obs = line.Alert;
            Alert alert = obs.Source as Alert;
            Showing showing = alert == null ? null : alerts.TryGetValue(alert, out showing) ? showing : null;
            int times;
            appearances.TryGetValue(obs.Type, out times);
            Dictionary<string, object> extra = Dto.Obj(
                Dto.Field("raw", line.Raw ? (object)true : null),
                Dto.Field("appearances", line.Event == "appeared" ? (object)times : line.Appearances > 0 ? (object)line.Appearances : null),
                Dto.Field("spanHours", line.Event == "flapping" || line.Appearances > 0 ? (object)Math.Round(line.SpanTicks / 2500f, 2) : null),
                Dto.Field("briefShowings", line.Brief > 0 ? (object)line.Brief : null),
                Dto.Field("from", line.From == null ? null : Dto.Obj(
                    Dto.Field("alert", line.From.Type),
                    Dto.Field("label", line.From.Label),
                    Dto.Field("priority", ((AlertPriority)line.From.Priority).ToString()))));
            if (line.Event == "appeared")
            {
                extra["atLoad"] = frames - firstFrame < 120 ? (object)true : null;
                extra["bounced"] = obs.Priority >= (int)AlertPriority.High ? (object)true : null;
            }
            if (showing != null && (line.Event == "appeared" || line.Event == "steady" || line.Event == "flapping" || line.Event == "escalated" || line.Event == "deescalated" || line.Event == "moved"))
            {
                WriteAlert(alert, showing, line.Event, line.Tick, null, extra.Where(pair => pair.Value != null).ToDictionary(pair => pair.Key, pair => pair.Value));
                return;
            }
            Dictionary<string, object> fields = Dto.Obj(
                Dto.Field("event", line.Event),
                Dto.Field("alert", obs.Type),
                Dto.Field("label", obs.Label),
                Dto.Field("priority", ((AlertPriority)obs.Priority).ToString()),
                Dto.Field("tick", line.Tick),
                Dto.Field("loadId", GameContext.LoadId),
                Dto.Field("showedHours", line.ShowedTicks >= 0 ? (object)Math.Round(line.ShowedTicks / 2500f, 2) : null));
            foreach (KeyValuePair<string, object> field in extra)
            {
                if (field.Value != null)
                {
                    fields[field.Key] = field.Value;
                }
            }
            int severity = Math.Max(obs.Priority, line.From == null ? 0 : line.From.Priority);
            Write("alert", AlertSeverity((AlertPriority)severity), fields);
        }

        private static string Label(Alert alert)
        {
            string label = alert.Label;
            return EventReadService.Clean(string.IsNullOrEmpty(label) ? alert.GetLabel() : label);
        }

        private static AlertPriority Priority(string name)
        {
            AlertPriority priority;
            return Enum.TryParse(name, out priority) ? priority : AlertPriority.Medium;
        }

        // The label and culprits as the readout shows them now; false when the alert cannot say.
        private static bool Read(Alert alert, Showing showing)
        {
            try
            {
                AlertReport report = alert.GetReport();
                showing.Label = Label(alert);
                showing.Priority = alert.Priority.ToString();
                showing.CulpritKeys = new HashSet<string>();
                showing.CulpritLabels = new Dictionary<string, string>();
                if (report.AllCulprits != null)
                {
                    foreach (GlobalTargetInfo target in report.AllCulprits)
                    {
                        string key = Key(target);
                        if (key != null && showing.CulpritKeys.Add(key))
                        {
                            showing.CulpritLabels[key] = target.HasThing ? EventReadService.Clean(target.Thing is Pawn ? ((Pawn)target.Thing).LabelShortCap : target.Thing.LabelCap) : target.HasWorldObject ? EventReadService.Clean(target.WorldObject.LabelCap) : key;
                        }
                    }
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        internal static string Key(GlobalTargetInfo target)
        {
            if (!target.IsValid)
            {
                return null;
            }
            if (target.HasThing)
            {
                return target.Thing.ThingID;
            }
            if (target.HasWorldObject)
            {
                return "worldObject" + target.WorldObject.ID;
            }
            return target.Cell.x + "," + target.Cell.z + (target.Map == null ? "" : "@" + target.Map.uniqueID);
        }

        private static void WriteAlert(Alert alert, Showing showing, string what, int tick, List<string> changed, Dictionary<string, object> extra)
        {
            object[] culprits = null;
            int count = 0;
            string explanation = null;
            try
            {
                AlertReport report = alert.GetReport();
                List<object> all = report.AllCulprits == null ? new List<object>() : report.AllCulprits.Select(EventReadService.Target).Where(target => target != null).ToList();
                count = all.Count;
                culprits = all.Count == 0 ? null : all.Take(MaxCulprits).ToArray();
                explanation = EventReadService.Clean(alert.GetExplanation().ToString());
                if (explanation != null && explanation.Length > MaxExplanation)
                {
                    explanation = explanation.Substring(0, MaxExplanation) + "...";
                }
            }
            catch (Exception)
            {
            }
            Dictionary<string, object> fields = Dto.Obj(
                Dto.Field("event", what),
                Dto.Field("alert", alert.GetType().Name),
                Dto.Field("label", showing.Label),
                Dto.Field("priority", showing.Priority),
                Dto.Field("tick", tick),
                Dto.Field("loadId", GameContext.LoadId),
                Dto.Field("changed", changed == null ? null : changed.ToArray()),
                Dto.Field("explanation", explanation),
                Dto.Field("culprits", culprits),
                Dto.Field("culpritCount", count == 0 ? null : (object)count));
            foreach (KeyValuePair<string, object> field in extra)
            {
                fields[field.Key] = field.Value;
            }
            Write("alert", AlertSeverity(Priority(showing.Priority)), fields);
        }
    }
}
