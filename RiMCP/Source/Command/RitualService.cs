using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;
using Verse.AI.Group;

namespace RiMCP.Command
{
    // Ideoligion rituals and roles (Ideology). A ritual starts from its gizmo on a target (a ritual
    // spot, altar, or other building), which opens Dialog_BeginRitual; here that window is made by
    // Precept_Ritual.GetRitualBeginWindow and never opened, its roles assigned through its
    // RitualRoleAssignments as its role rows do, its blocking issues read, and its Start run.
    // Ideoligion roles are given and taken by the role change ritual, the only way the game offers.
    internal static class RitualService
    {
        private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        private static readonly FieldInfo Assignments = typeof(Dialog_BeginRitual).GetField("assignments", Instance);
        private static readonly FieldInfo DialogFilter = typeof(Dialog_BeginRitual).GetField("filter", Instance);
        private static readonly FieldInfo DialogTarget = typeof(Dialog_BeginRitual).GetField("target", Instance);
        private static readonly FieldInfo DialogOutcome = typeof(Dialog_BeginRitual).GetField("outcome", Instance);
        private static readonly MethodInfo Blocking = typeof(Dialog_BeginRitual).GetMethod("BlockingIssues", Instance, null, Type.EmptyTypes, null);
        // What the ritual window's right column shows: the expected quality and its factors
        // (PopulateQualityFactors) and the outcome chances (PopulateOutcomePossibilities, each
        // weighted by ILordJobOutcomePossibility.Weight over the quality range, as DrawOutcomeChances does).
        internal static readonly MethodInfo QualityFactors = typeof(Dialog_BeginLordJob).GetMethod("PopulateQualityFactors", Instance);
        internal static readonly MethodInfo OutcomePossibilities = typeof(Dialog_BeginLordJob).GetMethod("PopulateOutcomePossibilities", Instance);
        private static readonly MethodInfo Start = typeof(Dialog_BeginRitual).GetMethod("Start", Instance, null, Type.EmptyTypes, null);

        // A role, for get_ideoligion: who holds it, whether it is active, and which colonists of the
        // ideoligion meet its requirements (or the first they miss).
        internal static object DescribeRole(Precept_Role role)
        {
            List<Pawn> members = PawnsFinder.AllMaps_FreeColonistsSpawned.Where(pawn => pawn.Ideo == role.ideo).ToList();
            return Dto.Obj(
                Dto.Field("active", role.Active),
                Dto.Field("holders", role.ChosenPawns().Select(pawn => (object)SummaryDto.Pawn(pawn)).ToArray()),
                Dto.Field("apparel", RiMCP.Read.NeedsTab.RoleApparel(role, role.ChosenPawns().FirstOrDefault())),
                Dto.Field("requirements", role.def.roleRequirements == null ? null : role.def.roleRequirements.Select(requirement => (object)requirement.GetLabelCap(role).ToString()).ToArray()),
                Dto.Field("candidates", members.Where(pawn => !role.IsAssigned(pawn)).Select(pawn =>
                {
                    RoleRequirement unmet = role.GetFirstUnmetRequirement(pawn);
                    return (object)Dto.Obj(
                        Dto.Field("pawn", SummaryDto.Pawn(pawn)),
                        Dto.Field("eligible", unmet == null),
                        Dto.Field("reason", unmet == null ? null : unmet.GetLabelCap(role).ToString()));
                }).ToArray()),
                Dto.Field("howToAssign", "Start this ideoligion's role change ritual with start_ritual: role_changer the pawn, roleToChangeTo this precept's id."));
        }

        // A ritual, for get_ideoligion: when it can be held, and where on the map shown its gizmo is.
        internal static object DescribeRitual(Precept_Ritual ritual)
        {
            Map map = Find.CurrentMap;
            List<object> targets = new List<object>();
            if (map != null)
            {
                foreach (Building building in map.listerBuildings.allBuildingsColonist)
                {
                    TargetInfo target = building;
                    if (!ritual.ShouldShowGizmo(target))
                    {
                        continue;
                    }
                    RitualObligation obligation = FirstObligation(ritual, target);
                    RitualTargetUseReport report = ritual.CanUseTarget(target, obligation);
                    targets.Add(Dto.Obj(
                        Dto.Field("id", ReadUtil.ThingId(building)),
                        Dto.Field("label", building.LabelShortCap),
                        Dto.Field("usable", report.canUse),
                        Dto.Field("reason", report.canUse || string.IsNullOrWhiteSpace(report.failReason) ? null : report.failReason.StripTags())));
                    if (targets.Count >= 10)
                    {
                        break;
                    }
                }
            }
            return Dto.Obj(
                Dto.Field("anytime", ritual.isAnytime),
                Dto.Field("obligations", ritual.activeObligations == null ? 0 : ritual.activeObligations.Count),
                Dto.Field("repeatPenalty", ritual.RepeatPenaltyActive ? (object)Math.Round(ritual.RepeatQualityPenalty, 2) : null),
                Dto.Field("roles", ritual.behavior == null || ritual.behavior.def.roles == null ? null : ritual.behavior.def.roles.Select(role => (object)Dto.Obj(
                    Dto.Field("id", role.id),
                    Dto.Field("label", role.Label.ToString()),
                    Dto.Field("required", role.required),
                    Dto.Field("maxCount", role.maxCount))).ToArray()),
                Dto.Field("reward", Reward(ritual)),
                Dto.Field("hostedBy", HostedBy(ritual)),
                Dto.Field("buildingDefs", HostDefs(ritual)),
                Dto.Field("requirements", ritual.obligationTargetFilter == null ? null : TargetRequirements(ritual.obligationTargetFilter.def)),
                Dto.Field("targets", targets.ToArray()),
                Dto.Field("targetsNote", targets.Count == 0 && map != null ? "Nothing on this map can host it: build one of buildingDefs (hostedBy says what), meeting requirements." : null));
        }

