using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using RiMCP.Util;
using UnityEngine;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.CaravanService;

namespace RiMCP.Read
{
    // The read half of CaravanService: the reply of GetCaravans.
    internal static class CaravanReadService
    {
        public static BridgeResponse GetCaravans(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.From(request);
            RequireWorld();
            string caravanId = context.Request.Get("caravanId");
            if (string.IsNullOrWhiteSpace(caravanId))
            {
                Page<Caravan> page = new Page<Caravan>(PlayerCaravans(), context.Request);
                return ReadEnvelope.Ok(context, Dto.Obj(Dto.Field("caravans", page.Items.Select(caravan => Summary(caravan)).ToArray())), page.Truncated, page.NextCursor);
            }
            Caravan found = Resolve(caravanId);
            Dictionary<string, object> data = Details(found);
            string tileText = context.Request.Get("tile");
            if (!string.IsNullOrWhiteSpace(tileText))
            {
                PlanetTile tile = ParseTile(tileText);
                data["at"] = TileOptions(found, tile);
            }
            return ReadEnvelope.Ok(context, data);
        }
    }
}
