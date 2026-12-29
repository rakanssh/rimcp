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
    // Mechanitors' control groups (Biotech), as their control group gizmos and the Mechs tab show
    // and set them: each group's work mode (MechanitorControlGroup.SetWorkMode, as the gizmo's
    // menu), its recharge thresholds (the gizmo's slider), and which group a mech is in
    // (MechanitorControlGroup.Assign, as the Mechs tab's dropdown).
    internal static class MechGroupService
    {

        // A mech in a list: its id and label, or the full summary with detail.
        internal static object Mech(Pawn mech, bool detail)
        {
            return detail ? SummaryDto.Pawn(mech) : (object)(ReadUtil.ThingId(mech) + " " + mech.LabelShortCap.StripTags());
        }

        internal static object Describe(Pawn mechanitor, bool detail)
        {
            Pawn_MechanitorTracker tracker = mechanitor.mechanitor;
            return Dto.Obj(
                Dto.Field("pawn", SummaryDto.Pawn(mechanitor)),
                Dto.Field("bandwidth", Dto.Obj(Dto.Field("used", tracker.UsedBandwidth), Dto.Field("total", tracker.TotalBandwidth))),
                Dto.Field("groups", tracker.controlGroups.Select(group => (object)Dto.Obj(
                    Dto.Field("group", group.Index),
                    Dto.Field("workMode", group.WorkMode == null ? null : group.WorkMode.defName),
                    Dto.Field("rechargeBelow", Math.Round(group.mechRechargeThresholds.min, 2)),
                    Dto.Field("rechargeUntil", Math.Round(group.mechRechargeThresholds.max, 2)),
                    Dto.Field("mechs", group.MechsForReading.Select(mech => Mech(mech, detail)).ToArray()))).ToArray()));
        }

        public static BridgeResponse SetMechGroup(BridgeRequest request, RouteMatch route)
        {
            MechGroupBody body = CommandUtil.ReadBody<MechGroupBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (!ModsConfig.BiotechActive)
            {
                throw new CommandException(409, "Mechanitors need the Biotech DLC.");
            }
            Validate(body);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("set_mech_group", requestId, context.Map, route["pawnId"], body.Group, body.WorkMode, body.Mechs == null ? null : string.Join(",", body.Mechs), body.RechargeBelow, body.RechargeUntil);
            return CommandReceipts.Once(context, key, () => Run(context, route["pawnId"], body));
        }

        internal static void Validate(MechGroupBody body)
        {
            if (!body.Group.HasValue)
            {
                throw new CommandException(400, "Give group: a control group number from list_mech_groups.");
            }
            if (body.WorkMode == null && (body.Mechs == null || body.Mechs.Length == 0) && !body.RechargeBelow.HasValue && !body.RechargeUntil.HasValue)
            {
                throw new CommandException(400, "Give workMode, mechs, or rechargeBelow and rechargeUntil.");
            }
            if (body.RechargeBelow.HasValue != body.RechargeUntil.HasValue)
            {
                throw new CommandException(400, "Give rechargeBelow and rechargeUntil together.");
            }
            if (body.RechargeBelow.HasValue && (body.RechargeBelow.Value < 0f || body.RechargeUntil.Value > 1f || body.RechargeBelow.Value > body.RechargeUntil.Value))
            {
                throw new CommandException(400, "rechargeBelow and rechargeUntil are energy levels from 0 to 1, rechargeBelow not above rechargeUntil.");
            }
        }

        internal static CommandResult Run(CommandContext context, string pawnId, MechGroupBody body)
        {
            Pawn mechanitor = CommandUtil.ResolveSpawnedPawn(context, pawnId);
            if (!MechanitorUtility.IsMechanitor(mechanitor) || mechanitor.mechanitor == null)
            {
                throw new CommandException(409, AgentLog.Name(mechanitor) + " is not a mechanitor.");
            }
            MechanitorControlGroup group = mechanitor.mechanitor.controlGroups.FirstOrDefault(each => each.Index == body.Group.Value);
            if (group == null)
            {
                throw new CommandException(404, AgentLog.Name(mechanitor) + " has control groups 1 to " + mechanitor.mechanitor.controlGroups.Count + ".");
            }
            MechWorkModeDef mode = body.WorkMode == null ? null : CommandUtil.ResolveDef<MechWorkModeDef>(body.WorkMode, "workMode", "Mech work mode");
            List<Pawn> mechs = new List<Pawn>();
            foreach (string id in (body.Mechs ?? new string[0]).Where(each => !string.IsNullOrWhiteSpace(each)).Distinct())
            {
                Pawn mech = PawnReadService.FindPawn(context.Map, id);
                if (mech == null || !mech.IsColonyMech)
                {
                    throw new CommandException(404, "No colony mech '" + id + "' on this map.");
                }
                if (MechanitorUtility.GetOverseer(mech) != mechanitor)
                {
                    throw new CommandException(409, AgentLog.Name(mech) + " is not overseen by " + AgentLog.Name(mechanitor) + ".");
                }
                if (MechanitorUtility.IsGestating(mech))
                {
                    throw new CommandException(409, AgentLog.Name(mech) + " is still gestating.");
                }
                mechs.Add(mech);
            }

            string asked = "Change " + AgentLog.Name(mechanitor) + "'s control group " + group.Index;
            AgentLog.About(asked, mechanitor);
            List<string> changes = new List<string>();
            foreach (Pawn mech in mechs.Where(mech => MechanitorUtility.GetMechControlGroup(mech) != group))
            {
                group.Assign(mech);
                changes.Add("assigned " + mech.LabelShortCap);
            }
            if (mode != null && group.WorkMode != mode)
            {
                group.SetWorkMode(mode);
                changes.Add("work mode " + mode.label);
            }
            if (body.RechargeBelow.HasValue)
            {
                FloatRange range = new FloatRange(body.RechargeBelow.Value, body.RechargeUntil.Value);
                if (group.mechRechargeThresholds != range)
                {
                    group.mechRechargeThresholds = range;
                    changes.Add("recharge " + range.min.ToStringPercent() + " to " + range.max.ToStringPercent());
                }
            }
            if (changes.Count > 0)
            {
                AgentLog.Done("Control group " + group.Index + " of " + AgentLog.Name(mechanitor) + ": " + string.Join(", ", changes.ToArray()), mechanitor);
            }
            else
            {
                AgentLog.NoChange(asked + ": already so", mechanitor);
            }
            Dictionary<string, object> data = (Dictionary<string, object>)Describe(mechanitor, true);
            data["outcome"] = changes.Count > 0 ? "applied" : "alreadySatisfied";
            data["changed"] = changes.ToArray();
            return new CommandResult(changes.Count > 0, data);
        }

        [DataContract]
        internal sealed class MechGroupBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "group")] public int? Group { get; set; }
            [DataMember(Name = "workMode")] public string WorkMode { get; set; }
            [DataMember(Name = "mechs")] public string[] Mechs { get; set; }
            [DataMember(Name = "rechargeBelow")] public float? RechargeBelow { get; set; }
            [DataMember(Name = "rechargeUntil")] public float? RechargeUntil { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
