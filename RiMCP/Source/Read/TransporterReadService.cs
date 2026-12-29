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
using static RiMCP.Command.TransporterService;

namespace RiMCP.Read
{
    // The read half of TransporterService: the reply of GetTransporters.
    internal static class TransporterReadService
    {
        public static BridgeResponse GetTransporters(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            Map map = context.Map;
            string podId = context.Request.Get("podId");
            if (string.IsNullOrWhiteSpace(podId))
            {
                Page<CompTransporter> page = new Page<CompTransporter>(Pods(map), context.Request);
                return ReadEnvelope.Ok(context, Dto.Obj(Dto.Field("pods", page.Items.Select(pod => Describe(pod, map)).ToArray())), page.Truncated, page.NextCursor);
            }
            CompTransporter found = Resolve(map, podId);
            Dictionary<string, object> data = Describe(found, map);
            data["group"] = Group(found, map).Select(pod => (object)ReadUtil.ThingId(pod.parent)).ToArray();
            data["contents"] = found.innerContainer.Select(thing => (object)Dto.Obj(Dto.Field("id", ReadUtil.ThingId(thing)), Dto.Field("label", thing.LabelCap), Dto.Field("count", thing.stackCount))).ToArray();
            data["leftToLoad"] = found.leftToLoad == null ? new object[0] : found.leftToLoad.Where(row => row.HasAnyThing && row.CountToTransfer > 0)
                .Select(row => (object)Dto.Obj(Dto.Field("label", row.Label.StripTags()), Dto.Field("count", row.CountToTransfer))).ToArray();
            string tileText = context.Request.Get("tile");
            if (!string.IsNullOrWhiteSpace(tileText) && found.Launchable != null)
            {
                PlanetTile tile = CaravanService.ParseTile(tileText);
                CompLaunchable launchable = found.Launchable;
                int distance = Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile, true, int.MaxValue, true);
                List<CompTransporter> group = Group(found, map);
                data["at"] = Dto.Obj(
                    Dto.Field("tile", ReadUtil.TileId(tile)),
                    Dto.Field("refused", TargetRefusal(tile)),
                    Dto.Field("distance", distance),
                    Dto.Field("maxDistance", MaxDistance(launchable, tile)),
                    Dto.Field("options", CompLaunchable.GetOptionsForTile(tile, group.Cast<IThingHolder>(), launchable.TryLaunch)
                        .Select(option => (object)Dto.Obj(Dto.Field("option", option.Label.StripTags()), Dto.Field("disabled", option.Disabled ? (object)true : null))).ToArray()));
            }
            return ReadEnvelope.Ok(context, data);
        }
    }
}