        // The attached reward, as the ritual's tooltip states it
        // (RitualAttachableOutcomeEffectDef.DescriptionForRitualValidated): what it gives and on
        // which outcomes.
        private static string Reward(Precept_Ritual ritual)
        {
            try
            {
                return ritual.attachableOutcomeEffect == null ? null : ritual.attachableOutcomeEffect.DescriptionForRitualValidated(ritual).StripTags();
            }
            catch (Exception)
            {
                return null;
            }
        }

        // Where the ritual can be held, in the game's own words: the target filter's
        // GetTargetInfos, as the ritual's tooltip lists them ("a lit campfire", "ritual spot").
        internal static string[] HostedBy(Precept_Ritual ritual)
        {
            if (ritual.obligationTargetFilter == null)
            {
                return null;
            }
            try
            {
                string[] infos = ritual.obligationTargetFilter.GetTargetInfos(null).Where(info => !string.IsNullOrWhiteSpace(info)).Select(info => info.StripTags()).Distinct().ToArray();
                return infos.Length == 0 ? null : infos;
            }
            catch (Exception)
            {
                return null;
            }
        }

        // The buildings that can host it: the filter def's thingDefs, and the buildable defs the
        // game's target text names (workers such as the sky lantern one name theirs in code).
        internal static string[] HostDefs(Precept_Ritual ritual)
        {
            if (ritual.obligationTargetFilter == null)
            {
                return null;
            }
            List<string> defs = ritual.obligationTargetFilter.def == null || ritual.obligationTargetFilter.def.thingDefs == null ? new List<string>()
                : ritual.obligationTargetFilter.def.thingDefs.Select(def => def.defName).ToList();
            defs.AddRange(NamedBuildings(HostedBy(ritual) ?? new string[0], DefDatabase<ThingDef>.AllDefsListForReading.Where(def => def.category == ThingCategory.Building && def.BuildableByPlayer)));
            return defs.Count == 0 ? null : defs.Distinct().ToArray();
        }

        // The defs whose label the text names as whole words.
        internal static IEnumerable<string> NamedBuildings(IEnumerable<string> texts, IEnumerable<ThingDef> candidates)
        {
            List<string> lowered = texts.Select(text => " " + System.Text.RegularExpressions.Regex.Replace(text.ToLowerInvariant(), "[^\\p{L}\\p{N}]+", " ") + " ").ToList();
            return candidates.Where(def => !string.IsNullOrWhiteSpace(def.label))
                .Where(def => lowered.Any(text => text.Contains(" " + System.Text.RegularExpressions.Regex.Replace(def.label.ToLowerInvariant(), "[^\\p{L}\\p{N}]+", " ").Trim() + " ")))
                .Select(def => def.defName);
        }

        // Placement rules the target filter's def sets, as RitualObligationTargetWorker_SkyLanterns
        // checks them: unroofed cells around the target in its own room, and wood per participant.
        internal static string[] TargetRequirements(RitualObligationTargetFilterDef def)
        {
            if (def == null)
            {
                return null;
            }
            List<string> rules = new List<string>();
            if (def.minUnroofedCells > 0)
            {
                rules.Add("at least " + def.minUnroofedCells + " unroofed cells within " + def.unroofedCellSearchRadius + " cells of it, in its own room: place it outdoors, not in a roofed room");
            }
            if (def.woodPerParticipant > 0)
            {
                rules.Add("each participant takes " + def.woodPerParticipant + " wood, carried or from a reachable unforbidden stack");
            }
            return rules.Count == 0 ? null : rules.ToArray();
        }

        private static RitualObligation FirstObligation(Precept_Ritual ritual, TargetInfo target)
        {
            if (ritual.isAnytime || ritual.activeObligations == null)
            {
                return null;
            }
            return ritual.activeObligations.FirstOrDefault(obligation => ritual.CanUseTarget(target, obligation).canUse) ?? ritual.activeObligations.FirstOrDefault();
        }

