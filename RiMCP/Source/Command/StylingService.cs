using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;
using Verse.AI;

namespace RiMCP.Command
{
    // A styling station (Ideology), as its window does when the pawn reaches it: the hair, beard and
    // tattoos it offers are those the pawn would choose (PawnStyleItemChooser.WantsToUseStyle) or
    // already has; Accept stores the new look (Pawn_StyleTracker.SetupNextLookChangeData) and gives
    // the pawn the UseStylingStation job, which changes it there. Here the walk to the station that
    // opens the window is skipped and the job is given directly. Hair colour, which needs dye, and
    // apparel colours are left to the window.
    internal static class StylingService
    {
        public static BridgeResponse StylePawn(BridgeRequest request, RouteMatch route)
        {
            StyleBody body = CommandUtil.ReadBody<StyleBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (string.IsNullOrWhiteSpace(body.StationId))
            {
                throw new CommandException(400, "Give stationId: a styling station from list_buildings.");
            }
            if (!ModsConfig.IdeologyActive)
            {
                throw new CommandException(409, "Styling stations need the Ideology DLC.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            RequestKey key = RequestKey.For("style_pawn", requestId, context.Map, route["pawnId"], body.StationId, body.Hair, body.Beard, body.FaceTattoo, body.BodyTattoo, body.Preview == true);
            return CommandReceipts.Once(context, key, () => Run(context, route["pawnId"], body));
        }

        private static CommandResult Run(CommandContext context, string pawnId, StyleBody body)
        {
            Pawn pawn = CommandUtil.ResolvePlayerControlledPawn(context, pawnId);
            Building station = BuildingReadService.FindBuilding(context.Map, body.StationId);
            if (!(station is Building_StylingStation))
            {
                throw new CommandException(404, "No styling station '" + body.StationId + "' on this map.");
            }
            if (pawn.style == null || pawn.story == null)
            {
                throw new CommandException(409, AgentLog.Name(pawn) + " has no style to change.");
            }
            HairDef hair = Choose(pawn, body.Hair, pawn.story.hairDef, null, "hair");
            BeardDef beard = pawn.style.CanWantBeard ? Choose(pawn, body.Beard, pawn.style.beardDef, null, "beard") : null;
            if (!pawn.style.CanWantBeard && !string.IsNullOrWhiteSpace(body.Beard))
            {
                throw new CommandException(409, AgentLog.Name(pawn) + " cannot have a beard.");
            }
            TattooDef face = Choose(pawn, body.FaceTattoo, pawn.style.FaceTattoo, TattooType.Face, "faceTattoo");
            TattooDef bodyTattoo = Choose(pawn, body.BodyTattoo, pawn.style.BodyTattoo, TattooType.Body, "bodyTattoo");
            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("pawn", SummaryDto.Pawn(pawn)),
                Dto.Field("current", Dto.Obj(
                    Dto.Field("hair", Name(pawn.story.hairDef)),
                    Dto.Field("beard", Name(pawn.style.beardDef)),
                    Dto.Field("faceTattoo", Name(pawn.style.FaceTattoo)),
                    Dto.Field("bodyTattoo", Name(pawn.style.BodyTattoo)))),
                Dto.Field("options", Dto.Obj(
                    Dto.Field("hair", Offered<HairDef>(pawn, pawn.story.hairDef, null)),
                    Dto.Field("beard", pawn.style.CanWantBeard ? Offered<BeardDef>(pawn, pawn.style.beardDef, null) : null),
                    Dto.Field("faceTattoo", Offered<TattooDef>(pawn, pawn.style.FaceTattoo, TattooType.Face)),
                    Dto.Field("bodyTattoo", Offered<TattooDef>(pawn, pawn.style.BodyTattoo, TattooType.Body)))));
            bool same = hair == pawn.story.hairDef && beard == pawn.style.beardDef && face == pawn.style.FaceTattoo && bodyTattoo == pawn.style.BodyTattoo;
            if (body.Preview == true)
            {
                data["outcome"] = "preview";
                return new CommandResult(false, data);
            }
            string asked = "Restyle " + AgentLog.Name(pawn);
            AgentLog.About(asked, pawn);
            if (same)
            {
                AgentLog.NoChange(asked + ": already so", pawn);
                data["outcome"] = "alreadySatisfied";
                return new CommandResult(false, data);
            }
            if (!pawn.CanReserveAndReach(station, PathEndMode.InteractionCell, Danger.Deadly))
            {
                string reason = AgentLog.Name(pawn) + " cannot reach " + station.LabelShort + ".";
                AgentLog.Refused(asked, reason, pawn);
                data["outcome"] = "rejected";
                data["reason"] = reason;
                return new CommandResult(false, data);
            }
            pawn.style.SetupNextLookChangeData(hair, beard, face, bodyTattoo, pawn.story.HairColor);
            bool ordered = pawn.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.UseStylingStation, station), JobTag.Misc);
            if (ordered)
            {
                AgentLog.Done("Sent " + AgentLog.Name(pawn) + " to " + station.LabelShort + " for a new look", pawn);
            }
            else
            {
                AgentLog.Refused(asked, "The pawn did not take the job.", pawn);
            }
            data["outcome"] = ordered ? "applied" : "rejected";
            data["reason"] = ordered ? null : "The pawn did not take the job.";
            data["next"] = Dto.Obj(Dto.Field("hair", Name(hair)), Dto.Field("beard", Name(beard)), Dto.Field("faceTattoo", Name(face)), Dto.Field("bodyTattoo", Name(bodyTattoo)));
            return new CommandResult(ordered, data);
        }

        // As the window's lists: what the pawn would choose, or has now; tattoos of the tab's kind.
        private static List<T> Options<T>(Pawn pawn, T current, TattooType? type) where T : StyleItemDef
        {
            return DefDatabase<T>.AllDefsListForReading
                .Where(def => PawnStyleItemChooser.WantsToUseStyle(pawn, def, type) || def == current)
                .Where(def => !type.HasValue || (def is TattooDef && (def as TattooDef).tattooType == type.Value))
                .ToList();
        }

        private static object[] Offered<T>(Pawn pawn, T current, TattooType? type) where T : StyleItemDef
        {
            return Options(pawn, current, type).Select(def => (object)def.defName).ToArray();
        }

        private static T Choose<T>(Pawn pawn, string name, T current, TattooType? type, string field) where T : StyleItemDef
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return current;
            }
            List<T> offered = Options(pawn, current, type);
            T found = offered.FirstOrDefault(def => string.Equals(def.defName, name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (found == null)
            {
                throw new CommandException(409, "'" + name + "' is not offered for " + field + "; preview lists the options.");
            }
            return found;
        }

        private static string Name(Def def)
        {
            return def == null ? null : def.defName;
        }

        [DataContract]
        internal sealed class StyleBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "stationId")] public string StationId { get; set; }
            [DataMember(Name = "hair")] public string Hair { get; set; }
            [DataMember(Name = "beard")] public string Beard { get; set; }
            [DataMember(Name = "faceTattoo")] public string FaceTattoo { get; set; }
            [DataMember(Name = "bodyTattoo")] public string BodyTattoo { get; set; }
            [DataMember(Name = "preview")] public bool? Preview { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
