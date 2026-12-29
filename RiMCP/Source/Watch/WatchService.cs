using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Command;
using RiMCP.Read;
using Verse;

namespace RiMCP.Watch
{
    // set_watch, list_watches, cancel_watch and list_watch_events. A watch that could never fire (a
    // field the subject does not have, an id that is not there, a def the counter does not track) is
    // refused with what is valid.
    internal static class WatchService
    {
        private static readonly string[] Ops = { "lt", "le", "gt", "ge", "eq", "ne", "changes" };
        public const int MaxHoldHours = 24 * 60;

        public static BridgeResponse SetWatch(BridgeRequest request, RouteMatch route)
        {
            Body body = CommandUtil.ReadBody<Body>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("set_watch", requestId, context.Map, body.Kind, body.Id, body.DefName, body.Text, body.Field, body.Op, body.Value, body.HoldHours, body.Mode, body.MinGapHours, body.X, body.Z, body.Label);
            return CommandReceipts.Once(context, key, () =>
            {
                Watch watch = Build(body, context.Map);
                if (Watches.Count >= Watches.MaxWatches)
                {
                    throw new CommandException(409, "At most " + Watches.MaxWatches + " watches; cancel_watch one first (list_watches lists them).");
                }
                watch.Id = Watches.NextId();
                int tick = Find.TickManager.TicksGame;
                watch.CreatedTick = tick;
                watch.SeenLetterTick = tick;
                object now = null;
                bool holds = false;
                if (watch.Field.Kind != ValueKind.Pulse)
                {
                    now = WatchEval.Read(watch, tick);
                    holds = watch.Op != "changes" && WatchEval.Holds(watch, now);
                    watch.LastValue = WatchEval.Text(now);
                    watch.Baseline = true;
                }
                Watches.Add(watch);
                AgentLog.Done("Set watch " + watch.Id + ": " + watch.Label);
                return new CommandResult(true, Dto.Obj(
                    Dto.Field("watch", watch.Describe(tick)),
                    Dto.Field("now", now),
                    Dto.Field("holdsNow", watch.Field.Kind == ValueKind.Pulse ? null : (object)holds),
                    Dto.Field("note", holds ? (watch.HoldTicks > 0 ? "It holds now; it fires if it still holds after holdHours." : "It holds now, so it fires at the next check.") : null),
                    Dto.Field("eventsFile", WatchLog.FilePath),
                    Dto.Field("cursor", WatchLog.Seq)));
            });
        }

