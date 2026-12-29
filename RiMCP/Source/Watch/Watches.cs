using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using UnityEngine;
using Verse;

namespace RiMCP.Watch
{
    internal enum ValueKind
    {
        Number,
        Text,
        Flag,
        Pulse
    }

    // One field a watch can read on its subject.
    internal sealed class WatchField
    {
        public readonly string Name;
        public readonly ValueKind Kind;
        public readonly string Help;

        public WatchField(string name, ValueKind kind, string help)
        {
            Name = name;
            Kind = kind;
            Help = help;
        }
    }

    // A condition on the game, checked on the main thread every 250 game ticks (every 2 seconds of
    // real time while the game is paused), and fired to the watch log when it holds.
    internal sealed class Watch
    {
        public string Id;
        public string Label;
        public string SubjectKind;
        public string SubjectId;
        public string SubjectDef;
        public string SubjectText;
        public int? SubjectX;
        public int? SubjectZ;
        public WatchField Field;
        public string FieldArg;
        public string Op;
        public string Value;
        public bool Once;
        public int HoldTicks;
        public int MinGapTicks;
        public int CreatedTick;

        // Resolved once when the watch is set.
        public Pawn Pawn;
        public Thing Thing;
        public ThingDef Builds;
        public IntVec3 Cell;
        public Map Map;
        public ThingDef Def;
        public ResearchProjectDef Project;
        public Bill Bill;
        public Thing BillHolder;
        public LetterDef LetterDef;
        public Type AlertType;

        // State between checks.
        public int? TrueSinceTick;
        public bool Armed = true;
        public int? LastFiredTick;
        public int Fired;
        public string LastValue;
        public bool Baseline;
        public string BillOutcome;
        public int SeenLetterTick;
        public object PulseContext;

        public object Condition()
        {
            return Dto.Obj(
                Dto.Field("subject", Dto.Obj(
                    Dto.Field("kind", SubjectKind),
                    Dto.Field("id", SubjectId),
                    Dto.Field("defName", SubjectDef),
                    Dto.Field("text", SubjectText))),
                Dto.Field("field", FieldArg == null ? Field.Name : Field.Name.Replace("<def>", FieldArg)),
                Dto.Field("op", Op),
                Dto.Field("value", Value),
                Dto.Field("holdHours", HoldTicks > 0 ? (object)(HoldTicks / (float)GenDate.TicksPerHour) : null),
                Dto.Field("mode", Once ? "once" : "repeat"),
                Dto.Field("minGapHours", Once ? null : (object)(MinGapTicks / (float)GenDate.TicksPerHour)));
        }

        public object Describe(int tick)
        {
            return Dto.Obj(
                Dto.Field("id", Id),
                Dto.Field("label", Label),
                Dto.Field("condition", Condition()),
                Dto.Field("now", LastValue),
                Dto.Field("trueForHours", TrueSinceTick.HasValue ? (object)(float)Math.Round((tick - TrueSinceTick.Value) / (float)GenDate.TicksPerHour, 2) : null),
                Dto.Field("fired", Fired),
                Dto.Field("canFireFromTick", !Once && LastFiredTick.HasValue ? (object)(LastFiredTick.Value + MinGapTicks) : null));
        }
    }

    internal static class Watches
    {
        public const int MaxWatches = 50;
        public const int Interval = 250;
        public const float PausedSeconds = 2f;
        public const float StatusSeconds = 10f;

        private static readonly List<Watch> active = new List<Watch>();
        private static int nextId = 1;
        private static string loadId;
        private static bool hadGame;
        private static int lastTick = -1;
        private static float lastReal;
        private static float lastStatus;
        private static bool started;

        // The feed (notification lines, the status file and watch checks) runs only while agents are
        // on and someone is listening: a watch is set, or an agent asked anything within
        // FeedMinutes of real time. Any request, list_watches and set_watch included, starts it.
        public const double FeedMinutes = 10;
        private static bool feeding;

        public static bool Feeding
        {
            get { return feeding; }
        }

