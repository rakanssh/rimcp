using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.MechGroupService;

namespace RiMCP.Read
{
    // The read half of MechGroupService: the reply of GetMechGroups.
    internal static class MechGroupReadService
    {
        public static BridgeResponse GetMechGroups(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            if (!ModsConfig.BiotechActive)
            {
                return ReadEnvelope.Ok(context, Dto.Obj(Dto.Field("active", false), Dto.Field("mechanitors", new object[0])));
            }
            bool detail = context.Request.Detail != ReadDetail.Summary;
            Page<Pawn> page = new Page<Pawn>(context.Map.mapPawns.FreeColonistsSpawned.Where(MechanitorUtility.IsMechanitor), context.Request);
            IEnumerable<MechWorkModeDef> modes = DefDatabase<MechWorkModeDef>.AllDefsListForReading.OrderBy(mode => mode.uiOrder);
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("active", true),
                Dto.Field("workModes", detail ? modes.Select(mode => (object)Dto.Obj(
                    Dto.Field("defName", mode.defName),
                    Dto.Field("label", mode.LabelCap.ToString()),
                    Dto.Field("description", mode.description))).ToArray() : modes.Select(mode => (object)mode.defName).ToArray()),
                Dto.Field("mechanitors", page.Items.Select(mechanitor => Describe(mechanitor, detail)).ToArray()),
                Dto.Field("uncontrolledMechs", context.Map.mapPawns.SpawnedColonyMechs.Where(mech => MechanitorUtility.GetOverseer(mech) == null).Select(mech => Mech(mech, detail)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }
    }
}
