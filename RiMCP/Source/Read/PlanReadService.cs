using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.PlanService;

namespace RiMCP.Read
{
    // The read half of PlanService: the reply of GetPlans.
    internal static class PlanReadService
    {
        public static BridgeResponse GetPlans(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            Page<Plan> page = new Page<Plan>(context.Map.planManager.AllPlans, context.Request);
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("colors", Designator_Plan_Add.Colors.Select(color => (object)color.defName).ToArray()),
                Dto.Field("plans", page.Items.Select(plan => Describe(context.Map, plan, context.Request.Detail == ReadDetail.Full)).ToArray())),
                page.Truncated,
                page.NextCursor);
        }
    }
}