        private static bool Listening()
        {
            if (RiMCPMod.Settings == null || !RiMCPMod.Settings.BridgeEnabled)
            {
                return false;
            }
            if (active.Count > 0)
            {
                return true;
            }
            DateTime? last = BridgeRuntime.LastRequestUtc;
            return last.HasValue && (DateTime.UtcNow - last.Value).TotalMinutes < FeedMinutes;
        }

        // For list_watches: whether the feed runs now and until when without another request.
        public static object FeedState()
        {
            DateTime? last = BridgeRuntime.LastRequestUtc;
            return Dto.Obj(
                Dto.Field("running", feeding || Listening()),
                Dto.Field("rule", "Runs while a watch is set or an agent asked anything in the last " + FeedMinutes + " minutes; otherwise no notification lines are written and the status file is left as it was, marked paused."),
                Dto.Field("untilUtc", active.Count == 0 && last.HasValue ? last.Value.AddMinutes(FeedMinutes).ToString("o") : null));
        }

        public static readonly Dictionary<string, WatchField[]> Fields = new Dictionary<string, WatchField[]>(StringComparer.OrdinalIgnoreCase)
        {
            { "pawn", new[]
            {
                new WatchField("mood", ValueKind.Number, "mood, percent 0-100"),
                new WatchField("need:<def>", ValueKind.Number, "a need by NeedDef defName, percent 0-100, such as need:Food or need:Rest"),
                new WatchField("job", ValueKind.Text, "current JobDef defName, or none"),
                new WatchField("idle", ValueKind.Flag, "wandering or waiting with nothing to do"),
                new WatchField("downed", ValueKind.Flag, "downed"),
                new WatchField("dead", ValueKind.Flag, "dead"),
                new WatchField("mentalState", ValueKind.Text, "MentalStateDef defName, or none"),
                new WatchField("breakRisk", ValueKind.Text, "none, minor, major or extreme: the mental break the pawn's mood puts it at risk of now"),
                new WatchField("inBed", ValueKind.Flag, "lying in a bed"),
                new WatchField("drafted", ValueKind.Flag, "drafted"),
                new WatchField("operationsQueued", ValueKind.Number, "surgery bills queued on the pawn; with holdHours, an operation still not done after that long")
            } },
            { "thing", new[]
            {
                new WatchField("exists", ValueKind.Flag, "still on the map (false once destroyed, used up or gone)"),
                new WatchField("built", ValueKind.Flag, "for a blueprint or frame: what it builds now stands in its place"),
                new WatchField("hitPointsPct", ValueKind.Number, "hit points, percent of the most"),
                new WatchField("brokenDown", ValueKind.Flag, "a building that can break down is broken down (needs a component and a repair)")
            } },
            { "building", new[] { new WatchField("count", ValueKind.Number, "colony buildings of defName on the map (count ge 1: one exists)") } },
            { "resource", new[] { new WatchField("stored", ValueKind.Number, "items of defName in stockpiles and shelves, as the game's resource counter and its alerts count them") } },
            { "room", new[] { new WatchField("temperatureC", ValueKind.Number, "temperature of the room at the cell, °C") } },
            { "research", new[]
            {
                new WatchField("finished", ValueKind.Flag, "the project of defName is finished"),
                new WatchField("progressPct", ValueKind.Number, "progress of the project of defName, percent"),
                new WatchField("current", ValueKind.Text, "the project being researched (no defName needed), or none")
            } },
            { "bill", new[]
            {
                new WatchField("state", ValueKind.Text, "active, paused, suspended, done, targetReached, or gone (deleted or, for an operation, carried out)"),
                new WatchField("repeatsLeft", ValueKind.Number, "a Do X times bill's repeats left"),
                new WatchField("products", ValueKind.Number, "a Do until X bill's product count"),
                new WatchField("outcome", ValueKind.Text, "for an operation: pending, done, or failed (from the game's surgery failed letter)")
            } },
            { "letter", new[] { new WatchField("arrives", ValueKind.Pulse, "a letter arrives; defName is a LetterDef (ThreatBig, ThreatSmall, NegativeEvent, ...), text a part of its label; either or both") } },
            { "alert", new[] { new WatchField("active", ValueKind.Flag, "the alert of defName, its class name such as Alert_LowFood, Alert_LowMedicine, Alert_Starvation, Alert_MajorBreakRisk, is showing") } }
        };

