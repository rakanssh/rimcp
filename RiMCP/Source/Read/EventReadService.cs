using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using RiMCP.Command;
using Verse;

namespace RiMCP.Read
{
    internal static class EventReadService
    {
        private const int DefaultHistory = 20;
        private const int MaxHistory = 100;
        private const int MaxCulprits = 10;
        private const int MaxTargets = 5;

        private static readonly FieldInfo ActiveAlerts = typeof(AlertsReadout).GetField("activeAlerts", BindingFlags.Instance | BindingFlags.NonPublic);

        public static BridgeResponse GetEvents(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null)
            {
                throw new BridgeException(409, "No game is loaded.");
            }
            int? limit = context.Request.OptionalInt("limit");
            bool full = context.Request.Detail != ReadDetail.Summary;
            HistoryPage history = EventHistory.Page(HistoryEntries(), context.Request.Get("since"),
                Math.Max(1, Math.Min(MaxHistory, limit ?? DefaultHistory)), GameContext.LoadId, RealTime.frameCount, context.Tick, HistoryWatch.Loss);

            object[] dialogs = Interactions.OpenNow.Select(Interactions.Describe).ToArray();
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("dialogs", dialogs.Length == 0 ? null : dialogs),
                Dto.Field("alerts", Alerts(full)),
                Dto.Field("lessons", Lessons()),
                Dto.Field("letters", Letters(context.Tick)),
                Dto.Field("onScreen", OnScreen()),
                Dto.Field("history", Dto.Obj(
                    Dto.Field("entries", history.Entries.Select(entry => Entry(entry, full)).ToArray()),
                    Dto.Field("repeated", history.Repeated.Count == 0 ? null : history.Repeated.Select(entry => Entry(entry, false)).ToArray()),
                    Dto.Field("more", history.More),
                    Dto.Field("reset", history.Reset ? (object)true : null),
                    Dto.Field("incomplete", history.Incomplete ? (object)true : null),
                    Dto.Field("cursor", history.Next.Encode())))));
        }

        private static readonly FieldInfo ReadoutConcepts = typeof(LearningReadout).GetField("activeConcepts", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

        // The Learning helper: the note showing now, which set_game_settings dismissLesson closes,
        // and the concepts listed in its readout. Null while it is off or shows nothing.
        private static object Lessons()
        {
            if (!Prefs.AdaptiveTrainingEnabled || Find.Tutor == null)
            {
                return null;
            }
            Lesson_Note note = Find.ActiveLesson.Current as Lesson_Note;
            List<ConceptDef> concepts = ReadoutConcepts == null ? null : ReadoutConcepts.GetValue(Find.Tutor.learningReadout) as List<ConceptDef>;
            if (note == null && (concepts == null || concepts.Count == 0))
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("note", note == null || note.def == null ? null : Dto.Obj(
                    Dto.Field("defName", note.def.defName),
                    Dto.Field("label", note.def.LabelCap.ToString()),
                    Dto.Field("text", note.def.HelpTextAdjusted.StripTags()))),
                Dto.Field("readout", concepts == null ? null : concepts.Select(def => (object)Dto.Obj(Dto.Field("defName", def.defName), Dto.Field("label", def.LabelCap.ToString()))).ToArray()));
        }

        // The alerts showing now, as the alerts readout holds them; null when there is no readout.
        public static List<Alert> ActiveAlertList()
        {
            UIRoot_Play root = Find.UIRoot as UIRoot_Play;
            return root == null || root.alerts == null || ActiveAlerts == null ? null : ActiveAlerts.GetValue(root.alerts) as List<Alert>;
        }

        // One showing alert of the type: its label, explanation and first culprits.
        public static object AlertSummary(Type type)
        {
            List<Alert> alerts = ActiveAlertList();
            Alert alert = alerts == null ? null : alerts.FirstOrDefault(each => each.GetType() == type);
            if (alert == null)
            {
                return Dto.Obj(Dto.Field("type", type.Name), Dto.Field("active", false));
            }
            AlertReport report = alert.GetReport();
            return Dto.Obj(
                Dto.Field("type", type.Name),
                Dto.Field("active", true),
                Dto.Field("label", alert.Label.StripTags()),
                Dto.Field("explanation", alert.GetExplanation().ToString().StripTags()),
                Dto.Field("culprits", report.AllCulprits.Take(10).Select(Target).Where(target => target != null).ToArray()));
        }

        private static List<object> Alerts(bool full)
        {
            List<object> alerts = new List<object>();
            UIRoot_Play root = Find.UIRoot as UIRoot_Play;
            List<Alert> active = root == null || root.alerts == null || ActiveAlerts == null ? null : ActiveAlerts.GetValue(root.alerts) as List<Alert>;
            if (active == null)
            {
                return alerts;
            }
            foreach (Alert alert in active.ToList().OrderByDescending(alert => alert.Priority))
            {
                try
                {
                    AlertReport report = alert.GetReport();
                    if (!report.active)
                    {
                        continue;
                    }
                    string label = alert.Label;
                    List<object> culprits = report.AllCulprits.Select(Target).Where(target => target != null).ToList();
                    alerts.Add(Dto.Obj(
                        Dto.Field("type", alert.GetType().Name),
                        Dto.Field("label", Clean(string.IsNullOrEmpty(label) ? alert.GetLabel() : label)),
                        Dto.Field("priority", alert.Priority.ToString()),
                        Dto.Field("explanation", full ? Clean(alert.GetExplanation().ToString()) : null),
                        Dto.Field("culprits", culprits.Count == 0 ? null : culprits.Take(MaxCulprits).ToArray()),
                        Dto.Field("culpritCount", culprits.Count == 0 ? null : (object)culprits.Count),
                        Dto.Field("truncated", culprits.Count > MaxCulprits ? (object)true : null)));
                }
                catch (Exception)
                {
                    // An alert that cannot report itself now is left out, as it would draw nothing.
                }
            }
            return alerts;
        }

        private static List<object> Letters(int tick)
        {
            List<object> letters = new List<object>();
            if (Find.LetterStack == null)
            {
                return letters;
            }
            foreach (Letter letter in Find.LetterStack.LettersListForReading.ToList())
            {
                if (!letter.CanShowInLetterStack)
                {
                    continue;
                }
                ChoiceLetter choice = letter as ChoiceLetter;
                LetterWithTimeout timed = letter as LetterWithTimeout;
                Quest quest = choice == null || choice.quest == null || choice.quest.hidden ? null : choice.quest;
                List<LetterChoice> choices = choice == null ? new List<LetterChoice>() : LetterChoices.Of(choice);
                bool answerable = LetterChoices.Answerable(choices);
                letters.Add(Dto.Obj(
                    Dto.Field("id", letter.ID),
                    Dto.Field("label", Clean(letter.Label.ToString())),
                    Dto.Field("type", letter.def == null ? null : letter.def.defName),
                    Dto.Field("tick", letter.arrivalTick),
                    Dto.Field("text", Clean(choice != null ? choice.Text.ToString() : ((IArchivable)letter).ArchivedTooltip)),
                    Dto.Field("faction", letter.relatedFaction == null ? null : letter.relatedFaction.Name),
                    Dto.Field("quest", quest == null ? null : Dto.Obj(Dto.Field("id", quest.id), Dto.Field("name", Clean(quest.name)))),
                    Dto.Field("expiresInTicks", timed != null && timed.TimeoutActive ? (object)Math.Max(0, timed.disappearAtTick - tick) : null),
                    Dto.Field("canDismiss", letter.CanDismissWithRightClick),
                    Dto.Field("postedBy", AgentLog.PostedBy(letter.GetUniqueLoadID())),
                    Dto.Field("targets", Targets(letter.lookTargets)),
                    // A letter with its own window, which cannot be dismissed, is answered by the player.
                    Dto.Field("answeredBy", choice == null && !letter.CanDismissWithRightClick ? "player" : null),
                    Dto.Field("reason", choice == null && !letter.CanDismissWithRightClick ? LeftToPlayer(letter) : null),
                    Dto.Field("growthMoment", letter is ChoiceLetter_GrowthMoment ? GrowthMomentService.Describe((ChoiceLetter_GrowthMoment)letter) : null),
                    Dto.Field("tool", letter is ChoiceLetter_GrowthMoment ? "choose_growth_moment" : null),
                    Dto.Field("revision", answerable ? LetterChoices.Revision(GameContext.LoadId, letter, choices) : null),
                    Dto.Field("options", answerable ? choices.Select(option => (object)Dto.Obj(
                        Dto.Field("id", option.Id),
                        Dto.Field("text", option.Text),
                        Dto.Field("disabledReason", option.DisabledReason))).ToArray() : null)));
            }
            return letters;
        }

        public static string LeftToPlayer(Letter letter)
        {
            return letter is ChoiceLetter_GrowthMoment
                ? "is a child's growth moment: choose its passions and trait with choose_growth_moment."
                : "opens its own window, which agents cannot answer yet; it is left to the player.";
        }

        private static List<HistoryEntry> HistoryEntries()
        {
            Archive archive = Find.Archive;
            return archive == null ? new List<HistoryEntry>() : archive.ArchivablesListForReading.Where(archivable => archivable != null).Select(HistoryEntry.Of).ToList();
        }

        private static object Entry(HistoryEntry entry, bool full)
        {
            IArchivable archivable = (IArchivable)entry.Source;
            Letter letter = archivable as Letter;
            Message message = archivable as Message;
            string label = Clean(archivable.ArchivedLabel);
            string text = full && message == null ? Clean(archivable.ArchivedTooltip) : null;
            return Dto.Obj(
                Dto.Field("id", entry.LoadId),
                Dto.Field("kind", letter != null ? "letter" : message != null ? "message" : archivable is ArchivedDialog ? "dialog" : archivable.GetType().Name),
                Dto.Field("type", letter != null && letter.def != null ? letter.def.defName : message != null && message.def != null ? message.def.defName : null),
                Dto.Field("tick", entry.Tick),
                Dto.Field("label", label),
                Dto.Field("text", text == label ? null : text),
                Dto.Field("waiting", letter != null && Find.LetterStack != null && Find.LetterStack.LettersListForReading.Contains(letter) ? (object)true : null),
                Dto.Field("postedBy", AgentLog.PostedBy(entry.LoadId)),
                Dto.Field("targets", Targets(archivable.LookTargets)));
        }

        // Messages on screen now that the History tab does not keep (the game's refusals and
        // failures, such as a job's "cannot reach"), with the pawns and things they point at.
        private static object[] OnScreen()
        {
            HashSet<IArchivable> kept = Find.Archive == null ? new HashSet<IArchivable>() : new HashSet<IArchivable>(Find.Archive.ArchivablesListForReading);
            object[] messages = GameMessages.LiveNow().Where(message => !kept.Contains(message)).Select(message => (object)LiveMessage(message)).ToArray();
            return messages.Length == 0 ? null : messages;
        }

        public static Dictionary<string, object> LiveMessage(Message message)
        {
            return Dto.Obj(
                Dto.Field("text", Clean(message.text)),
                Dto.Field("type", message.def == null ? null : message.def.defName),
                Dto.Field("tick", ((IArchivable)message).CreatedTicksGame),
                Dto.Field("targets", Targets(message.lookTargets)));
        }

        internal static object Targets(LookTargets lookTargets)
        {
            if (lookTargets == null || lookTargets.targets == null)
            {
                return null;
            }
            object[] targets = lookTargets.targets.Select(Target).Where(target => target != null).Take(MaxTargets).ToArray();
            return targets.Length == 0 ? null : targets;
        }

        public static object Target(GlobalTargetInfo target)
        {
            if (!target.IsValid)
            {
                return null;
            }
            if (target.HasThing)
            {
                Thing thing = target.Thing;
                Pawn pawn = thing as Pawn;
                Map map = thing.Destroyed ? null : thing.MapHeld;
                return Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(thing)),
                    Dto.Field("label", Clean(pawn != null ? pawn.LabelShortCap : thing.LabelCap)),
                    Dto.Field("mapId", map == null ? null : map.uniqueID.ToString()),
                    Dto.Field("position", map == null ? null : ReadUtil.Cell(thing.PositionHeld)));
            }
            if (target.HasWorldObject)
            {
                WorldObject worldObject = target.WorldObject;
                return Dto.Obj(
                    Dto.Field("worldObjectId", worldObject.ID),
                    Dto.Field("label", Clean(worldObject.LabelCap)),
                    Dto.Field("tile", ReadUtil.TileId(worldObject.Tile)));
            }
            if (target.Map != null && target.Cell.IsValid)
            {
                return Dto.Obj(
                    Dto.Field("mapId", target.Map.uniqueID.ToString()),
                    Dto.Field("position", ReadUtil.Cell(target.Cell)));
            }
            return Dto.Obj(Dto.Field("tile", ReadUtil.TileId(target.Tile)));
        }

        internal static string Clean(string text)
        {
            return string.IsNullOrEmpty(text) ? text : text.StripTags().Trim();
        }
    }
}
