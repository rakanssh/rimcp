using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using RiMCP.Bridge;
using Verse;
using RimWorld.Planet;

namespace RiMCP.Read
{
    internal static class QuestWorldReadService
    {
        private static readonly string[] QuestTabs = { "available", "active", "historical" };

        public static BridgeResponse ListQuests(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            string tab = context.Request.Get("tab");
            if (!string.IsNullOrEmpty(tab) && !QuestTabs.Contains(tab))
            {
                throw new BridgeException(400, "Field 'tab' must be available, active, or historical.");
            }

            List<Quest> quests = Current.Game == null || Find.QuestManager == null ? new List<Quest>() : Find.QuestManager.QuestsListForReading.ToList();
            IEnumerable<Quest> source = QuestTabs
                .Where(each => string.IsNullOrEmpty(tab) || each == tab)
                .SelectMany(each => InTabOrder(quests.Where(quest => TabOf(quest) == each), each));
            Page<Quest> page = new Page<Quest>(source, context.Request);
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("quests", page.Items.Select(quest => SerializeQuest(quest, context.Request.Detail)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }

        // Dismissed quests are listed under Historical, from where they can be restored.
        private static string TabOf(Quest quest)
        {
            if (quest.hidden || quest.hiddenInUI)
            {
                return null;
            }
            if (quest.Historical || quest.dismissed)
            {
                return "historical";
            }
            return quest.State == QuestState.NotYetAccepted ? "available" : quest.State == QuestState.Ongoing ? "active" : null;
        }

        private static IEnumerable<Quest> InTabOrder(IEnumerable<Quest> quests, string tab)
        {
            switch (tab)
            {
                case "available":
                    return quests.OrderBy(quest => quest.TicksUntilExpiry);
                case "active":
                    return quests.OrderBy(quest => quest.TicksSinceAccepted);
                default:
                    return quests.OrderBy(quest => quest.TicksSinceCleanup);
            }
        }

        public static BridgeResponse ListWorld(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            FactionManager factions = Find.World == null ? null : Find.FactionManager;

            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("playerFaction", factions == null ? null : SerializeFaction(Faction.OfPlayer)),
                Dto.Field("factions", factions == null ? new object[0] : factions.AllFactionsListForReading.Select(SerializeFaction).ToArray()),
                Dto.Field("worldObjects", SerializeWorldObjects(context.Request))));
        }

        private static object SerializeQuest(Quest quest, ReadDetail detail)
        {
            Dictionary<string, object> dto = Dto.Obj(
                Dto.Field("id", quest.id),
                Dto.Field("name", quest.name),
                Dto.Field("tab", TabOf(quest)),
                Dto.Field("state", quest.State.ToString()),
                Dto.Field("root", quest.root == null ? null : quest.root.defName),
                Dto.Field("accepted", quest.EverAccepted),
                Dto.Field("dismissed", quest.dismissed ? (object)true : null));
            if (quest.State == QuestState.NotYetAccepted)
            {
                AddAcceptance(dto, quest);
            }
            else if (quest.EverAccepted)
            {
                AddAccepted(dto, quest);
            }
            if (detail != ReadDetail.Summary)
            {
                dto["description"] = quest.description.ToString().StripTags();
                AddPanel(dto, quest);
            }
            return dto;
        }