        public static IEnumerable<Watch> Active
        {
            get { return active; }
        }

        public static string NextId()
        {
            return "w" + nextId++;
        }

        public static void Add(Watch watch)
        {
            active.Add(watch);
        }

        public static bool Remove(string id)
        {
            return active.RemoveAll(watch => watch.Id == id) > 0;
        }

        public static int Count
        {
            get { return active.Count; }
        }

        // Called from the Unity driver every frame.
        public static void Update()
        {
            try
            {
                if (!started)
                {
                    started = true;
                    WatchLog.Write("started", Dto.Obj(Dto.Field("note", "RimMCP started; no game loaded yet.")));
                }
                bool listening = Listening();
                if (listening != feeding)
                {
                    feeding = listening;
                    if (!feeding)
                    {
                        lastStatus = float.MinValue;
                        Heartbeat(Current.Game == null || Find.TickManager == null ? (int?)null : Find.TickManager.TicksGame, true);
                        WatchLog.Write("feedPaused", Dto.Obj(Dto.Field("note", "No watch is set and no agent has asked anything for " + FeedMinutes + " minutes: notification lines and the status file pause until the next request.")));
                    }
                    else
                    {
                        NotificationFeed.Restart();
                        lastStatus = float.MinValue;
                        WatchLog.Write("feedStarted", Dto.Obj(Dto.Field("note", "Notification lines resume; what happened while paused is not written.")));
                    }
                }
                Game game = Current.Game;
                if (game == null || Current.ProgramState != ProgramState.Playing)
                {
                    if (hadGame && Current.ProgramState == ProgramState.Entry)
                    {
                        hadGame = false;
                        Drop("toMainMenu", "The game went to the main menu.");
                        loadId = null;
                    }
                    if (feeding)
                    {
                        Heartbeat(null);
                    }
                    return;
                }
                string now = GameContext.LoadId;
                if (now != loadId)
                {
                    if (loadId != null)
                    {
                        Drop("watchesDropped", "Another game was loaded (or this save was reloaded).");
                    }
                    loadId = now;
                    hadGame = true;
                    lastTick = -1;
                    WatchLog.Write("gameLoaded", Dto.Obj(Dto.Field("loadId", loadId), Dto.Field("tick", Find.TickManager.TicksGame)));
                }
                int tick = Find.TickManager.TicksGame;
                float real = Time.realtimeSinceStartup;
                if (!feeding)
                {
                    return;
                }
                Heartbeat(tick);
                NotificationFeed.Update();
                if (active.Count == 0)
                {
                    lastTick = tick;
                    lastReal = real;
                    return;
                }
                bool due = lastTick < 0 || tick - lastTick >= Interval || (tick == lastTick && real - lastReal >= PausedSeconds);
                if (!due)
                {
                    return;
                }
                lastTick = tick;
                lastReal = real;
                foreach (Watch watch in active.ToList())
                {
                    Check(watch, tick);
                }
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("RimMCP: watches failed: " + ex, 0x52a1c9);
            }
        }

        public static void Quit()
        {
            try
            {
                WatchLog.Write("quitting", Dto.Obj(Dto.Field("note", "The game is closing; watches end."), Dto.Field("dropped", active.Count > 0 ? active.Select(watch => watch.Condition()).ToArray() : null)));
                WatchLog.Flush(500);
            }
            catch (Exception)
            {
            }
        }

