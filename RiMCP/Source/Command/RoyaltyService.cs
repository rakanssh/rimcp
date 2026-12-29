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
    // Royal titles and permits (Royalty). A pawn's royal aid button lists its permits' options
    // (RoyalTitlePermitWorker.GetRoyalAidOptions); choosing one either acts at once or starts
    // targeting, which here is given the target asked for, through the targeting source's own
    // checks, as a click would.
    internal static class RoyaltyService
    {
        public static object Serialize(Pawn pawn)
        {
            if (!ModsConfig.RoyaltyActive || pawn.royalty == null)
            {
                return null;
            }
            List<Faction> factions = pawn.royalty.AllTitlesForReading.Select(title => title.faction)
                .Concat(Find.FactionManager.AllFactionsVisible.Where(faction => pawn.royalty.GetFavor(faction) > 0))
                .Distinct().ToList();
            return Dto.Obj(
                Dto.Field("factions", factions.Select(faction =>
                {
                    RoyalTitleDef title = pawn.royalty.GetCurrentTitle(faction);
                    RoyalTitleDef next = title == null ? faction.def.RoyalTitlesAwardableInSeniorityOrderForReading.FirstOrDefault() : title.GetNextTitle(faction);
                    return (object)Dto.Obj(
                        Dto.Field("faction", faction.Name),
                        Dto.Field("factionId", faction.GetUniqueLoadID()),
                        Dto.Field("title", title == null ? null : title.GetLabelCapFor(pawn).ToString()),
                        Dto.Field("titleDef", title == null ? null : title.defName),
                        Dto.Field("honor", pawn.royalty.GetFavor(faction)),
                        Dto.Field("nextTitle", next == null ? null : next.GetLabelCapFor(pawn).ToString()),
                        Dto.Field("honorForNextTitle", next == null ? null : (object)next.favorCost),
                        Dto.Field("permitPoints", pawn.royalty.GetPermitPoints(faction)));
                }).ToArray()),
                Dto.Field("permits", pawn.royalty.AllFactionPermits.Select(permit => (object)Dto.Obj(
                    Dto.Field("permit", permit.Permit.defName),
                    Dto.Field("label", permit.Permit.LabelCap.ToString()),
                    Dto.Field("faction", permit.Faction == null ? null : permit.Faction.Name),
                    Dto.Field("onCooldown", permit.OnCooldown),
                    Dto.Field("usableAgainInTicks", permit.OnCooldown ? (object)Math.Max(0, permit.LastUsedTick + (int)(permit.Permit.cooldownDays * GenDate.TicksPerDay) - Find.TickManager.TicksGame) : null))).ToArray()),
                Dto.Field("requirements", Requirements(pawn)));
        }

        // What the pawn's titles ask of the colony, as the title's tooltip and the throne room and
        // bedroom alerts tell it: each room requirement with whether the pawn's throne room or
        // bedroom meets it (RoomRequirement.Met), the unmet ones as the alerts list them, the
        // apparel the titles want, and when the last decree was.
        private static object Requirements(Pawn pawn)
        {
            Pawn_RoyaltyTracker royalty = pawn.royalty;
            RoyalTitle throneTitle = royalty.HighestTitleWithThroneRoomRequirements();
            RoyalTitle bedroomTitle = royalty.HighestTitleWithBedroomRequirements();
            Building_Throne throne = pawn.ownership == null ? null : pawn.ownership.AssignedThrone;
            Room throneRoom = throne == null || !throne.Spawned ? null : throne.GetRoom();
            Room bedroom = pawn.ownership == null ? null : pawn.ownership.OwnedRoom;
            List<ApparelRequirement> apparel = royalty.AllTitlesInEffectForReading.Where(title => title.def.requiredApparel != null)
                .SelectMany(title => title.def.requiredApparel).Where(each => each != null).ToList();
            if (throneTitle == null && bedroomTitle == null && apparel.Count == 0)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("throneRoom", throneTitle == null ? null : Dto.Obj(
                    Dto.Field("title", throneTitle.def.GetLabelCapFor(pawn).ToString()),
                    Dto.Field("required", royalty.CanRequireThroneroom()),
                    Dto.Field("throne", throne == null ? null : RiMCP.Read.SummaryDto.Thing(throne)),
                    Dto.Field("requirements", Rooms(throneTitle.def.throneRoomRequirements, throneRoom, pawn)),
                    Dto.Field("unmet", royalty.GetUnmetThroneroomRequirements(true, false).Select(each => (object)each.ToString().StripTags()).ToArray()))),
                Dto.Field("bedroom", bedroomTitle == null ? null : Dto.Obj(
                    Dto.Field("title", bedroomTitle.def.GetLabelCapFor(pawn).ToString()),
                    Dto.Field("required", royalty.CanRequireBedroom()),
                    Dto.Field("hasPersonalBedroom", royalty.HasPersonalBedroom()),
                    Dto.Field("requirements", Rooms(bedroomTitle.def.GetBedroomRequirements(pawn), bedroom, pawn)),
                    Dto.Field("unmet", royalty.GetUnmetBedroomRequirements(true, false).Select(each => (object)each.ToString().StripTags()).ToArray()))),
                Dto.Field("apparel", !royalty.allowApparelRequirements || apparel.Count == 0 ? null : apparel.Select(requirement => (object)Dto.Obj(
                    Dto.Field("label", requirement.ToString().StripTags()),
                    Dto.Field("met", pawn.apparel == null ? null : (object)requirement.IsMet(pawn)),
                    Dto.Field("apparel", requirement.AllRequiredApparel(pawn.gender).Distinct().Select(piece => (object)Dto.Obj(
                        Dto.Field("defName", piece.defName),
                        Dto.Field("label", piece.LabelCap.ToString()),
                        Dto.Field("worn", pawn.apparel != null && pawn.apparel.WornApparel.Any(worn => worn.def == piece)),
                        Dto.Field("madeBy", RiMCP.Read.DefReadService.MadeBy(piece, 3)))).ToArray()))).ToArray()),
                Dto.Field("lastDecreeTicksAgo", royalty.lastDecreeTicks < 0 ? null : (object)(Find.TickManager.TicksGame - royalty.lastDecreeTicks)));
        }

        private static object[] Rooms(IEnumerable<RoomRequirement> requirements, Room room, Pawn pawn)
        {
            return requirements == null ? null : requirements.Select(requirement => (object)Dto.Obj(
                Dto.Field("label", requirement.LabelCap(room).ToString().StripTags()),
                Dto.Field("met", room == null ? null : (object)requirement.Met(room, pawn)))).ToArray();
        }

        public static BridgeResponse UsePermit(BridgeRequest request, RouteMatch route)
        {
            PermitBody body = CommandUtil.ReadBody<PermitBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (string.IsNullOrWhiteSpace(body.Permit))
            {
                throw new CommandException(400, "Give permit: a permit defName from get_pawn include=[\"royalty\"].");
            }
            int number;
            if (body.Option != null && (!int.TryParse(body.Option.Trim(), out number) || number < 1))
            {
                throw new CommandException(400, "option is an option number from preview.");
            }
            if (!string.IsNullOrWhiteSpace(body.TargetId) && (body.X.HasValue || body.Z.HasValue))
            {
                throw new CommandException(400, "Give targetId or a cell, not both.");
            }
            if (!ModsConfig.RoyaltyActive)
            {
                throw new CommandException(409, "Permits need the Royalty DLC.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            RequestKey key = RequestKey.For("use_permit", requestId, context.Map, route["pawnId"], body.Permit, body.FactionId, body.Option, body.TargetId, body.X, body.Z, body.Preview == true);
            return CommandReceipts.Once(context, key, () => Run(context, route["pawnId"], body));
        }

        private static CommandResult Run(CommandContext context, string pawnId, PermitBody body)
        {
            Pawn pawn = CommandUtil.ResolvePlayerControlledPawn(context, pawnId);
            if (pawn.royalty == null)
            {
                throw new CommandException(409, AgentLog.Name(pawn) + " has no royal titles.");
            }
            List<FactionPermit> held = pawn.royalty.AllFactionPermits.Where(each => string.Equals(each.Permit.defName, body.Permit.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            if (!string.IsNullOrWhiteSpace(body.FactionId))
            {
                held = held.Where(each => each.Faction != null && (each.Faction.GetUniqueLoadID() == body.FactionId.Trim() || each.Faction.Name == body.FactionId.Trim())).ToList();
            }
            if (held.Count == 0)
            {
                throw new CommandException(404, AgentLog.Name(pawn) + " holds no permit '" + body.Permit + "'" + (body.FactionId == null ? "" : " from that faction") + "; get_pawn include=[\"royalty\"] lists permits.");
            }
            if (held.Count > 1)
            {
                throw new CommandException(400, "Several factions grant " + body.Permit + "; give factionId.");
            }
            FactionPermit permit = held[0];
            Map map = context.Map;
            List<FloatMenuOption> options = (permit.Permit.Worker.GetRoyalAidOptions(map, pawn, permit.Faction) ?? Enumerable.Empty<FloatMenuOption>()).ToList();
            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("pawn", SummaryDto.Pawn(pawn)),
                Dto.Field("permit", permit.Permit.defName),
                Dto.Field("options", options.Select((option, index) => (object)Dto.Obj(
                    Dto.Field("option", (index + 1).ToString()),
                    Dto.Field("label", option.Label.StripTags()),
                    Dto.Field("disabled", option.Disabled ? (object)true : null))).ToArray()),
                Dto.Field("targeting", permit.Permit.Worker is RoyalTitlePermitWorker_Targeted ? "a cell or thing on the map shown (x and z, or targetId)" : null));
            if (body.Preview == true)
            {
                data["outcome"] = "preview";
                return new CommandResult(false, data);
            }
            string asked = "Use " + AgentLog.Name(pawn) + "'s permit " + permit.Permit.label;
            AgentLog.About(asked, pawn);
            FloatMenuOption chosen;
            if (!string.IsNullOrWhiteSpace(body.Option))
            {
                int index;
                if (!int.TryParse(body.Option.Trim(), out index) || index < 1 || index > options.Count)
                {
                    throw new CommandException(400, "option must be 1 to " + options.Count + ".");
                }
                chosen = options[index - 1];
            }
            else
            {
                chosen = options.FirstOrDefault(each => !each.Disabled) ?? options.FirstOrDefault();
                if (options.Count(each => !each.Disabled) > 1)
                {
                    throw new CommandException(400, "This permit offers several options; give option from preview.");
                }
            }
            if (chosen == null || chosen.Disabled || chosen.action == null)
            {
                string reason = chosen == null ? "The permit offers nothing now." : chosen.Label.StripTags();
                AgentLog.Refused(asked, reason, pawn);
                data["outcome"] = "rejected";
                data["reason"] = reason;
                return new CommandResult(false, data);
            }
            LocalTargetInfo aim = Targets.Parse(map, body.TargetId, body.X, body.Z, "target");
            if (Targets.Active())
            {
                throw new CommandException(409, "The player is choosing a target in game; try again when they finish.");
            }
            List<Window> before = FollowUps.Snapshot();
            Dictionary<string, object> targeting = null;
            Selection.With(pawn, () =>
            {
                try
                {
                    chosen.action();
                }
                catch
                {
                    if (Targets.Active())
                    {
                        Targets.Cancel();
                    }
                    throw;
                }
                targeting = Targets.Resolve(aim, map);
            });
            data["targeting"] = targeting;
            bool cancelled = targeting != null && (targeting["targeting"] as string) == "cancelled";
            FollowUps.Report(data, "use_permit", asked, FollowUps.OpenedSince(before), selected: pawn);
            if (cancelled)
            {
                AgentLog.Refused(asked, (string)targeting["reason"], pawn);
                data["outcome"] = "rejected";
                data["reason"] = targeting["reason"];
                return new CommandResult(false, data);
            }
            AgentLog.Done("Used " + AgentLog.Name(pawn) + "'s permit " + permit.Permit.label, pawn);
            data["outcome"] = "applied";
            return new CommandResult(true, data);
        }

        [DataContract]
        internal sealed class PermitBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "permit")] public string Permit { get; set; }
            [DataMember(Name = "factionId")] public string FactionId { get; set; }
            [DataMember(Name = "option")] public string Option { get; set; }
            [DataMember(Name = "targetId")] public string TargetId { get; set; }
            [DataMember(Name = "x")] public int? X { get; set; }
            [DataMember(Name = "z")] public int? Z { get; set; }
            [DataMember(Name = "preview")] public bool? Preview { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
