using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.SurgeryService;

namespace RiMCP.Read
{
    // The read half of SurgeryService: the reply of ListSurgeries.
    internal static class SurgeryReadService
    {
        public static BridgeResponse ListSurgeries(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            Pawn pawn = PawnReadService.FindPawn(context.Map, route["pawnId"]);
            if (pawn == null || !pawn.Spawned)
            {
                return BridgeResponse.Error(404, "Pawn not found on this map.");
            }
            string refusal = OperationsRefusal(pawn);
            bool full = context.Request.Detail == ReadDetail.Full;
            bool normal = context.Request.Detail != ReadDetail.Summary;
            Building_Bed bed = SurgeryStatus.ExpectedBed(pawn);
            List<SurgeryOption> options = refusal == null ? Options(pawn).ToList() : new List<SurgeryOption>();
            Page<SurgeryOption> page = new Page<SurgeryOption>(options, context.Request);
            // Surgeon, medicine and bed factors are the same for every operation; only the recipe's
            // own factor differs, so they are given once.
            SurgeryOption sample = options.FirstOrDefault(option => option.Reason == null && option.Recipe.surgeryOutcomeEffect != null);
            object[] sampleRows = sample == null ? null : SurgeryStatus.Surgeons(pawn, sample.Recipe, sample.Part, null, bed);
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("pawn", SummaryDto.Pawn(pawn)),
                Dto.Field("operationsAllowed", refusal == null),
                Dto.Field("reason", refusal),
                Dto.Field("queued", Queued(pawn)),
                Dto.Field("queuedStatus", SurgeryStatus.Describe(pawn, full)),
                Dto.Field("surgeons", full ? null : SurgeryStatus.SharedFactors(sampleRows)),
                Dto.Field("bed", bed == null ? null : Dto.Obj(Dto.Field("id", ReadUtil.ThingId(bed)), Dto.Field("label", bed.LabelShortCap.StripTags()), Dto.Field("surgerySuccessChanceFactor", SurgeryStatus.BedBreakdown(bed)))),
                Dto.Field("available", page.Items.Select(option => Describe(pawn, option, bed, full, normal)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }
    }
}