        public static BridgeResponse ListWatches(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            int tick = Current.Game == null || Find.TickManager == null ? 0 : Find.TickManager.TicksGame;
            Page<Watch> page = new Page<Watch>(Watches.Active, context.Request);
            bool fields = context.Request.Detail != ReadDetail.Summary || context.Request.Wants("fields");
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("watches", page.Items.Select(watch => watch.Describe(tick)).ToArray()),
                Dto.Field("eventsFile", WatchLog.FilePath),
                Dto.Field("statusFile", WatchLog.StatusPath),
                Dto.Field("skillFile", RiMCPMod.EventsSkillPath),
                Dto.Field("session", WatchLog.Session),
                Dto.Field("cursor", WatchLog.Seq),
                Dto.Field("notifications", NotificationFeed.Settings()),
                Dto.Field("feed", Watches.FeedState()),
                Dto.Field("fields", fields ? Watches.Fields.ToDictionary(pair => pair.Key, pair => (object)pair.Value.Select(field => field.Name + " (" + field.Kind.ToString().ToLowerInvariant() + "): " + field.Help).ToArray()) : null),
                Dto.Field("fieldsHint", fields ? null : "include=[\"fields\"] lists what each kind of watch can read.")),
                page.Truncated,
                page.NextCursor);
        }

        // Which notifications the watch log writes with no watch set; the same setting as the mod's
        // Activity tab, saved with it.
        public static BridgeResponse SetNotifications(BridgeRequest request, RouteMatch route)
        {
            NotificationsBody body = CommandUtil.ReadBody<NotificationsBody>(request);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            RiMCP.Settings.RiMCPSettings settings = RiMCPMod.Settings;
            if (settings == null)
            {
                throw new CommandException(409, "RimMCP's settings are not loaded yet.");
            }
            string severity = null;
            if (body.MinSeverity != null)
            {
                severity = NotificationFeed.Severity(body.MinSeverity);
                if (severity == null)
                {
                    throw new CommandException(400, "minSeverity must be one of: " + string.Join(", ", NotificationFeed.Severities) + ".");
                }
            }
            object before = NotificationFeed.Settings();
            if (body.AlertHoldMinutes.HasValue && (body.AlertHoldMinutes.Value < 0 || body.AlertHoldMinutes.Value > 1440) || body.AlertGapMinutes.HasValue && (body.AlertGapMinutes.Value < 0 || body.AlertGapMinutes.Value > 1440))
            {
                throw new CommandException(400, "alertHoldMinutes and alertGapMinutes are game minutes from 0 to 1440.");
            }
            bool changed = body.AlertHoldMinutes.HasValue && body.AlertHoldMinutes.Value != settings.NotifyAlertHoldMinutes
                || body.AlertGapMinutes.HasValue && body.AlertGapMinutes.Value != settings.NotifyAlertGapMinutes
                || body.CriticalBypassesHold.HasValue && body.CriticalBypassesHold.Value != settings.NotifyCriticalBypassesHold
                || body.RawAlerts.HasValue && body.RawAlerts.Value != settings.NotifyAlertsRaw
                || body.Letters.HasValue && body.Letters.Value != settings.NotifyLetters
                || body.Messages.HasValue && body.Messages.Value != settings.NotifyMessages
                || body.Alerts.HasValue && body.Alerts.Value != settings.NotifyAlerts
                || severity != null && severity != (NotificationFeed.Severity(settings.NotifyMinSeverity) ?? "low");
            if (changed)
            {
                settings.NotifyLetters = body.Letters ?? settings.NotifyLetters;
                settings.NotifyMessages = body.Messages ?? settings.NotifyMessages;
                settings.NotifyAlerts = body.Alerts ?? settings.NotifyAlerts;
                settings.NotifyMinSeverity = severity ?? settings.NotifyMinSeverity;
                settings.NotifyAlertHoldMinutes = body.AlertHoldMinutes ?? settings.NotifyAlertHoldMinutes;
                settings.NotifyAlertGapMinutes = body.AlertGapMinutes ?? settings.NotifyAlertGapMinutes;
                settings.NotifyCriticalBypassesHold = body.CriticalBypassesHold ?? settings.NotifyCriticalBypassesHold;
                settings.NotifyAlertsRaw = body.RawAlerts ?? settings.NotifyAlertsRaw;
                Mod mod = LoadedModManager.GetMod<RiMCPMod>();
                if (mod != null)
                {
                    mod.WriteSettings();
                }
                AgentLog.Done("Set the notifications the watch log writes");
            }
            return CommandEnvelope.Ok(context, changed, Dto.Obj(
                Dto.Field("notifications", NotificationFeed.Settings()),
                Dto.Field("before", changed ? before : null)));
        }

        public static BridgeResponse CancelWatch(BridgeRequest request, RouteMatch route)
        {
            Body body = CommandUtil.ReadBody<Body>(request);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            string id = route["watchId"];
            AgentLog.About("Cancel watch " + id);
            Watch watch = Watches.Active.FirstOrDefault(each => each.Id == id);
            if (watch == null)
            {
                throw new CommandException(404, "No watch " + id + "; list_watches lists them. A load drops every watch.");
            }
            Watches.Remove(id);
            AgentLog.Done("Cancelled watch " + id + ": " + watch.Label);
            return CommandEnvelope.Ok(context, true, Dto.Obj(Dto.Field("cancelled", id), Dto.Field("remaining", Watches.Count)));
        }

        public static BridgeResponse GetWatchEvents(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            string sinceText = context.Request.Get("since");
            long since = 0;
            if (!string.IsNullOrWhiteSpace(sinceText) && !long.TryParse(sinceText, NumberStyles.Integer, CultureInfo.InvariantCulture, out since))
            {
                throw new BridgeException(400, "since is the cursor from the last call, a number.");
            }
            bool reset;
            List<Dictionary<string, object>> lines = WatchLog.Since(since, context.Request.Get("session"), context.Request.Limit, out reset);
            long cursor = lines.Count == 0 ? (reset ? WatchLog.Seq : since) : (long)lines[lines.Count - 1]["seq"];
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("events", lines.ToArray()),
                Dto.Field("cursor", cursor),
                Dto.Field("session", WatchLog.Session),
                Dto.Field("reset", reset ? (object)true : null),
                Dto.Field("more", cursor < WatchLog.Seq ? (object)true : null)));
        }

        internal static Watch Build(Body body, Map map)
        {
            string kind = (body.Kind ?? "").Trim().ToLowerInvariant();
            WatchField[] fields;
            if (!Watches.Fields.TryGetValue(kind, out fields))
            {
                throw new CommandException(400, "kind must be one of: " + string.Join(", ", Watches.Fields.Keys.ToArray()) + ".");
            }
            string fieldName = (body.Field ?? "").Trim();
            string arg = null;
            if (fieldName.StartsWith("need:", StringComparison.OrdinalIgnoreCase))
            {
                arg = fieldName.Substring(5);
                fieldName = "need:<def>";
            }
            WatchField field = fields.FirstOrDefault(each => string.Equals(each.Name, fieldName, StringComparison.OrdinalIgnoreCase));
            if (field == null)
            {
                throw new CommandException(400, "A " + kind + " watch has no field " + body.Field + ". Fields: " + string.Join("; ", fields.Select(each => each.Name + " (" + each.Help + ")").ToArray()) + ".");
            }
            string op = (body.Op ?? (field.Kind == ValueKind.Pulse ? "eq" : field.Kind == ValueKind.Flag ? "eq" : "")).Trim().ToLowerInvariant();
            if (!Ops.Contains(op))
            {
                throw new CommandException(400, "op must be one of: " + string.Join(", ", Ops) + ".");
            }
            if (field.Kind == ValueKind.Number && op != "changes")
            {
                double number;
                if (!double.TryParse(body.Value, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                {
                    throw new CommandException(400, field.Name + " is a number: give value, such as \"30\".");
                }
            }
            else if ((field.Kind == ValueKind.Text) && op != "changes")
            {
                if (string.IsNullOrWhiteSpace(body.Value))
                {
                    throw new CommandException(400, field.Name + " is text: give value (" + field.Help + ").");
                }
                if (op != "eq" && op != "ne")
                {
                    throw new CommandException(400, field.Name + " is text: op is eq, ne or changes.");
                }
            }
            else if (field.Kind == ValueKind.Flag)
            {
                if (op != "eq" && op != "ne" && op != "changes")
                {
                    throw new CommandException(400, field.Name + " is true or false: op is eq, ne or changes, value true or false (default true).");
                }
                if (body.Value != null && !body.Value.Equals("true", StringComparison.OrdinalIgnoreCase) && !body.Value.Equals("false", StringComparison.OrdinalIgnoreCase))
                {
                    throw new CommandException(400, field.Name + " is true or false.");
                }
            }
            if (body.HoldHours.HasValue && (body.HoldHours.Value < 0 || body.HoldHours.Value > MaxHoldHours))
            {
                throw new CommandException(400, "holdHours is from 0 to " + MaxHoldHours + ".");
            }
            if (body.HoldHours.HasValue && body.HoldHours.Value > 0 && (field.Kind == ValueKind.Pulse || op == "changes"))
            {
                throw new CommandException(400, "holdHours needs a condition that holds over time; " + (op == "changes" ? "changes" : field.Name) + " fires on the moment.");
            }
            string mode = (body.Mode ?? "once").Trim().ToLowerInvariant();
            if (mode != "once" && mode != "repeat")
            {
                throw new CommandException(400, "mode is once or repeat.");
            }
            float gap = body.MinGapHours ?? 1f;
            if (gap < 0.1f || gap > MaxHoldHours)
            {
                throw new CommandException(400, "minGapHours is from 0.1 to " + MaxHoldHours + " (default 1).");
            }
            Watch watch = new Watch
            {
                SubjectKind = kind,
                SubjectId = body.Id,
                SubjectDef = body.DefName,
                SubjectText = body.Text,
                SubjectX = body.X,
                SubjectZ = body.Z,
                Field = field,
                FieldArg = arg,
                Op = op,
                Value = field.Kind == ValueKind.Flag && body.Value == null ? "true" : body.Value,
                Once = mode == "once",
                HoldTicks = (int)Math.Round((body.HoldHours ?? 0f) * GenDate.TicksPerHour),
                MinGapTicks = (int)Math.Round(gap * GenDate.TicksPerHour),
                Map = map
            };
            Resolve(watch, map);
            watch.Label = string.IsNullOrWhiteSpace(body.Label) ? AutoLabel(watch) : body.Label.Trim();
            return watch;
        }

        private static void Resolve(Watch watch, Map map)
        {
            switch (watch.SubjectKind)
            {
                case "pawn":
                    {
                        string id = Need(watch.SubjectId, "id", "the pawn's id");
                        watch.Pawn = PawnsFinder.AllMapsWorldAndTemporary_AliveOrDead.FirstOrDefault(pawn => pawn.ThingID == id || pawn.GetUniqueLoadID() == id);
                        if (watch.Pawn == null)
                        {
                            throw new CommandException(404, "No pawn " + id + "; list_pawns gives ids.");
                        }
                        watch.Map = watch.Pawn.MapHeld ?? map;
                        if (watch.FieldArg != null && (watch.Pawn.needs == null || !watch.Pawn.needs.AllNeeds.Any(need => need.def.defName == watch.FieldArg)))
                        {
                            throw new CommandException(400, AgentLog.Name(watch.Pawn) + " has no need " + watch.FieldArg + ". Its needs: " + (watch.Pawn.needs == null ? "none" : string.Join(", ", watch.Pawn.needs.AllNeeds.Select(need => need.def.defName).ToArray())) + ".");
                        }
                        if (watch.Field.Name == "mood" && (watch.Pawn.needs == null || watch.Pawn.needs.mood == null))
                        {
                            throw new CommandException(400, AgentLog.Name(watch.Pawn) + " has no mood.");
                        }
                        break;
                    }
                case "thing":
                    {
                        string id = Need(watch.SubjectId, "id", "the thing's id (find_things, list_buildings, get_building)");
                        watch.Thing = Find.Maps.SelectMany(each => each.listerThings.AllThings).FirstOrDefault(thing => thing.ThingID == id || thing.GetUniqueLoadID() == id);
                        if (watch.Thing == null)
                        {
                            throw new CommandException(404, "No thing " + id + " on any map.");
                        }
                        watch.Map = watch.Thing.MapHeld;
                        watch.Cell = watch.Thing.PositionHeld;
                        if (watch.Field.Name == "built")
                        {
                            watch.Builds = watch.Thing.def.entityDefToBuild as ThingDef;
                            if (!(watch.Thing is Blueprint || watch.Thing is Frame) || watch.Builds == null)
                            {
                                throw new CommandException(400, "built is for a blueprint or frame; " + watch.Thing.LabelShortCap + " is neither. Use exists.");
                            }
                        }
                        break;
                    }
                case "building":
                    watch.Def = Def(watch.SubjectDef, "a building ThingDef defName");
                    if (watch.Def.category != ThingCategory.Building)
                    {
                        throw new CommandException(400, watch.Def.defName + " is not a building.");
                    }
                    break;
                case "resource":
                    watch.Def = Def(watch.SubjectDef, "a ThingDef defName the resource counter tracks");
                    if (!watch.Def.CountAsResource)
                    {
                        throw new CommandException(400, watch.Def.defName + " is not counted as a resource by the game (ThingDef.CountAsResource), so stored would always be 0. Watch an item with kind thing instead.");
                    }
                    break;
                case "room":
                    {
                        IntVec3 cell;
                        if (!string.IsNullOrWhiteSpace(watch.SubjectId))
                        {
                            string[] parts = watch.SubjectId.Split(':');
                            string[] xz = parts.Length >= 3 ? parts[2].Split(',') : new string[0];
                            int x, z;
                            if (parts[0] != "room" || xz.Length != 2 || !int.TryParse(xz[0], out x) || !int.TryParse(xz[1], out z))
                            {
                                throw new CommandException(400, "A room id is as get_environment gives it, such as room:0:122,132:Freezer; or give x and z of a cell in the room.");
                            }
                            cell = new IntVec3(x, 0, z);
                        }
                        else if (watch.SubjectX.HasValue && watch.SubjectZ.HasValue)
                        {
                            cell = new IntVec3(watch.SubjectX.Value, 0, watch.SubjectZ.Value);
                        }
                        else
                        {
                            throw new CommandException(400, "Give id (a room id from get_environment) or x and z.");
                        }
                        if (!cell.InBounds(map))
                        {
                            throw new CommandException(400, "That cell is off the map.");
                        }
                        watch.Cell = cell;
                        break;
                    }
                case "research":
                    if (watch.Field.Name != "current")
                    {
                        watch.Project = DefDatabase<ResearchProjectDef>.GetNamedSilentFail(Need(watch.SubjectDef, "defName", "a ResearchProjectDef defName"));
                        if (watch.Project == null)
                        {
                            throw new CommandException(404, "No research project " + watch.SubjectDef + "; get_research lists them.");
                        }
                    }
                    break;
                case "bill":
                    {
                        string id = Need(watch.SubjectId, "id", "the bill's id (list_production, list_surgeries)");
                        foreach (Map each in Find.Maps)
                        {
                            foreach (ProductionReadService.BillRecord record in ProductionReadService.BillRecords(each))
                            {
                                if (record.Bill.GetUniqueLoadID() == id)
                                {
                                    watch.Bill = record.Bill;
                                    watch.BillHolder = record.Workbench;
                                    watch.Map = each;
                                }
                            }
                            foreach (Pawn pawn in each.mapPawns.AllPawnsSpawned)
                            {
                                Bill bill = pawn.health == null || pawn.health.surgeryBills == null ? null : pawn.health.surgeryBills.Bills.FirstOrDefault(candidate => candidate.GetUniqueLoadID() == id);
                                if (bill != null)
                                {
                                    watch.Bill = bill;
                                    watch.BillHolder = pawn;
                                    watch.Map = each;
                                }
                            }
                        }
                        if (watch.Bill == null)
                        {
                            throw new CommandException(404, "No bill " + id + "; list_production and list_surgeries give bill ids.");
                        }
                        if (watch.Field.Name == "outcome" && !(watch.Bill is Bill_Medical))
                        {
                            throw new CommandException(400, "outcome is for an operation; use state for a production bill.");
                        }
                        break;
                    }
                case "letter":
                    if (!string.IsNullOrWhiteSpace(watch.SubjectDef))
                    {
                        watch.LetterDef = DefDatabase<LetterDef>.GetNamedSilentFail(watch.SubjectDef);
                        if (watch.LetterDef == null)
                        {
                            throw new CommandException(400, "No LetterDef " + watch.SubjectDef + ". Letter defs: " + string.Join(", ", DefDatabase<LetterDef>.AllDefsListForReading.Select(def => def.defName).ToArray()) + ".");
                        }
                    }
                    break;
                case "alert":
                    {
                        string name = Need(watch.SubjectDef, "defName", "the alert's class name, such as Alert_LowFood");
                        watch.AlertType = typeof(Alert).Assembly.GetTypes().FirstOrDefault(type => type.Name == name && typeof(Alert).IsAssignableFrom(type) && !type.IsAbstract);
                        if (watch.AlertType == null)
                        {
                            throw new CommandException(400, "No alert " + name + ". get_events lists the alerts showing with their type, such as Alert_LowFood, Alert_LowMedicine, Alert_NeedDoctor, Alert_MajorBreakRisk.");
                        }
                        break;
                    }
            }
        }

        private static string Need(string value, string name, string what)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new CommandException(400, "Give " + name + ": " + what + ".");
            }
            return value.Trim();
        }

        private static ThingDef Def(string defName, string what)
        {
            ThingDef def = DefDatabase<ThingDef>.GetNamedSilentFail(Need(defName, "defName", what));
            if (def == null)
            {
                throw new CommandException(404, "No ThingDef " + defName + "; search_defs finds them.");
            }
            return def;
        }

        private static string AutoLabel(Watch watch)
        {
            string subject = watch.Pawn != null ? watch.Pawn.LabelShortCap
                : watch.Thing != null ? watch.Thing.LabelShortCap
                : watch.Def != null ? watch.Def.label
                : watch.Project != null ? watch.Project.label
                : watch.Bill != null ? watch.Bill.LabelCap.ToString()
                : watch.AlertType != null ? watch.AlertType.Name
                : watch.SubjectKind == "room" ? "room at " + watch.Cell.x + "," + watch.Cell.z
                : watch.SubjectKind == "letter" ? "letter" + (watch.LetterDef != null ? " " + watch.LetterDef.defName : "") + (string.IsNullOrEmpty(watch.SubjectText) ? "" : " \"" + watch.SubjectText + "\"")
                : watch.SubjectKind;
            string field = watch.FieldArg == null ? watch.Field.Name : "need " + watch.FieldArg;
            string condition = watch.Field.Kind == ValueKind.Pulse ? field : watch.Op == "changes" ? field + " changes" : field + " " + watch.Op + " " + watch.Value;
            return subject + ": " + condition + (watch.HoldTicks > 0 ? " for " + (watch.HoldTicks / (float)GenDate.TicksPerHour) + "h" : "");
        }

        [DataContract]
        internal sealed class NotificationsBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "letters")] public bool? Letters { get; set; }
            [DataMember(Name = "messages")] public bool? Messages { get; set; }
            [DataMember(Name = "alerts")] public bool? Alerts { get; set; }
            [DataMember(Name = "minSeverity")] public string MinSeverity { get; set; }
            [DataMember(Name = "alertHoldMinutes")] public int? AlertHoldMinutes { get; set; }
            [DataMember(Name = "alertGapMinutes")] public int? AlertGapMinutes { get; set; }
            [DataMember(Name = "criticalBypassesHold")] public bool? CriticalBypassesHold { get; set; }
            [DataMember(Name = "rawAlerts")] public bool? RawAlerts { get; set; }
        }

        [DataContract]
        internal sealed class Body
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
            [DataMember(Name = "kind")] public string Kind { get; set; }
            [DataMember(Name = "id")] public string Id { get; set; }
            [DataMember(Name = "defName")] public string DefName { get; set; }
            [DataMember(Name = "text")] public string Text { get; set; }
            [DataMember(Name = "x")] public int? X { get; set; }
            [DataMember(Name = "z")] public int? Z { get; set; }
            [DataMember(Name = "field")] public string Field { get; set; }
            [DataMember(Name = "op")] public string Op { get; set; }
            [DataMember(Name = "value")] public string Value { get; set; }
            [DataMember(Name = "holdHours")] public float? HoldHours { get; set; }
            [DataMember(Name = "mode")] public string Mode { get; set; }
            [DataMember(Name = "minGapHours")] public float? MinGapHours { get; set; }
            [DataMember(Name = "label")] public string Label { get; set; }
        }
    }
}
