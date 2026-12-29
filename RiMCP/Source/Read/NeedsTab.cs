using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RimWorld;
using RiMCP.Bridge;
using Verse;

namespace RiMCP.Read
{
    // What the Needs tab shows on hover: a need's tooltip (Need.GetTipString) with its thresholds
    // and category, a thought group's tooltip (NeedsCardUtility.DrawThoughtGroup), and for a
    // role's apparel thought which apparel the role wants and where it can be made.
    internal static class NeedsTab
    {
        private static readonly FieldInfo Thresholds = typeof(Need).GetField("threshPercents", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

        public static void AddNeed(Dictionary<string, object> dto, Need need)
        {
            dto["tooltip"] = Clean(need.GetTipString());
            List<float> thresholds = Thresholds == null ? null : Thresholds.GetValue(need) as List<float>;
            dto["thresholds"] = thresholds == null || thresholds.Count == 0 ? null : thresholds.Select(each => (object)(float)Math.Round(each, 3)).ToArray();
            PropertyInfo category = need.GetType().GetProperty("CurCategory", BindingFlags.Instance | BindingFlags.Public);
            object value = category == null ? null : category.GetValue(need, null);
            dto["category"] = value == null ? null : value.ToString();
            Need_Joy joy = need as Need_Joy;
            if (joy != null && joy.tolerances != null)
            {
                dto["tolerances"] = DefDatabase<JoyKindDef>.AllDefsListForReading
                    .Where(kind => joy.tolerances[kind] > 0.001f)
                    .OrderByDescending(kind => joy.tolerances[kind])
                    .Select(kind => (object)Dto.Obj(
                        Dto.Field("kind", kind.defName),
                        Dto.Field("label", kind.LabelCap.ToString()),
                        Dto.Field("tolerance", (float)Math.Round(joy.tolerances[kind], 3)),
                        Dto.Field("joyFactor", (float)Math.Round(joy.tolerances.JoyFactorFromTolerance(kind), 3)),
                        Dto.Field("bored", joy.tolerances.BoredOf(kind) ? (object)true : null))).ToArray();
            }
        }

        // The group's tooltip as the tab writes it: the leading thought's description, its
        // expiry, and the other labels when stacked thoughts differ.
        public static void AddThought(Dictionary<string, object> dto, Pawn pawn, List<Thought> stack)
        {
            Thought leading = PawnNeedsUIUtility.GetLeadingThoughtInGroup(stack);
            if (leading == null)
            {
                return;
            }
            dto["description"] = Clean(leading.Description);
            List<Thought_Memory> memories = stack.OfType<Thought_Memory>().Where(each => !each.permanent && each.DurationTicks > 0).ToList();
            if (stack.Count > 1 && memories.Count == stack.Count)
            {
                dto["startsExpiringInTicks"] = Math.Max(0, memories.Min(each => each.DurationTicks - each.age));
            }
            List<string> labels = stack.Select(each => each.LabelCap.ToString().StripTags()).Distinct().ToList();
            if (labels.Count > 1)
            {
                dto["stacked"] = labels.ToArray();
            }
            if (leading.def.defName == "IdeoRoleApparelRequirementNotMet" && pawn.Ideo != null)
            {
                Precept_Role role = pawn.Ideo.GetRole(pawn);
                dto["roleApparel"] = role == null ? null : RoleApparel(role, pawn);
            }
        }

        // A role's apparel requirements (Precept_Role.ApparelRequirements): for a pawn, whether each
        // is met and the pieces it lacks; each piece with the recipes and benches that make it.
        public static object[] RoleApparel(Precept_Role role, Pawn pawn)
        {
            List<PreceptApparelRequirement> requirements = role.ApparelRequirements;
            if (requirements == null || requirements.Count == 0)
            {
                return null;
            }
            Gender gender = pawn == null ? Gender.None : pawn.gender;
            return requirements.Where(each => each.requirement != null).Select(each =>
            {
                ApparelRequirement requirement = each.requirement;
                List<ThingDef> pieces = requirement.AllRequiredApparel(gender).Distinct().ToList();
                bool? met = pawn == null || pawn.apparel == null ? (bool?)null : requirement.IsMet(pawn);
                return (object)Dto.Obj(
                    Dto.Field("label", Clean(requirement.ToString())),
                    Dto.Field("active", pawn == null ? null : (object)requirement.IsActive(pawn)),
                    Dto.Field("met", met),
                    Dto.Field("apparel", pieces.Select(piece => (object)Dto.Obj(
                        Dto.Field("defName", piece.defName),
                        Dto.Field("label", piece.LabelCap.ToString()),
                        Dto.Field("worn", pawn == null || pawn.apparel == null ? null : (object)pawn.apparel.WornApparel.Any(worn => worn.def == piece)),
                        Dto.Field("madeBy", DefReadService.MadeBy(piece, 3)))).ToArray()));
            }).ToArray();
        }

        private static string Clean(string text)
        {
            return string.IsNullOrWhiteSpace(text) ? null : text.StripTags().Trim();
        }
    }
}
