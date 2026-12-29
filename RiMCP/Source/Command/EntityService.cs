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
    // Anomaly entities: the entity codex (Dialog_EntityCodex), and entities to capture or held on
    // holding platforms with the Entity tab's settings (ITab_Entity). Capture and transfer go through
    // StudyUtility.TargetHoldingPlatformForEntity's own targeting, given the platform asked for.
    internal static class EntityService
    {

        internal static IEnumerable<Building_HoldingPlatform> Platforms(Map map)
        {
            return map.listerThings.AllThings.OfType<Building_HoldingPlatform>().Where(platform => platform.Faction == Faction.OfPlayer && platform.Spawned);
        }

        internal static CompEntityHolder Holder(Thing platform)
        {
            return platform.TryGetComp<CompEntityHolder>();
        }

        internal static CompHoldingPlatformTarget Target(Pawn pawn)
        {
            return pawn.TryGetComp<CompHoldingPlatformTarget>();
        }

        internal static object Describe(Pawn entity, Building_HoldingPlatform platform)
        {
            CompHoldingPlatformTarget target = Target(entity);
            CompStudiable study = entity.TryGetComp<CompStudiable>();
            float escapeDays = platform == null ? -1f : ContainmentUtility.InitiateEscapeMtbDays(entity, new System.Text.StringBuilder());
            Thing heading = target == null ? null : target.targetHolder;
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(entity)),
                Dto.Field("label", entity.LabelShortCap.StripTags()),
                Dto.Field("platform", platform == null ? null : ReadUtil.ThingId(platform)),
                Dto.Field("headingTo", heading == null ? null : ReadUtil.ThingId(heading)),
                Dto.Field("minimumContainmentStrength", Math.Round(entity.GetStatValue(StatDefOf.MinimumContainmentStrength), 1)),
                Dto.Field("containmentMode", platform == null || target == null ? null : target.containmentMode.ToString()),
                Dto.Field("canBeExecuted", target == null ? null : (object)target.Props.canBeExecuted),
                Dto.Field("extractBioferrite", platform == null || target == null ? null : (object)target.extractBioferrite),
                Dto.Field("escapeMtbDays", platform == null ? null : escapeDays <= 0f ? null : (object)Math.Round(escapeDays, 1)),
                Dto.Field("study", study == null ? null : Dto.Obj(
                    Dto.Field("enabled", study.studyEnabled),
                    Dto.Field("progress", Math.Round(study.ProgressPercent, 3)),
                    Dto.Field("completed", study.Completed),
                    Dto.Field("knowledgeCategory", study.KnowledgeCategory == null ? null : study.KnowledgeCategory.LabelCap.ToString()),
                    Dto.Field("knowledgePerStudy", Math.Round(study.AdjustedAnomalyKnowledgePerStudy, 2)),
                    Dto.Field("nextStudyInTicks", study.TicksTilNextStudy > 0 ? (object)study.TicksTilNextStudy : null))));
        }

        public static BridgeResponse SetEntity(BridgeRequest request, RouteMatch route)
        {
            EntityBody body = CommandUtil.ReadBody<EntityBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            Validate(body);
            if (!ModsConfig.AnomalyActive)
            {
                throw new CommandException(409, "Entities need the Anomaly DLC.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            RequestKey key = RequestKey.For("set_entity", requestId, context.Map, route["entityId"], body.PlatformId, body.CancelTransfer == true, body.ContainmentMode, body.ExtractBioferrite);
            return CommandReceipts.Once(context, key, () => Run(context, route["entityId"], body));
        }

        internal static void Validate(EntityBody body)
        {
            if (body.PlatformId == null && body.CancelTransfer != true && body.ContainmentMode == null && !body.ExtractBioferrite.HasValue)
            {
                throw new CommandException(400, "Give platformId, cancelTransfer, containmentMode or extractBioferrite.");
            }
            if (body.PlatformId != null && body.CancelTransfer == true)
            {
                throw new CommandException(400, "Give platformId or cancelTransfer, not both.");
            }
            EntityContainmentMode mode;
            if (body.ContainmentMode != null && !Enum.TryParse(body.ContainmentMode.Trim(), true, out mode))
            {
                throw new CommandException(400, "containmentMode is one of: " + string.Join(", ", Enum.GetNames(typeof(EntityContainmentMode))) + ".");
            }
        }

        internal static CommandResult Run(CommandContext context, string entityId, EntityBody body)
        {
            Map map = context.Map;
            Building_HoldingPlatform platform = Platforms(map).FirstOrDefault(each => each.HeldPawn != null && Lookup.Is(each.HeldPawn, entityId));
            Pawn entity = platform != null ? platform.HeldPawn : Lookup.Pawn(map, entityId);
            CompHoldingPlatformTarget target = entity == null ? null : Target(entity);
            if (target == null)
            {
                throw new CommandException(404, "No entity '" + entityId + "' to hold on this map; list_entities lists them.");
            }
            string asked = "Change " + AgentLog.Name(entity) + "'s containment";
            AgentLog.About(asked, entity);
            Dictionary<string, object> data = Dto.Obj(Dto.Field("entity", SummaryDto.Pawn(entity)));
            List<string> changed = new List<string>();
            List<string> refused = new List<string>();
            if (body.ContainmentMode != null || body.ExtractBioferrite.HasValue)
            {
                if (platform == null)
                {
                    throw new CommandException(409, AgentLog.Name(entity) + " is not held on a platform; containmentMode and extractBioferrite are for held entities.");
                }
            }
            if (body.ContainmentMode != null)
            {
                EntityContainmentMode mode = (EntityContainmentMode)Enum.Parse(typeof(EntityContainmentMode), body.ContainmentMode.Trim(), true);
                if (mode == EntityContainmentMode.Execute && !target.Props.canBeExecuted)
                {
                    refused.Add("CantBeExecuted".Translate().ToString().StripTags());
                }
                else if (target.containmentMode != mode)
                {
                    target.containmentMode = mode;
                    changed.Add("mode " + mode);
                }
            }
            if (body.ExtractBioferrite.HasValue && target.extractBioferrite != body.ExtractBioferrite.Value)
            {
                if (!ResearchProjectDefOf.BioferriteExtraction.IsFinished)
                {
                    refused.Add("RequiresBioferriteExtraction".Translate().ToString().StripTags());
                }
                else if (platform.HasAttachedBioferriteHarvester)
                {
                    refused.Add("BioferriteHarvesterAttached".Translate().ToString().StripTags());
                }
                else
                {
                    target.extractBioferrite = body.ExtractBioferrite.Value;
                    changed.Add("extract bioferrite " + (body.ExtractBioferrite.Value ? "on" : "off"));
                }
            }
            if (body.CancelTransfer == true && target.targetHolder != null)
            {
                target.targetHolder = null;
                changed.Add("transfer cancelled");
            }
            if (body.PlatformId != null)
            {
                string reason = Hold(map, entity, target, platform, body.PlatformId, data);
                if (reason == null)
                {
                    changed.Add((platform == null ? "capture to " : "transfer to ") + body.PlatformId);
                }
                else
                {
                    refused.Add(reason);
                }
            }
            data["changed"] = changed.Count == 0 ? null : changed.ToArray();
            data["refused"] = refused.Count == 0 ? null : refused.ToArray();
            data["entityNow"] = Describe(entity, platform);
            if (refused.Count > 0)
            {
                AgentLog.Refused(asked, string.Join(" ", refused.ToArray()), entity);
            }
            if (changed.Count > 0)
            {
                AgentLog.Done("Set " + AgentLog.Name(entity) + ": " + string.Join(", ", changed.ToArray()), entity);
            }
            else if (refused.Count == 0)
            {
                AgentLog.NoChange(asked + ": already so", entity);
            }
            data["outcome"] = changed.Count > 0 ? (refused.Count > 0 ? "partial" : "applied") : refused.Count > 0 ? "rejected" : "alreadySatisfied";
            return new CommandResult(changed.Count > 0, data);
        }

        // The Capture or Transfer button: its targeting, given the platform; a colonist then carries it.
        internal static string Hold(Map map, Pawn entity, CompHoldingPlatformTarget target, Building_HoldingPlatform source, string platformId, Dictionary<string, object> data)
        {
            Building_HoldingPlatform platform = Platforms(map).FirstOrDefault(each => Lookup.Is(each, platformId));
            if (platform == null)
            {
                return "No holding platform '" + platformId + "' of the colony on this map.";
            }
            if (platform == source)
            {
                return AgentLog.Name(entity) + " is already held there.";
            }
            if (source == null && !target.CanBeCaptured)
            {
                return AgentLog.Name(entity) + " cannot be captured now.";
            }
            if (Targets.Active())
            {
                throw new CommandException(409, "The player is choosing a target in game; try again when they finish.");
            }
            Dictionary<string, object> targeting = null;
            string message;
            GameMessages.Capture(() =>
            {
                StudyUtility.TargetHoldingPlatformForEntity(null, entity, source != null, source);
                targeting = Targets.Resolve(platform, map);
                return target.targetHolder == platform;
            }, false, out message);
            if (targeting != null && (targeting["targeting"] as string) == "cancelled")
            {
                return (string)targeting["reason"];
            }
            if (target.targetHolder != platform)
            {
                return message ?? "The game did not take that platform.";
            }
            if (!ContainmentUtility.SafelyContains(platform, entity))
            {
                data["warning"] = "MessageTargetBelowMinimumContainmentStrength".Translate(platform.Label, entity.Label).ToString().StripTags();
            }
            return null;
        }

        [DataContract]
        internal sealed class EntityBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "platformId")] public string PlatformId { get; set; }
            [DataMember(Name = "cancelTransfer")] public bool? CancelTransfer { get; set; }
            [DataMember(Name = "containmentMode")] public string ContainmentMode { get; set; }
            [DataMember(Name = "extractBioferrite")] public bool? ExtractBioferrite { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