        public static BridgeResponse StartRitual(BridgeRequest request, RouteMatch route)
        {
            RitualBody body = CommandUtil.ReadBody<RitualBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (!ModsConfig.IdeologyActive && !new[] { "bestowing", "animaLinking" }.Any(name => string.Equals((body.Ritual ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase)))
            {
                throw new CommandException(409, "Rituals need the Ideology DLC.");
            }
            if (Assignments == null || Blocking == null || Start == null)
            {
                throw new CommandException(500, "This RimWorld version's ritual window is not the one RimMCP knows; start rituals in game.");
            }
            Validate(body);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            string roles = body.Roles == null ? null : string.Join(";", body.Roles.Select(role => role == null ? "" : role.Role + "=" + string.Join(",", role.Pawns ?? new string[0])).ToArray());
            RequestKey key = RequestKey.For("start_ritual", requestId, context.Map, body.Ritual, body.Ability, body.OrganizerId, body.TargetId, roles, body.RoleToChangeTo, body.Preview == true, body.Confirm == true);
            return CommandReceipts.Once(context, key, () => Run(context, body));
        }

        internal static void Validate(RitualBody body)
        {
            bool ability = !string.IsNullOrWhiteSpace(body.Ability);
            if (ability == !string.IsNullOrWhiteSpace(body.Ritual))
            {
                throw new CommandException(400, "Give ritual (a ritual precept's id from get_ideoligion, bestowing, or animaLinking) or ability (a ritual ability's defName), not both.");
            }
            if ((ability || string.Equals((body.Ritual ?? "").Trim(), "animaLinking", StringComparison.OrdinalIgnoreCase)) && string.IsNullOrWhiteSpace(body.OrganizerId))
            {
                throw new CommandException(400, "Give organizerId: the pawn who uses the ability or links with the anima tree.");
            }
            if (string.IsNullOrWhiteSpace(body.TargetId) && !ability)
            {
                throw new CommandException(400, "Give targetId: where to hold it, from the ritual's targets in get_ideoligion.");
            }
            foreach (RitualRoleBody role in body.Roles ?? new RitualRoleBody[0])
            {
                if (role == null || string.IsNullOrWhiteSpace(role.Role) || role.Pawns == null)
                {
                    throw new CommandException(400, "Each roles entry needs role (an id from the ritual's roles, or spectate) and pawns.");
                }
            }
        }

        private static CommandResult Run(CommandContext context, RitualBody body)
        {
            if (!string.IsNullOrWhiteSpace(body.Ability))
            {
                return FromAbility(context, body);
            }
            if (string.Equals(body.Ritual.Trim(), "bestowing", StringComparison.OrdinalIgnoreCase))
            {
                return Bestowing(context, body);
            }
            if (string.Equals(body.Ritual.Trim(), "animaLinking", StringComparison.OrdinalIgnoreCase))
            {
                return AnimaLinking(context, body);
            }
            Pawn organizer = string.IsNullOrWhiteSpace(body.OrganizerId) ? null : CommandUtil.ResolvePlayerControlledPawn(context, body.OrganizerId);
            Precept_Ritual ritual = FindPrecept<Precept_Ritual>(body.Ritual);
            if (ritual == null)
            {
                throw new CommandException(404, "No ritual '" + body.Ritual + "' in the colony's ideoligions; get_ideoligion lists their precepts.");
            }
            Thing thing = BuildingReadService.FindBuilding(context.Map, body.TargetId) ?? (Thing)PawnReadService.FindPawn(context.Map, body.TargetId);
            if (thing == null)
            {
                throw new CommandException(404, "No target '" + body.TargetId + "' on this map.");
            }
            TargetInfo target = thing;
            string asked = "Start " + ritual.LabelCap + " at " + thing.LabelShortCap;
            if (body.Preview != true)
            {
                AgentLog.About(asked, thing);
            }
            if (!ritual.ShouldShowGizmo(target))
            {
                return Rejected(asked, thing, body, ritual.LabelCap + " is not offered at " + thing.LabelShortCap + ".");
            }
            RitualObligation obligation = FirstObligation(ritual, target);
            RitualTargetUseReport report = ritual.CanUseTarget(target, obligation);
            if (!report.canUse)
            {
                return Rejected(asked, thing, body, string.IsNullOrWhiteSpace(report.failReason) ? "This target cannot be used now." : report.failReason.StripTags());
            }
            Dialog_BeginRitual dialog = ritual.GetRitualBeginWindow(target, obligation, null, null, null, organizer) as Dialog_BeginRitual;
            if (dialog == null)
            {
                throw new CommandException(409, ritual.LabelCap + " does not use the ritual window; start it in game.");
            }
            FillDefaults(dialog);
            return Proceed(context, body, dialog, ritual.GetUniqueLoadID(), ritual.LabelCap, thing, asked, () =>
                thing.MapHeld != null && thing.MapHeld.lordManager.lords.Any(lord => lord.LordJob is LordJob_Ritual && ((LordJob_Ritual)lord.LordJob).Ritual == ritual));
        }

        // A bestowing ceremony (Royalty): the bestower's button (Command_BestowerCeremony, given while
        // LordToil_BestowingCeremony_Wait) opens the ritual window, which is taken off the screen here
        // and filled in like any other.
        private static CommandResult Bestowing(CommandContext context, RitualBody body)
        {
            if (!ModsConfig.RoyaltyActive)
            {
                throw new CommandException(409, "Bestowing ceremonies need the Royalty DLC.");
            }
            Pawn bestower = PawnReadService.FindPawn(context.Map, body.TargetId);
            if (bestower == null)
            {
                throw new CommandException(404, "No pawn '" + body.TargetId + "' on this map; targetId is the bestower.");
            }
            string asked = "Start the bestowing ceremony with " + bestower.LabelShortCap;
            if (body.Preview != true)
            {
                AgentLog.About(asked, bestower);
            }
            Lord lord = bestower.GetLord();
            LordJob_BestowingCeremony job = lord == null ? null : lord.LordJob as LordJob_BestowingCeremony;
            Command_BestowerCeremony command = job == null || lord.CurLordToil == null ? null : lord.CurLordToil.GetPawnGizmos(bestower).OfType<Command_BestowerCeremony>().FirstOrDefault();
            if (command == null)
            {
                return Rejected(asked, bestower, body, bestower.LabelShortCap + " is not waiting to bestow a title.");
            }
            if (command.Disabled)
            {
                return Rejected(asked, bestower, body, string.IsNullOrWhiteSpace(command.disabledReason) ? "The ceremony cannot start now." : command.disabledReason.StripTags());
            }
            List<Window> before = FollowUps.Snapshot();
            Selection.With(bestower, () => command.ProcessInput(new UnityEngine.Event()));
            List<Window> opened = FollowUps.OpenedSince(before);
            Dialog_BeginRitual dialog = opened.OfType<Dialog_BeginRitual>().FirstOrDefault();
            foreach (Window window in opened)
            {
                Find.WindowStack.TryRemove(window, false);
            }
            if (dialog == null)
            {
                throw new CommandException(409, "The bestowing ceremony did not open its window; start it in game.");
            }
            return Proceed(context, body, dialog, "bestowing", "RitualBestowingCeremony".Translate().ToString(), bestower, asked, () => CeremonyStarted != null && (bool)CeremonyStarted.GetValue(job));
        }

        // A ritual ability (a speech, or another CompAbilityEffect_StartRitual): cast as its button
        // does, which opens the ritual window before the cast (Ability.QueueCastingJob); the window
        // is taken off the screen and filled in, and on Begin the caster goes to cast it.
        private static CommandResult FromAbility(CommandContext context, RitualBody body)
        {
            Pawn caster = CommandUtil.ResolvePlayerControlledPawn(context, body.OrganizerId);
            AbilityDef def = DefDatabase<AbilityDef>.GetNamedSilentFail(body.Ability.Trim());
            Ability ability = def == null || caster.abilities == null ? null : caster.abilities.GetAbility(def, true);
            if (ability == null)
            {
                throw new CommandException(404, AgentLog.Name(caster) + " has no ability '" + body.Ability + "'; list_gizmos lists the pawn's abilities.");
            }
            if (ability.CompOfType<CompAbilityEffect_StartRitual>() == null)
            {
                throw new CommandException(409, ability.def.LabelCap + " does not start a ritual; use it with use_gizmo.");
            }
            string asked = "Start " + ability.def.LabelCap + " by " + AgentLog.Name(caster);
            if (body.Preview != true)
            {
                AgentLog.About(asked, caster);
            }
            string disabled;
            if (ability.GizmoDisabled(out disabled))
            {
                return Rejected(asked, caster, body, string.IsNullOrWhiteSpace(disabled) ? ability.def.LabelCap + " cannot be used now." : disabled.StripTags());
            }
            LocalTargetInfo target = string.IsNullOrWhiteSpace(body.TargetId) ? (LocalTargetInfo)caster : Targets.Parse(context.Map, body.TargetId, null, null, "target");
            if (ability.def.targetRequired)
            {
                string refusal = string.IsNullOrWhiteSpace(body.TargetId) ? "It asks for a target; give targetId." : Targets.Check(ability.verb, target, context.Map);
                if (refusal != null)
                {
                    return Rejected(asked, caster, body, refusal);
                }
            }
            Dialog_BeginRitual dialog = Captured(caster, () => ability.QueueCastingJob(target, LocalTargetInfo.Invalid));
            if (dialog == null)
            {
                throw new CommandException(409, ability.def.LabelCap + " did not open the ritual window; use it in game.");
            }
            Precept_Ritual ritual = RitualOf(dialog);
            return Proceed(context, body, dialog, ritual == null ? ability.def.defName : ritual.GetUniqueLoadID(), ability.def.LabelCap, caster, asked, () =>
                Lorded(caster.MapHeld, ritual) || caster.CurJob != null && caster.CurJob.ability == ability || caster.jobs.jobQueue.Any(queued => queued.job.ability == ability));
        }

        // Linking with an anima tree (Royalty with Ideology): the tree's menu option for the pawn
        // (CompPsylinkable) opens the linking ritual's window.
        private static CommandResult AnimaLinking(CommandContext context, RitualBody body)
        {
            Pawn pawn = CommandUtil.ResolvePlayerControlledPawn(context, body.OrganizerId);
            Thing tree = Lookup.Thing(context.Map, body.TargetId);
            tree = tree != null && tree.TryGetComp<CompPsylinkable>() != null ? tree : null;
            if (tree == null)
            {
                throw new CommandException(404, "No anima tree '" + body.TargetId + "' on this map.");
            }
            string asked = "Link " + AgentLog.Name(pawn) + " with " + tree.LabelShortCap;
            if (body.Preview != true)
            {
                AgentLog.About(asked, pawn, tree);
            }
            List<FloatMenuOption> options = tree.TryGetComp<CompPsylinkable>().CompFloatMenuOptions(pawn).ToList();
            FloatMenuOption option = options.FirstOrDefault(each => !each.Disabled && each.action != null);
            if (option == null)
            {
                return Rejected(asked, tree, body, options.Count == 0 ? AgentLog.Name(pawn) + " cannot link with it." : options[0].Label.StripTags());
            }
            Dialog_BeginRitual dialog = Captured(pawn, option.action);
            if (dialog == null)
            {
                throw new CommandException(409, "Linking did not open the ritual window; link in game.");
            }
            Precept_Ritual ritual = RitualOf(dialog);
            return Proceed(context, body, dialog, ritual == null ? "animaLinking" : ritual.GetUniqueLoadID(), ritual == null ? "anima linking" : ritual.LabelCap.ToString(), tree, asked, () => Lorded(tree.MapHeld, ritual));
        }

        private static readonly FieldInfo DialogRitual = typeof(Dialog_BeginRitual).GetField("ritual", Instance | BindingFlags.Public);

        private static Precept_Ritual RitualOf(Dialog_BeginRitual dialog)
        {
            return DialogRitual == null ? null : DialogRitual.GetValue(dialog) as Precept_Ritual;
        }

        private static bool Lorded(Map map, Precept_Ritual ritual)
        {
            return map != null && ritual != null && map.lordManager.lords.Any(lord => lord.LordJob is LordJob_Ritual && ((LordJob_Ritual)lord.LordJob).Ritual == ritual);
        }

        internal static object Expected(Dialog_BeginLordJob dialog)
        {
            if (QualityFactors == null || OutcomePossibilities == null)
            {
                return Dto.Obj(Dto.Field("unavailable", "This game version's ritual window has no PopulateQualityFactors or PopulateOutcomePossibilities."));
            }
            object[] args = { null };
            IEnumerable<QualityFactor> factors = ((IEnumerable<QualityFactor>)QualityFactors.Invoke(dialog, args) ?? Enumerable.Empty<QualityFactor>()).ToList();
            FloatRange range = args[0] is FloatRange ? (FloatRange)args[0] : default(FloatRange);
            List<ILordJobOutcomePossibility> outcomes = ((IEnumerable<ILordJobOutcomePossibility>)OutcomePossibilities.Invoke(dialog, null) ?? Enumerable.Empty<ILordJobOutcomePossibility>()).ToList();
            float total = outcomes.Sum(outcome => outcome.Weight(range));
            return Dto.Obj(
                Dto.Field("quality", Dto.Obj(Dto.Field("min", (float)Math.Round(range.min, 3)), Dto.Field("max", (float)Math.Round(range.max, 3)))),
                Dto.Field("factors", factors.Select(factor => (object)Dto.Obj(
                    Dto.Field("label", factor.label.StripTags()),
                    Dto.Field("count", string.IsNullOrEmpty(factor.count) ? null : factor.count.StripTags()),
                    Dto.Field("change", string.IsNullOrEmpty(factor.qualityChange) ? null : factor.qualityChange.StripTags()),
                    Dto.Field("quality", (float)Math.Round(factor.quality, 3)),
                    Dto.Field("positive", factor.positive),
                    Dto.Field("present", factor.present),
                    Dto.Field("uncertain", factor.uncertainOutcome ? (object)true : null),
                    Dto.Field("tip", string.IsNullOrEmpty(factor.toolTip) ? null : factor.toolTip.StripTags()))).ToArray()),
                Dto.Field("outcomes", total <= 0f ? null : outcomes.Select(outcome => (object)Dto.Obj(
                    Dto.Field("label", outcome.Label.ToString().StripTags()),
                    Dto.Field("chance", (float)Math.Round(outcome.Weight(range) / total, 3)))).ToArray()));
        }

        // Runs what opens a ritual window, and takes the windows it opened off the screen.
        private static Dialog_BeginRitual Captured(Pawn pawn, Action open)
        {
            List<Window> before = FollowUps.Snapshot();
            Selection.With(pawn, open);
            List<Window> opened = FollowUps.OpenedSince(before);
            foreach (Window window in opened)
            {
                Find.WindowStack.TryRemove(window, false);
            }
            return opened.OfType<Dialog_BeginRitual>().FirstOrDefault();
        }

        private static readonly FieldInfo CeremonyStarted = typeof(LordJob_BestowingCeremony).GetField("ceremonyStarted", Instance | BindingFlags.Public);

        private static CommandResult Proceed(CommandContext context, RitualBody body, Dialog_BeginRitual dialog, string id, string label, Thing thing, string asked, Func<bool> hasStarted)
        {
            RitualRoleAssignments assignments = (RitualRoleAssignments)Assignments.GetValue(dialog);
            List<string> refusals = Assign(context.Map, assignments, body.Roles);
            // The window picks the changer's next role when one is assigned (UpdateRoleChangeTargetRole).
            Pawn roleChanger = assignments.AllRolesForReading.OfType<RitualRoleIdeoRoleChanger>().Select(each => assignments.FirstAssignedPawn(each)).FirstOrDefault(each => each != null);
            if (roleChanger != null && body.RoleToChangeTo == null)
            {
                assignments.UpdateRoleChangeTargetRole(roleChanger);
            }
            if (body.RoleToChangeTo != null)
            {
                refusals.AddRange(SetRoleChange(assignments, body.RoleToChangeTo));
            }
            List<string> issues = ((IEnumerable<string>)Blocking.Invoke(dialog, null) ?? Enumerable.Empty<string>()).Where(issue => !string.IsNullOrWhiteSpace(issue)).Select(issue => issue.StripTags()).ToList();
            Dictionary<string, object> data = Describe(id, label, thing, assignments);
            data["blockingIssues"] = issues.Count == 0 ? null : issues.ToArray();
            data["expected"] = Expected(dialog);
            data["refused"] = refusals.Count == 0 ? null : refusals.ToArray();
            if (body.Preview == true)
            {
                data["outcome"] = issues.Count == 0 && refusals.Count == 0 ? "wouldStart" : "preview";
                return new CommandResult(false, data);
            }
            if (refusals.Count > 0 || issues.Count > 0)
            {
                string reason = string.Join(" ", refusals.Concat(issues).ToArray());
                AgentLog.Refused(asked, reason, thing);
                data["outcome"] = "rejected";
                data["reason"] = reason;
                return new CommandResult(false, data);
            }
            List<Window> before = FollowUps.Snapshot();
            Start.Invoke(dialog, null);
            List<Window> opened = FollowUps.OpenedSince(before);
            Dialog_MessageBox box = opened.OfType<Dialog_MessageBox>().FirstOrDefault();
            if (box != null)
            {
                if (body.Confirm != true)
                {
                    data["outcome"] = "awaitingInput";
                    data["reason"] = box.text.ToString().StripTags() + " Answer with answer_dialog, or give confirm=true.";
                    FollowUps.Report(data, "start_ritual", asked, opened, selected: thing);
                    AgentLog.WhenDone("Started " + label);
                    return new CommandResult(false, data);
                }
                Action accept = box.buttonAAction;
                box.Close(true);
                if (accept != null)
                {
                    accept();
                }
            }
            bool started = hasStarted();
            if (started)
            {
                AgentLog.Done("Started " + label + " at " + thing.LabelShortCap, thing);
            }
            else
            {
                AgentLog.Refused(asked, "The ritual did not start.", thing);
            }
            data["outcome"] = started ? "applied" : "rejected";
            data["reason"] = started ? null : "The ritual did not start.";
            return new CommandResult(started, data);
        }

        // For another tool that fills in a ritual window, such as launch_gravship: the roles assigned as
        // the window's rows do, then the window's own blocking issues; Begin presses its start button.
        internal static List<string> Fill(Map map, Dialog_BeginRitual dialog, RitualRoleBody[] roles)
        {
            RitualRoleAssignments assignments = (RitualRoleAssignments)Assignments.GetValue(dialog);
            List<string> problems = Assign(map, assignments, roles);
            problems.AddRange(((IEnumerable<string>)Blocking.Invoke(dialog, null) ?? Enumerable.Empty<string>()).Where(issue => !string.IsNullOrWhiteSpace(issue)).Select(issue => issue.StripTags()));
            return problems;
        }

        // What the window does when it opens (Dialog_BeginRitual.PostOpen) without its sounds: the
        // default roles and spectators (RitualRoleAssignments.FillPawns), then the outcome comps told
        // of them. A window made by GetRitualBeginWindow and never opened has no one assigned, so
        // roles in the request change these defaults as the player's clicks would.
        internal static void FillDefaults(Dialog_BeginRitual dialog)
        {
            RitualRoleAssignments assignments = AssignmentsOf(dialog);
            assignments.FillPawns(DialogFilter.GetValue(dialog) as Dialog_BeginRitual.PawnFilter, (TargetInfo)DialogTarget.GetValue(dialog));
            RitualOutcomeEffectDef outcome = DialogOutcome.GetValue(dialog) as RitualOutcomeEffectDef;
            Precept_Ritual ritual = RitualOf(dialog);
            if (outcome == null || ritual == null || ritual.outcomeEffect == null)
            {
                return;
            }
            foreach (RitualOutcomeComp comp in outcome.comps)
            {
                comp.Notify_AssignmentsChanged(assignments, ritual.outcomeEffect.DataForComp(comp));
            }
        }

        internal static RitualRoleAssignments AssignmentsOf(Dialog_BeginRitual dialog)
        {
            return (RitualRoleAssignments)Assignments.GetValue(dialog);
        }

        internal static void Begin(Dialog_BeginRitual dialog)
        {
            Start.Invoke(dialog, null);
        }

        private static CommandResult Rejected(string asked, Thing thing, RitualBody body, string reason)
        {
            if (body.Preview != true)
            {
                AgentLog.Refused(asked, reason, thing);
            }
            return new CommandResult(false, Dto.Obj(Dto.Field("outcome", "rejected"), Dto.Field("reason", reason)));
        }

        // As the window's role rows: each named pawn is taken out of any role it has and put in the
        // role asked for (or among the spectators), with the window's own refusals.
        private static List<string> Assign(Map map, RitualRoleAssignments assignments, RitualRoleBody[] roles)
        {
            List<string> refusals = new List<string>();
            foreach (RitualRoleBody entry in roles ?? new RitualRoleBody[0])
            {
                bool spectate = string.Equals(entry.Role.Trim(), "spectate", StringComparison.OrdinalIgnoreCase);
                RitualRole role = spectate ? null : assignments.GetRole(entry.Role.Trim());
                if (!spectate && role == null)
                {
                    refusals.Add("No role '" + entry.Role + "' in this ritual: " + string.Join(", ", assignments.AllRolesForReading.Select(each => each.id).ToArray()) + ", or spectate.");
                    continue;
                }
                if (role != null)
                {
                    foreach (Pawn holder in assignments.AssignedPawns(role).ToList())
                    {
                        assignments.TryUnassignAnyRole(holder);
                    }
                }
                foreach (string id in entry.Pawns.Where(each => !string.IsNullOrWhiteSpace(each)))
                {
                    Pawn pawn = PawnReadService.FindPawn(map, id);
                    if (pawn == null)
                    {
                        refusals.Add("No pawn '" + id + "' on this map.");
                        continue;
                    }
                    assignments.TryUnassignAnyRole(pawn);
                    if (spectate)
                    {
                        if (!assignments.TryAssignSpectate(pawn))
                        {
                            refusals.Add(pawn.LabelShortCap + " cannot spectate.");
                        }
                        continue;
                    }
                    PsychicRitualRoleDef.Reason reason;
                    if (!assignments.TryAssign(pawn, role, out reason))
                    {
                        string why = assignments.PawnNotAssignableReason(pawn, role);
                        refusals.Add(pawn.LabelShortCap + " cannot be " + role.Label + (string.IsNullOrWhiteSpace(why) ? "." : ": " + why.StripTags()));
                    }
                }
            }
            return refusals;
        }

        // The role change ritual's choice of the role to give (or none, to take the current one away).
        private static List<string> SetRoleChange(RitualRoleAssignments assignments, string roleId)
        {
            if (string.Equals(roleId.Trim(), "none", StringComparison.OrdinalIgnoreCase))
            {
                assignments.SetRoleChangeSelection(null);
                return new List<string>();
            }
            Precept_Role role = FindPrecept<Precept_Role>(roleId);
            if (role == null)
            {
                return new List<string> { "No ideoligion role '" + roleId + "'; get_ideoligion lists roles." };
            }
            Pawn changer = assignments.AllRolesForReading.OfType<RitualRoleIdeoRoleChanger>().Select(each => assignments.FirstAssignedPawn(each)).FirstOrDefault(each => each != null);
            if (changer != null)
            {
                if (changer.Ideo != role.ideo)
                {
                    return new List<string> { changer.LabelShortCap + " is not of " + role.ideo.name + "." };
                }
                RoleRequirement unmet = role.GetFirstUnmetRequirement(changer);
                if (unmet != null)
                {
                    return new List<string> { changer.LabelShortCap + " does not meet " + role.LabelCap + "'s requirement: " + unmet.GetLabelCap(role) + "." };
                }
            }
            assignments.SetRoleChangeSelection(role);
            return new List<string>();
        }

        private static Dictionary<string, object> Describe(string id, string label, Thing target, RitualRoleAssignments assignments)
        {
            return Dto.Obj(
                Dto.Field("ritual", Dto.Obj(Dto.Field("id", id), Dto.Field("label", label))),
                Dto.Field("target", ReadUtil.ThingId(target)),
                Dto.Field("roles", assignments.AllRolesForReading.Select(role => (object)Dto.Obj(
                    Dto.Field("id", role.id),
                    Dto.Field("label", role.Label.ToString()),
                    Dto.Field("required", role.required),
                    Dto.Field("assigned", assignments.AssignedPawns(role).Select(pawn => (object)SummaryDto.Pawn(pawn)).ToArray()),
                    Dto.Field("candidates", assignments.CandidatesForRole(role, target, false, false, false).Take(10).Select(pawn => (object)pawn.LabelShortCap).ToArray()))).ToArray()),
                Dto.Field("roleToChangeTo", assignments.RoleChangeSelection == null ? null : assignments.RoleChangeSelection.LabelCap.ToString()),
                Dto.Field("spectators", assignments.SpectatorsForReading.Select(pawn => (object)pawn.LabelShortCap).ToArray()),
                Dto.Field("asleep", Asleep(assignments)),
                Dto.Field("excluded", Excluded(target, assignments)));
        }

        // Participants asleep: the window warns they will be woken (Dialog_BeginRitual.SleepingWarning).
        private static object[] Asleep(RitualRoleAssignments assignments)
        {
            object[] asleep = assignments.Participants.Where(pawn => !pawn.Awake()).Select(pawn => (object)pawn.LabelShortCap).ToArray();
            return asleep.Length == 0 ? null : asleep;
        }

        // Colonists on the map who take no part, each with the window's own reason
        // (RitualRoleAssignments.PawnNotAssignableReason: downed, bleeding, mental state, the
        // temperature at the target, busy in another lord job, the ritual's own rules), or that they
        // can never spectate this ritual, or are left out of the window's default spectators.
        private static object[] Excluded(Thing target, RitualRoleAssignments assignments)
        {
            Map map = target == null ? null : target.MapHeld;
            if (map == null)
            {
                return null;
            }
            List<object> excluded = new List<object>();
            foreach (Pawn pawn in map.mapPawns.FreeColonistsSpawned)
            {
                if (assignments.PawnParticipating(pawn))
                {
                    continue;
                }
                string reason;
                try
                {
                    reason = assignments.PawnNotAssignableReason(pawn, null);
                    if (string.IsNullOrWhiteSpace(reason))
                    {
                        reason = !assignments.CanEverSpectate(pawn) ? "cannot spectate this ritual" : "the ritual leaves them out of its default spectators; name the pawn under spectate in roles";
                    }
                }
                catch (Exception)
                {
                    reason = "unknown";
                }
                excluded.Add(Dto.Obj(Dto.Field("pawn", SummaryDto.Pawn(pawn)), Dto.Field("reason", reason.StripTags())));
            }
            return excluded.Count == 0 ? null : excluded.ToArray();
        }

        private static T FindPrecept<T>(string id) where T : Precept
        {
            string wanted = (id ?? "").Trim();
            IEnumerable<Ideo> ideos = Faction.OfPlayer.ideos == null ? Enumerable.Empty<Ideo>() : Faction.OfPlayer.ideos.AllIdeos;
            return ideos.SelectMany(ideo => ideo.PreceptsListForReading).OfType<T>().FirstOrDefault(precept =>
                precept.GetUniqueLoadID() == wanted || precept.Id.ToString() == wanted);
        }

        [DataContract]
        internal sealed class RitualBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "ritual")] public string Ritual { get; set; }
            [DataMember(Name = "ability")] public string Ability { get; set; }
            [DataMember(Name = "organizerId")] public string OrganizerId { get; set; }
            [DataMember(Name = "targetId")] public string TargetId { get; set; }
            [DataMember(Name = "roles")] public RitualRoleBody[] Roles { get; set; }
            [DataMember(Name = "roleToChangeTo")] public string RoleToChangeTo { get; set; }
            [DataMember(Name = "preview")] public bool? Preview { get; set; }
            [DataMember(Name = "confirm")] public bool? Confirm { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }

        [DataContract]
        internal sealed class RitualRoleBody
        {
            [DataMember(Name = "role")] public string Role { get; set; }
            [DataMember(Name = "pawns")] public string[] Pawns { get; set; }
        }
    }
}