        // What the Quests tab's right-hand panel shows for a quest (MainTabWindow_Quests
        // DoSelectedQuestInfo), and nothing it does not: quest parts are never listed by class, so
        // an outcome the game hides (a betrayal it may add later) stays hidden.
        private static void AddPanel(Dictionary<string, object> dto, Quest quest)
        {
            // Parts sorted as the tab sorts them, by when they were enabled.
            List<QuestPart> parts = quest.PartsListForReading.OrderBy(part => part is QuestPartActivable ? ((QuestPartActivable)part).EnableTick : 0).ToList();
            // DoDescription: the text of each part that is not a disabled activable.
            dto["descriptionParts"] = Strings(parts
                .Where(part => !(part is QuestPartActivable) || ((QuestPartActivable)part).State == QuestPartState.Enabled)
                .Select(part => Safe(() => part.DescriptionPart)));
            // DoRightAlignedInfo: an ongoing quest's time limits, from its enabled parts.
            if (quest.State == QuestState.Ongoing)
            {
                List<object> limits = new List<object>();
                foreach (QuestPartActivable part in parts.OfType<QuestPartActivable>().Where(part => part.State == QuestPartState.Enabled))
                {
                    string text = Safe(() => part.ExpiryInfoPart);
                    if (string.IsNullOrEmpty(text))
                    {
                        continue;
                    }
                    QuestPart_Delay delay = part as QuestPart_Delay;
                    limits.Add(Dto.Obj(
                        Dto.Field("text", text.StripTags()),
                        Dto.Field("ticksLeft", delay == null ? null : (object)delay.TicksLeft),
                        Dto.Field("tip", NullIfEmpty(Safe(() => part.ExpiryInfoPartTip)))));
                }
                dto["timeLimits"] = limits.Count == 0 ? null : limits.ToArray();
            }
            // DoLookTargets: what the tab offers to jump to; a player home map is not a target.
            List<object> targets = new List<object>();
            // Quest.QuestLookTargets, part by part, so one part that cannot answer loses only itself.
            foreach (GlobalTargetInfo target in parts.SelectMany(part => Safe(() => part.QuestLookTargets.ToList()) ?? new List<GlobalTargetInfo>()).Distinct())
            {
                MapParent home = target.WorldObject as MapParent;
                if (!true.Equals(Safe(() => (object)CameraJumper.CanJump(target))) || (home != null && home.HasMap && home.Map.IsPlayerHome))
                {
                    continue;
                }
                object dtoTarget = Target(target);
                if (dtoTarget != null)
                {
                    targets.Add(dtoTarget);
                }
            }
            dto["lookTargets"] = targets.Count == 0 ? null : targets.ToArray();
            // DoSelectTargets: a part's button that selects pawns or things, with its label.
            List<object> selects = new List<object>();
            foreach (QuestPart part in parts)
            {
                List<GlobalTargetInfo> chosen = Safe(() => part.QuestSelectTargets.ToList()) ?? new List<GlobalTargetInfo>();
                if (chosen.Count > 0)
                {
                    selects.Add(Dto.Obj(
                        Dto.Field("label", NullIfEmpty(Safe(() => part.QuestSelectTargetsLabel))),
                        Dto.Field("targets", chosen.Select(Target).Where(each => each != null).ToArray())));
                }
            }
            dto["selectTargets"] = selects.Count == 0 ? null : selects.ToArray();
            // DoFactionInfo, unless the quest hides it.
            if (quest.root != null && !quest.root.hideInvolvedFactionsInfo)
            {
                object[] factions = parts.SelectMany(part => Safe(() => part.InvolvedFactions.ToList()) ?? new List<Faction>()).Distinct().Where(faction => faction != null && !faction.Hidden && !faction.IsPlayer).Select(faction => (object)faction.Name).ToArray();
                dto["factions"] = factions.Length == 0 ? null : factions;
            }
            // DoDefHyperlinks: links the tab shows, a hidden quest's left out.
            object[] links = (Safe(() => quest.Hyperlinks.ToList()) ?? new List<Dialog_InfoCard.Hyperlink>())
                .Where(link => link.quest == null || (!link.quest.hidden && !quest.hidden))
                .Select(link => (object)Dto.Obj(
                    Dto.Field("label", link.Label.StripTags()),
                    Dto.Field("def", link.def == null ? null : link.def.defName),
                    Dto.Field("questId", link.quest == null ? null : (object)link.quest.id)))
                .ToArray();
            dto["hyperlinks"] = links.Length == 0 ? null : links;
        }

        private static object Target(GlobalTargetInfo target)
        {
            if (!target.IsValid)
            {
                return null;
            }
            Pawn pawn = target.Thing as Pawn;
            if (pawn != null)
            {
                return Dto.Obj(Dto.Field("pawnId", ReadUtil.ThingId(pawn)), Dto.Field("label", ReadUtil.PawnName(pawn)));
            }
            if (target.HasThing)
            {
                Thing thing = target.Thing;
                return Dto.Obj(Dto.Field("thingId", ReadUtil.ThingId(thing)), Dto.Field("label", thing.LabelCap.StripTags()),
                    Dto.Field("x", thing.SpawnedOrAnyParentSpawned ? (object)thing.PositionHeld.x : null), Dto.Field("z", thing.SpawnedOrAnyParentSpawned ? (object)thing.PositionHeld.z : null));
            }
            if (target.HasWorldObject)
            {
                WorldObject worldObject = target.WorldObject;
                return Dto.Obj(Dto.Field("worldObjectId", worldObject.ID), Dto.Field("label", worldObject.LabelCap.StripTags()), Dto.Field("tile", ReadUtil.TileId(worldObject.Tile)),
                    Dto.Field("travel", worldObject is MapParent && ((MapParent)worldObject).HasMap && ((MapParent)worldObject).Map.IsPlayerHome ? null : Travel(worldObject.Tile)));
            }
            if (target.Map != null && target.Cell.IsValid)
            {
                return Dto.Obj(Dto.Field("x", target.Cell.x), Dto.Field("z", target.Cell.z));
            }
            return null;
        }

        private static object[] Strings(IEnumerable<string> texts)
        {
            object[] list = texts.Where(text => !string.IsNullOrWhiteSpace(text)).Select(text => (object)text.StripTags()).ToArray();
            return list.Length == 0 ? null : list;
        }

