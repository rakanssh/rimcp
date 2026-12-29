using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // The character card's rename and banish buttons, with their rules.
    internal static class PawnIdentityService
    {
        public const int FirstMax = 12;
        public const int NickMax = 16;
        public const int LastMax = 12;

        public static BridgeResponse RenamePawn(BridgeRequest request, RouteMatch route)
        {
            RenameBody body = CommandUtil.ReadBody<RenameBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            ValidateNames(body);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("rename_pawn", requestId, context.Map, route["pawnId"], body.First, body.Nick, body.Last);
            return CommandReceipts.Once(context, key, () =>
            {
                Pawn pawn = CommandUtil.ResolveSpawnedPawn(context, route["pawnId"]);
                string before = pawn.Name == null ? pawn.LabelShortCap : pawn.Name.ToStringFull;
                AgentLog.About("Rename " + AgentLog.Name(pawn), pawn);
                string refusal = RenameRefusal(pawn);
                if (refusal != null)
                {
                    throw new CommandException(409, refusal);
                }
                Name name;
                if (pawn.RaceProps.Humanlike)
                {
                    NameTriple current = pawn.Name as NameTriple;
                    string first = Pick(body.First, current == null ? null : current.First);
                    string last = Pick(body.Last, current == null ? null : current.Last);
                    string nick = Pick(body.Nick, current == null ? null : current.Nick);
                    if (string.IsNullOrEmpty(first) || string.IsNullOrEmpty(nick))
                    {
                        throw new CommandException(400, "A person needs a first name and a nickname.");
                    }
                    name = new NameTriple(first, nick, last ?? "");
                }
                else
                {
                    if (body.First != null || body.Last != null)
                    {
                        throw new CommandException(400, "An animal or mech has one name: give nick.");
                    }
                    if (string.IsNullOrWhiteSpace(body.Nick))
                    {
                        throw new CommandException(400, "Give nick, the new name.");
                    }
                    name = new NameSingle(body.Nick.Trim());
                }
                bool changed = pawn.Name == null || pawn.Name.ToStringFull != name.ToStringFull;
                if (changed)
                {
                    pawn.Name = name;
                    AgentLog.Done("Renamed " + before + " to " + name.ToStringFull, pawn);
                }
                else
                {
                    AgentLog.NoChange(before + " already had that name", pawn);
                }
                return new CommandResult(changed, Dto.Obj(
                    Dto.Field("pawn", CommandUtil.PawnSummary(pawn)),
                    Dto.Field("previousName", before),
                    Dto.Field("name", name.ToStringFull),
                    Dto.Field("outcome", changed ? "applied" : "alreadySatisfied")));
            });
        }

        private static string Pick(string given, string current)
        {
            return given == null ? current : given.Trim();
        }

        // As the rename window: lengths and the characters the character card accepts.
        internal static void ValidateNames(RenameBody body)
        {
            if (body.First == null && body.Nick == null && body.Last == null)
            {
                throw new CommandException(400, "Give first, nick, or last.");
            }
            Check("first", body.First, FirstMax);
            Check("nick", body.Nick, NickMax);
            Check("last", body.Last, LastMax);
        }

        private static void Check(string field, string value, int max)
        {
            if (value == null)
            {
                return;
            }
            string trimmed = value.Trim();
            if (trimmed.Length > max)
            {
                throw new CommandException(400, "Field '" + field + "' is at most " + max + " characters.");
            }
            if (!CharacterCardUtility.ValidNameRegex.IsMatch(trimmed))
            {
                throw new CommandException(400, "Field '" + field + "' may hold letters, digits, spaces, apostrophes, hyphens and periods.");
            }
        }

        internal static string RenameRefusal(Pawn pawn)
        {
            if (pawn.Faction != Faction.OfPlayer && !pawn.IsColonist)
            {
                return "Only the colony's own pawns and animals can be renamed.";
            }
            if (pawn.RaceProps.Humanlike && !pawn.IsColonist && !pawn.IsColonySubhuman)
            {
                return "Only colonists can be renamed.";
            }
            return null;
        }

        public static BridgeResponse BanishPawn(BridgeRequest request, RouteMatch route)
        {
            BanishBody body = CommandUtil.ReadBody<BanishBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = body.Confirm == true ? RequestKey.For("banish_pawn", requestId, context.Map, route["pawnId"]) : null;
            return CommandReceipts.Once(context, key, () =>
            {
                Pawn pawn = CommandUtil.ResolveSpawnedPawn(context, route["pawnId"]);
                string asked = "Banish " + AgentLog.Name(pawn);
                Dictionary<string, object> data = Dto.Obj(Dto.Field("pawn", CommandUtil.PawnSummary(pawn)));
                string refusal = BanishRefusal(pawn);
                if (refusal != null)
                {
                    if (body.Confirm == true)
                    {
                        AgentLog.Refused(asked, refusal, pawn);
                    }
                    data["outcome"] = "rejected";
                    data["reason"] = refusal;
                    return new CommandResult(false, data);
                }
                // The confirmation the game asks first: what banishing costs, such as mood or death.
                data["consequences"] = PawnBanishUtility.GetBanishPawnDialogText(pawn).ToString().StripTags();
                if (body.Confirm != true)
                {
                    data["outcome"] = "needsConfirm";
                    return new CommandResult(false, data);
                }
                AgentLog.About(asked, pawn);
                AgentLog.Decision();
                PawnBanishUtility.Banish(pawn, true);
                AgentLog.Done("Banished " + pawn.LabelShortCap, pawn);
                data["outcome"] = "applied";
                return new CommandResult(true, data);
            });
        }

        // As the character card's banish button (and the Animals tab's for animals).
        internal static string BanishRefusal(Pawn pawn)
        {
            bool animal = pawn.RaceProps.Animal && pawn.Faction == Faction.OfPlayer;
            if (!pawn.IsFreeColonist && !animal)
            {
                return "Only free colonists and colony animals can be banished.";
            }
            if (!pawn.Spawned || QuestUtility.IsQuestLodger(pawn))
            {
                return pawn.LabelShortCap + " cannot be banished now; a quest guest leaves when the quest ends.";
            }
            if (pawn.Downed)
            {
                return "MessageCantBanishDownedPawn".Translate(pawn.LabelShort, pawn).AdjustedFor(pawn).ToString().StripTags();
            }
            return null;
        }

        [DataContract]
        internal sealed class RenameBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "first")] public string First { get; set; }
            [DataMember(Name = "nick")] public string Nick { get; set; }
            [DataMember(Name = "last")] public string Last { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }

        [DataContract]
        internal sealed class BanishBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "confirm")] public bool? Confirm { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
