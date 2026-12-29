using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.GravshipService;

namespace RiMCP.Read
{
    // The read half of GravshipService: the reply of GetGravship.
    internal static class GravshipReadService
    {
        public static BridgeResponse GetGravship(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            List<Building_GravEngine> engines = GravshipStatus.Engines(context.Map);
            string tileText = context.Request.Get("tile");
            object destination = null;
            if (!string.IsNullOrWhiteSpace(tileText))
            {
                Building_GravEngine engine = Engine(context.Map, context.Request.Get("engineId"), engines);
                string refusal;
                destination = GravshipStatus.Destination(engine, CaravanService.ParseTile(tileText), out refusal);
            }
            object[] suggested = null;
            if (string.Equals(context.Request.Get("suggest"), "true", StringComparison.OrdinalIgnoreCase))
            {
                suggested = GravshipStatus.Suggest(Engine(context.Map, context.Request.Get("engineId"), engines), 5);
            }
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("suggestedDestinations", suggested),
                Dto.Field("gravships", engines.Select(engine => (object)GravshipStatus.Describe(engine, context.Request.Detail)).ToArray()),
                Dto.Field("destination", destination),
                Dto.Field("flight", GravshipStatus.Flight()),
                Dto.Field("pendingLaunch", GravshipFlight.Describe())));
        }
    }
}