        private static string NullIfEmpty(string text)
        {
            return string.IsNullOrWhiteSpace(text) ? null : text.StripTags();
        }

        // A part's text getter that throws must not lose the rest of the quest.
        private static T Safe<T>(Func<T> read) where T : class
        {
            try
            {
                return read();
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static void AddAcceptance(Dictionary<string, object> dto, Quest quest)
        {
            AcceptanceReport report = QuestUtility.CanAcceptQuest(quest);
            dto["canAccept"] = report.Accepted;
            if (!report.Accepted && !string.IsNullOrEmpty(report.Reason))
            {
                dto["reason"] = report.Reason.StripTags();
            }
            List<string> unmet = quest.PartsListForReading
                .OfType<QuestPart_RequirementsToAccept>()
                .Where(part => part.ShowInRequirementBox)
                .Select(part => part.CanAccept())
                .Where(result => !result.Accepted && !string.IsNullOrEmpty(result.Reason))
                .Select(result => result.Reason.StripTags())
                .Distinct()
                .ToList();
            if (unmet.Count > 0)
            {
                dto["unmetRequirements"] = unmet;
            }
            if (quest.TicksUntilExpiry > 0)
            {
                dto["expiresInTicks"] = quest.TicksUntilExpiry;
            }

            bool needsAccepter;
            QuestPart_Choice choice = quest.PartsListForReading.OfType<QuestPart_Choice>().FirstOrDefault();
            if (choice == null)
            {
                needsAccepter = quest.RequiresAccepter;
                dto["needsAccepter"] = needsAccepter;
            }
            else
            {
                List<object> rewards = new List<object>();
                needsAccepter = false;
                for (int i = 0; i < choice.choices.Count; i++)
                {
                    QuestPart_Choice.Choice option = choice.choices[i];
                    if (option.rewards.Count == 0)
                    {
                        continue;
                    }
                    bool needs = ChoiceNeedsAccepter(quest, choice, option);
                    needsAccepter |= needs;
                    Dictionary<string, object> reward = Rewards(option);
                    reward["index"] = i;
                    reward["needsAccepter"] = needs;
                    rewards.Add(reward);
                }
                dto["rewardChoices"] = rewards;
            }
            if (needsAccepter)
            {
                dto["accepters"] = PawnsFinder.AllMapsCaravansAndTravellingTransporters_Alive_FreeColonists_NoSuspended
                    .Where(pawn => QuestUtility.CanPawnAcceptQuest(pawn, quest))
                    .Select(pawn => (object)Dto.Obj(Dto.Field("id", ReadUtil.ThingId(pawn)), Dto.Field("name", ReadUtil.PawnName(pawn))))
                    .ToArray();
            }
        }

        // As the Quests tab decides it: the other rewards' parts are dropped before asking.
        internal static bool ChoiceNeedsAccepter(Quest quest, QuestPart_Choice choice, QuestPart_Choice.Choice chosen)
        {
            HashSet<QuestPart> dropped = new HashSet<QuestPart>(choice.choices
                .Where(other => other != chosen)
                .SelectMany(other => other.questParts)
                .Where(part => !chosen.questParts.Contains(part)));
            return quest.PartsListForReading.Any(part => !dropped.Contains(part) && part.RequiresAccepter);
        }

        private static void AddAccepted(Dictionary<string, object> dto, Quest quest)
        {
            Pawn accepter = quest.AccepterPawn;
            if (accepter != null)
            {
                dto["accepter"] = Dto.Obj(Dto.Field("id", ReadUtil.ThingId(accepter)), Dto.Field("name", ReadUtil.PawnName(accepter)));
            }
            else if (!string.IsNullOrEmpty(quest.AccepterPawnLabelCap))
            {
                dto["accepter"] = Dto.Obj(Dto.Field("name", quest.AccepterPawnLabelCap.StripTags()));
            }
            // Accepting for a reward drops the others, leaving the one chosen.
            QuestPart_Choice choice = quest.PartsListForReading.OfType<QuestPart_Choice>().FirstOrDefault();
            if (choice != null && choice.choices.Count == 1 && choice.choices[0].rewards.Count > 0)
            {
                dto["reward"] = Rewards(choice.choices[0]);
            }
        }

        internal static Dictionary<string, object> Rewards(QuestPart_Choice.Choice choice)
        {
            return Dto.Obj(
                Dto.Field("rewards", choice.rewards.Select(RewardLabel).Where(label => !string.IsNullOrEmpty(label)).ToArray()),
                Dto.Field("value", (int)Math.Round(choice.rewards.Sum(reward => reward.TotalMarketValue))));
        }

        private static string RewardLabel(Reward reward)
        {
            try
            {
                Reward_Items items = reward as Reward_Items;
                if (items != null)
                {
                    return string.Join(", ", items.ItemsListForReading.Select(item => item.LabelCap.StripTags()).ToArray());
                }
                Reward_Goodwill goodwill = reward as Reward_Goodwill;
                if (goodwill != null)
                {
                    return goodwill.amount.ToString("+0;-0") + " goodwill with " + (goodwill.faction == null ? "a faction" : goodwill.faction.Name);
                }
                Reward_RoyalFavor favor = reward as Reward_RoyalFavor;
                if (favor != null)
                {
                    return favor.amount + " royal favor with " + (favor.faction == null ? "a faction" : favor.faction.Name);
                }
                Reward_Pawn pawn = reward as Reward_Pawn;
                if (pawn != null && pawn.pawn != null)
                {
                    return pawn.pawn.LabelCap.StripTags();
                }
                string description = reward.GetDescription(default(RewardsGeneratorParams));
                if (!string.IsNullOrEmpty(description))
                {
                    return description.StripTags().Split('\n')[0].Trim();
                }
            }
            catch (Exception)
            {
            }
            string name = reward.GetType().Name;
            return name.StartsWith("Reward_") ? name.Substring("Reward_".Length) : name;
        }

        private static object SerializeFaction(Faction faction)
        {
            return SummaryDto.FactionStatus(faction);
        }

        private static object SerializeWorldObjects(ReadRequest request)
        {
            if (Find.World == null || Find.WorldObjects == null)
            {
                return new object[0];
            }
            IEnumerable<WorldObject> source = Find.WorldObjects.AllWorldObjects
                .OrderBy(obj => obj.def == null ? "" : obj.def.defName, StringComparer.Ordinal)
                .ThenBy(obj => obj.ID);
            Page<WorldObject> page = new Page<WorldObject>(source, request);
            return Dto.Obj(
                Dto.Field("truncated", page.Truncated),
                Dto.Field("nextCursor", page.NextCursor),
                Dto.Field("items", page.Items.Select(obj => SerializeWorldObject(obj, request.Wants("travel"))).ToArray()));
        }

        // The colony map the route planner starts from: the current map if it is a home, else any.
        internal static Map HomeMap()
        {
            Map current = Find.CurrentMap;
            return current != null && current.IsPlayerHome ? current : Find.AnyPlayerHomeMap;
        }

        // The world route planner's estimate (WorldRoutePlanner with no caravan chosen): a world
        // path from the colony's tile, timed by CaravanArrivalTimeEstimator at the planner's
        // average of 3464 ticks per tile, which follows terrain, rivers, roads, season and the
        // nightly rest. A real caravan's own speed (its slowest pawn, its load) changes it.
        internal const int PlannerTicksPerMove = 3464;

        internal static object Travel(PlanetTile to)
        {
            Map home = HomeMap();
            if (home == null || !to.Valid)
            {
                return null;
            }
            PlanetTile from = home.Tile;
            if (from == to)
            {
                return Dto.Obj(Dto.Field("from", ReadUtil.TileId(from)), Dto.Field("days", 0f));
            }
            if (from.Layer != to.Layer)
            {
                return Dto.Obj(Dto.Field("from", ReadUtil.TileId(from)), Dto.Field("unreachable", "On another layer of the world; a caravan cannot walk there."));
            }
            WorldPath path = from.Layer.Pather.FindPath(from, to, null);
            try
            {
                if (path == null || !path.Found)
                {
                    return Dto.Obj(Dto.Field("from", ReadUtil.TileId(from)), Dto.Field("unreachable", "No overland path from the colony."));
                }
                int ticks = CaravanArrivalTimeEstimator.EstimatedTicksToArrive(from, to, path, 0f, PlannerTicksPerMove, GenTicks.TicksAbs);
                return Dto.Obj(
                    Dto.Field("from", ReadUtil.TileId(from)),
                    Dto.Field("tiles", path.NodesLeftCount - 1),
                    Dto.Field("days", (float)Math.Round(ticks / (float)GenDate.TicksPerDay, 1)),
                    Dto.Field("basis", "The world route planner's estimate for an average caravan on foot; list_caravans with tile times a real one."));
            }
            finally
            {
                if (path != null && path != WorldPath.NotFound)
                {
                    path.ReleaseToPool();
                }
            }
        }

        private static object SerializeWorldObject(WorldObject worldObject, bool travel)
        {
            return Dto.Obj(
                Dto.Field("id", worldObject.ID),
                Dto.Field("def", ReadUtil.Def(worldObject.def)),
                Dto.Field("label", worldObject.LabelCap),
                Dto.Field("tile", ReadUtil.TileId(worldObject.Tile)),
                Dto.Field("faction", worldObject.Faction == null ? null : worldObject.Faction.Name),
                Dto.Field("travel", travel ? Travel(worldObject.Tile) : null));
        }
    }
}