        private static void Drop(string type, string note)
        {
            WatchLog.Write(type, Dto.Obj(
                Dto.Field("note", note + (active.Count > 0 ? " Watches set in it are dropped; set them again if still wanted." : "")),
                Dto.Field("previousLoadId", loadId),
                Dto.Field("dropped", active.Count == 0 ? null : active.Select(watch => (object)Dto.Obj(Dto.Field("id", watch.Id), Dto.Field("label", watch.Label), Dto.Field("condition", watch.Condition()))).ToArray())));
            active.Clear();
        }

        private static void Heartbeat(int? tick, bool paused = false)
        {
            float real = Time.realtimeSinceStartup;
            if (real - lastStatus < StatusSeconds)
            {
                return;
            }
            lastStatus = real;
            WatchLog.Status(Dto.Obj(
                Dto.Field("state", tick.HasValue ? "playing" : Current.ProgramState.ToString()),
                Dto.Field("loadId", loadId),
                Dto.Field("tick", tick),
                Dto.Field("paused", tick.HasValue ? (object)Find.TickManager.Paused : null),
                Dto.Field("watches", active.Count),
                Dto.Field("feed", paused ? "paused: not rewritten until an agent asks again" : null),
                Dto.Field("lastSeq", WatchLog.Seq)));
        }

        private static void Check(Watch watch, int tick)
        {
            object value;
            bool holds;
            try
            {
                value = WatchEval.Read(watch, tick);
                holds = WatchEval.Holds(watch, value);
            }
            catch (Exception ex)
            {
                Log.ErrorOnce("RimMCP: watch " + watch.Id + " could not be read: " + ex.Message, ("RiMCP.watch." + watch.Id).GetHashCode());
                return;
            }
            string text = WatchEval.Text(value);
            string previous = watch.LastValue;
            watch.LastValue = text;
            bool gapOk = !watch.LastFiredTick.HasValue || tick - watch.LastFiredTick.Value >= watch.MinGapTicks;
            if (watch.Field.Kind == ValueKind.Pulse || watch.Op == "changes")
            {
                if (holds && gapOk)
                {
                    Fire(watch, tick, value, previous);
                }
                return;
            }
            if (!holds)
            {
                watch.TrueSinceTick = null;
                watch.Armed = true;
                return;
            }
            if (!watch.TrueSinceTick.HasValue)
            {
                watch.TrueSinceTick = tick;
            }
            if (watch.Armed && gapOk && tick - watch.TrueSinceTick.Value >= watch.HoldTicks)
            {
                watch.Armed = false;
                Fire(watch, tick, value, previous);
            }
        }

        private static void Fire(Watch watch, int tick, object value, string previous)
        {
            watch.Fired++;
            watch.LastFiredTick = tick;
            if (watch.Once)
            {
                active.Remove(watch);
            }
            Map map = watch.Map ?? (watch.Pawn != null ? watch.Pawn.MapHeld : null) ?? Find.CurrentMap;
            WatchLog.Write("fired", Dto.Obj(
                Dto.Field("watchId", watch.Id),
                Dto.Field("label", watch.Label),
                Dto.Field("condition", watch.Condition()),
                Dto.Field("now", value),
                Dto.Field("previous", previous),
                Dto.Field("heldHours", watch.TrueSinceTick.HasValue && watch.HoldTicks > 0 ? (object)(float)Math.Round((tick - watch.TrueSinceTick.Value) / (float)GenDate.TicksPerHour, 2) : null),
                Dto.Field("tick", tick),
                Dto.Field("time", GameReadService.SerializeTime(tick, map)),
                Dto.Field("loadId", loadId),
                Dto.Field("spent", watch.Once),
                Dto.Field("armed", !watch.Once ? (object)true : null),
                Dto.Field("canFireAgainFromTick", watch.Once ? null : (object)(tick + watch.MinGapTicks)),
                Dto.Field("canFireAgainNote", watch.Once ? "a once watch is spent; set it again if still wanted" : watch.Field.Kind == ValueKind.Pulse || watch.Op == "changes" ? "fires again on the next match after the gap" : "fires again after the condition stops holding and holds again, and the gap has passed"),
                Dto.Field("context", WatchEval.Context(watch))));
        }
    }
}
