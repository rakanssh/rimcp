using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Reforming a fluid ideoligion (Ideology), as Dialog_ReformIdeo does: on a copy of it
    // (IdeoGenerator.MakeIdeo, Ideo.CopyTo), one of its choose-one changes (the structure, adding or
    // removing one meme, or the styles), then precepts and names as the reform screen edits them;
    // Done asks the game (IdeoDevelopmentUtility.ConfirmChangesToIdeo), which warns first when
    // precepts would be lost, and applies the copy (ApplyChangesToIdeo).
    internal static partial class SetupCommandService
    {
        public static BridgeResponse ReformIdeoligion(BridgeRequest request, RouteMatch route)
        {
            ReformBody body = CommandUtil.ReadBody<ReformBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (!ModsConfig.IdeologyActive)
            {
                throw new CommandException(409, "Reforming needs the Ideology DLC.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            List<PreceptEdit> edits = (body.Precepts ?? new PreceptEdit[0]).ToList();
            if (edits.Count > 40 || edits.Any(edit => edit == null))
            {
                throw new CommandException(400, "Field 'precepts' takes up to 40 edits.");
            }
            foreach (PreceptEdit edit in edits)
            {
                ValidateEdit(edit);
            }
            RequestKey key = RequestKey.For("reform_ideoligion", requestId, context.Map, route["ideoId"], body.Structure, body.Memes == null ? null : string.Join(",", body.Memes), body.Styles == null ? null : string.Join(",", body.Styles), body.Name, body.Adjective, body.MemberName, edits.Count, body.Preview == true);
            return CommandReceipts.Once(context, key, () => Reform(context, route["ideoId"], body, edits));
        }

        private static CommandResult Reform(CommandContext context, string ideoId, ReformBody body, List<PreceptEdit> edits)
        {
            Ideo ideo = Faction.OfPlayer.ideos == null ? null : Faction.OfPlayer.ideos.AllIdeos.FirstOrDefault(each => each.GetUniqueLoadID() == ideoId || each.id.ToString() == ideoId || each.name == ideoId);
            if (ideo == null)
            {
                throw new CommandException(404, "The colony has no ideoligion '" + ideoId + "'; get_ideoligion lists them.");
            }
            string asked = "Reform " + ideo.name;
            if (!ideo.Fluid)
            {
                throw new CommandException(409, ideo.name + " is not fluid; only a fluid ideoligion can be reformed.");
            }
            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("ideoligion", ideo.name),
                Dto.Field("developmentPoints", ideo.development.Points),
                Dto.Field("pointsToReform", ideo.development.NextReformationDevelopmentPoints));
            if (!ideo.development.CanReformNow)
            {
                data["outcome"] = "rejected";
                data["reason"] = "It has " + ideo.development.Points + " of the " + ideo.development.NextReformationDevelopmentPoints + " development points a reform needs; rituals and conversions earn them.";
                if (body.Preview != true)
                {
                    AgentLog.Refused(asked, (string)data["reason"]);
                }
                return new CommandResult(false, data);
            }
            MemeDef structure = body.Structure == null ? null : MemeNamed(body.Structure, "structure");
            List<MemeDef> memes = body.Memes == null ? null : MemesNamed(body.Memes);
            List<StyleCategoryDef> styles = body.Styles == null ? null : body.Styles.Select(name => IdeoEditor.Styles().FirstOrDefault(style => string.Equals(style.defName, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) ?? Refuse<StyleCategoryDef>("Field 'styles' has an unknown or fixed-only StyleCategoryDef: " + name + ".")).ToList();
            MemeDef oldStructure = ideo.StructureMeme;
            List<MemeDef> oldNormal = ideo.memes.Where(meme => meme.category == MemeCategory.Normal).ToList();
            bool structureChanged = structure != null && structure != oldStructure;
            int memeDifference = memes == null ? 0 : memes.Except(oldNormal).Count() + oldNormal.Except(memes).Count();
            bool stylesChanged = styles != null && !ideo.thingStyleCategories.Select(style => style.category).SequenceEqual(styles);
            if ((structureChanged ? 1 : 0) + (memeDifference > 0 ? 1 : 0) + (stylesChanged ? 1 : 0) > 1 || memeDifference > 1)
            {
                throw new CommandException(400, "A reform makes one of these changes: the structure, adding or removing one meme, or the styles; the precepts and names can change as well.");
            }

            Ideo copy = IdeoGenerator.MakeIdeo(ideo.foundation.def);
            ideo.CopyTo(copy);
            // Precept ids in get_ideoligion are the ideoligion's; the copy's precepts follow them.
            Dictionary<int, int> renumbered = new Dictionary<int, int>();
            List<Precept> before = ideo.PreceptsListForReading.ToList();
            for (int i = 0; i < before.Count && i < copy.PreceptsListForReading.Count; i++)
            {
                if (before[i].Id != copy.PreceptsListForReading[i].Id)
                {
                    renumbered[before[i].Id] = copy.PreceptsListForReading[i].Id;
                }
            }
            List<object> outcomes = new List<object>();
            if (structureChanged || memeDifference > 0)
            {
                MemeDef wantedStructure = structure ?? oldStructure;
                List<MemeDef> wantedMemes = memes ?? oldNormal;
                List<string> problems = IdeoEditor.CheckMemes(copy, wantedStructure, wantedMemes, false, true);
                if (problems.Count > 0)
                {
                    throw new CommandException(409, "The meme dialog would not accept this: " + string.Join(" ", problems.ToArray()));
                }
                IdeoEditor.ApplyMemes(copy, wantedStructure, wantedMemes, true);
                outcomes.Add(Dto.Obj(Dto.Field("part", "memes"), Dto.Field("outcome", "applied")));
            }
            if (stylesChanged)
            {
                IdeoEditor.SetStyles(copy, styles);
                outcomes.Add(Dto.Obj(Dto.Field("part", "styles"), Dto.Field("outcome", "applied")));
            }
            foreach (PreceptEdit edit in edits)
            {
                outcomes.Add(ApplyEdit(copy, edit, renumbered));
            }
            foreach (KeyValuePair<string, string> symbol in new[] { Pair("name", body.Name), Pair("adjective", body.Adjective), Pair("memberName", body.MemberName) })
            {
                if (symbol.Value == null)
                {
                    continue;
                }
                string text = symbol.Value.Trim();
                if (text.Length == 0 || !IdeoEditor.ValidSymbol(text, IdeoEditor.MaxSymbolLength))
                {
                    throw new CommandException(400, "Field '" + symbol.Key + "' takes up to " + IdeoEditor.MaxSymbolLength + " letters, digits, spaces, apostrophes, and hyphens.");
                }
                if (symbol.Key == "name")
                {
                    copy.name = text;
                }
                else if (symbol.Key == "adjective")
                {
                    copy.adjective = text;
                }
                else
                {
                    copy.memberName = text;
                    copy.MakeMemeberNamePluralDirty();
                }
                outcomes.Add(Dto.Obj(Dto.Field("part", symbol.Key), Dto.Field("outcome", "applied")));
            }
            data["outcomes"] = outcomes.ToArray();
            data["precepts"] = copy.PreceptsListForReading.Select(precept => (object)Dto.Obj(Dto.Field("id", precept.Id), Dto.Field("label", IdeoEditor.Label(precept)))).ToArray();
            data["lost"] = before.Where(precept => !copy.PreceptsListForReading.Any(kept => kept.def == precept.def && IdeoEditor.Label(kept) == IdeoEditor.Label(precept))).Select(precept => (object)IdeoEditor.Label(precept)).ToArray();
            Precept[] clash = IncompatiblePair(copy);
            string blocker = clash != null
                ? "MessageIdeoIncompatiblePrecepts".Translate(clash[0].TipLabel.Named("PRECEPT1"), clash[1].TipLabel.Named("PRECEPT2")).Resolve()
                : IdeoEditor.Blocker(copy);
            if (outcomes.Any(each => ((Dictionary<string, object>)each)["outcome"] as string == "rejected"))
            {
                blocker = blocker ?? "Some changes were rejected; see outcomes.";
            }
            if (blocker != null)
            {
                data["outcome"] = "rejected";
                data["reason"] = blocker.StripTags();
                if (body.Preview != true)
                {
                    AgentLog.Refused(asked, (string)data["reason"]);
                }
                return new CommandResult(false, data);
            }
            if (body.Preview == true)
            {
                data["outcome"] = "wouldReform";
                return new CommandResult(false, data);
            }
            AgentLog.About(asked);
            List<Window> opened = FollowUps.Snapshot();
            bool applied = false;
            IdeoDevelopmentUtility.ConfirmChangesToIdeo(ideo, copy, () =>
            {
                IdeoDevelopmentUtility.ApplyChangesToIdeo(ideo, copy);
                applied = true;
            });
            FollowUps.Report(data, "reform_ideoligion", asked, FollowUps.OpenedSince(opened));
            data["outcome"] = applied ? "applied" : "waiting";
            if (applied)
            {
                AgentLog.Done("Reformed " + ideo.name);
            }
            return new CommandResult(applied, data);
        }

        private static Precept[] IncompatiblePair(Ideo ideo)
        {
            object pair = typeof(Ideo).GetMethod("FirstIncompatiblePreceptPair").Invoke(ideo, null);
            if (pair == null)
            {
                return null;
            }
            Type type = pair.GetType();
            Precept first = type.GetProperty("First") != null ? type.GetProperty("First").GetValue(pair, null) as Precept : null;
            Precept second = type.GetProperty("Second") != null ? type.GetProperty("Second").GetValue(pair, null) as Precept : null;
            return first == null || second == null ? null : new[] { first, second };
        }

        [DataContract]
        private sealed class ReformBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "structure")] public string Structure { get; set; }
            [DataMember(Name = "memes")] public string[] Memes { get; set; }
            [DataMember(Name = "styles")] public string[] Styles { get; set; }
            [DataMember(Name = "precepts")] public PreceptEdit[] Precepts { get; set; }
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "adjective")] public string Adjective { get; set; }
            [DataMember(Name = "memberName")] public string MemberName { get; set; }
            [DataMember(Name = "preview")] public bool? Preview { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
