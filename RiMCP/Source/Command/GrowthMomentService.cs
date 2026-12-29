using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // A child's growth moment (Biotech), as its letter's window does: pick passions up to the
    // number allowed and a trait from those offered, then the letter goes.
    internal static class GrowthMomentService
    {
        private static readonly MethodInfo SetChoices = typeof(ChoiceLetter_GrowthMoment).GetMethod("TrySetChoices", BindingFlags.Instance | BindingFlags.NonPublic);

        public static object Describe(ChoiceLetter_GrowthMoment letter)
        {
            Ready(letter);
            Pawn pawn = letter.pawn;
            return Dto.Obj(
                Dto.Field("pawn", pawn == null ? null : SummaryDto.Pawn(pawn)),
                Dto.Field("passionsToChoose", letter.passionChoices.NullOrEmpty() ? 0 : Math.Min(letter.passionGainsCount, letter.passionChoices.Count)),
                Dto.Field("passions", (letter.passionChoices ?? new List<SkillDef>()).Select(skill => (object)Dto.Obj(
                    Dto.Field("skill", skill.defName),
                    Dto.Field("label", skill.LabelCap.ToString()),
                    Dto.Field("current", pawn == null || pawn.skills == null ? null : pawn.skills.GetSkill(skill).passion.ToString()))).ToArray()),
                Dto.Field("traits", (letter.traitChoices ?? new List<Trait>()).Select((trait, index) => (object)Dto.Obj(
                    Dto.Field("id", (index + 1).ToString()),
                    Dto.Field("label", trait == null || trait.def == null ? "No new trait" : trait.LabelCap),
                    Dto.Field("description", trait == null || trait.def == null || pawn == null ? null : trait.TipString(pawn).StripTags()))).ToArray()));
        }

        private static void Ready(ChoiceLetter_GrowthMoment letter)
        {
            if (letter.passionChoices == null && letter.traitChoices == null && SetChoices != null)
            {
                SetChoices.Invoke(letter, null);
            }
        }

        public static BridgeResponse Choose(BridgeRequest request, RouteMatch route)
        {
            GrowthBody body = CommandUtil.ReadBody<GrowthBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (Current.Game == null)
            {
                throw new CommandException(409, "No game is loaded.");
            }
            int letterId;
            if (!int.TryParse(route["letterId"], out letterId))
            {
                throw new CommandException(400, "letterId must be a number from get_events.");
            }
            RequestKey key = RequestKey.For("choose_growth_moment", requestId, null, letterId, body.Passions == null ? null : string.Join(",", body.Passions), body.Trait);
            return CommandReceipts.Once(CommandUtil.ContextFor(null), key, () =>
            {
                ChoiceLetter_GrowthMoment letter = Find.LetterStack.LettersListForReading.OfType<ChoiceLetter_GrowthMoment>().FirstOrDefault(each => each.ID == letterId);
                if (letter == null)
                {
                    throw new CommandException(404, "No growth moment letter " + letterId + " is waiting; get_events lists letters.");
                }
                Ready(letter);
                string asked = "Choose " + (letter.pawn == null ? "a child" : letter.pawn.LabelShortCap) + "'s growth moment";
                AgentLog.About(asked, letter.pawn);
                AgentLog.Decision();
                List<SkillDef> passions = Passions(letter, body.Passions);
                Trait trait = TraitChoice(letter, body.Trait);
                letter.MakeChoices(passions, trait);
                Find.LetterStack.RemoveLetter(letter);
                string chosen = string.Join(", ", passions.Select(skill => skill.label).ToArray()) + (trait == null || trait.def == null ? "" : "; " + trait.Label);
                AgentLog.Done(asked + ": " + chosen, letter.pawn);
                return new CommandResult(true, Dto.Obj(
                    Dto.Field("pawn", letter.pawn == null ? null : SummaryDto.Pawn(letter.pawn)),
                    Dto.Field("passions", passions.Select(skill => (object)skill.defName).ToArray()),
                    Dto.Field("trait", trait == null || trait.def == null ? null : trait.Label),
                    Dto.Field("outcome", "applied")));
            });
        }

        // As the window: up to the number of passions it allows, from those offered, and a trait
        // whenever traits are offered.
        internal static List<SkillDef> Passions(ChoiceLetter_GrowthMoment letter, string[] names)
        {
            List<SkillDef> offered = letter.passionChoices ?? new List<SkillDef>();
            int allowed = offered.Count == 0 ? 0 : Math.Min(letter.passionGainsCount, offered.Count);
            List<SkillDef> chosen = new List<SkillDef>();
            foreach (string name in names ?? new string[0])
            {
                SkillDef skill = offered.FirstOrDefault(each => string.Equals(each.defName, (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                if (skill == null)
                {
                    throw new CommandException(400, "'" + name + "' is not a passion this growth moment offers: " + string.Join(", ", offered.Select(each => each.defName).ToArray()) + ".");
                }
                if (chosen.Contains(skill))
                {
                    throw new CommandException(400, skill.defName + " is listed twice.");
                }
                chosen.Add(skill);
            }
            if (allowed > 0 && chosen.Count == 0)
            {
                throw new CommandException(400, "Choose " + allowed + " passion" + (allowed == 1 ? "" : "s") + " (passions).");
            }
            if (chosen.Count > allowed)
            {
                throw new CommandException(400, "This growth moment allows " + allowed + " passion" + (allowed == 1 ? "" : "s") + ".");
            }
            return chosen;
        }

        private static Trait TraitChoice(ChoiceLetter_GrowthMoment letter, string id)
        {
            List<Trait> offered = letter.traitChoices ?? new List<Trait>();
            if (offered.Count == 0)
            {
                if (!string.IsNullOrWhiteSpace(id))
                {
                    throw new CommandException(400, "This growth moment offers no trait.");
                }
                return null;
            }
            int index;
            if (string.IsNullOrWhiteSpace(id) || !int.TryParse(id.Trim(), out index) || index < 1 || index > offered.Count)
            {
                throw new CommandException(400, "Choose trait: an id from 1 to " + offered.Count + " from get_events.");
            }
            return offered[index - 1];
        }

        [DataContract]
        internal sealed class GrowthBody
        {
            [DataMember(Name = "passions")] public string[] Passions { get; set; }
            [DataMember(Name = "trait")] public string Trait { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
