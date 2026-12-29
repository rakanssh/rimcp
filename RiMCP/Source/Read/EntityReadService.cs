using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.EntityService;

namespace RiMCP.Read
{
    // The read half of EntityService: the reply of GetEntities.
    internal static class EntityReadService
    {
        public static BridgeResponse GetEntities(BridgeRequest request, RouteMatch route)
        {
            ReadContext context = ReadContext.FromMap(request);
            if (!ModsConfig.AnomalyActive || Find.EntityCodex == null)
            {
                return ReadEnvelope.Ok(context, Dto.Obj(Dto.Field("active", false)));
            }
            Map map = context.Map;
            bool codex = context.Request.Detail != ReadDetail.Summary || context.Request.Wants("codex");
            // Held and capturable entities page together, held first.
            Page<KeyValuePair<Pawn, Building_HoldingPlatform>> page = new Page<KeyValuePair<Pawn, Building_HoldingPlatform>>(
                Platforms(map).Where(platform => platform.HeldPawn != null).Select(platform => new KeyValuePair<Pawn, Building_HoldingPlatform>(platform.HeldPawn, platform))
                    .Concat(map.mapPawns.AllPawnsSpawned.Where(pawn => Target(pawn) != null && Target(pawn).CanBeCaptured && !pawn.Position.Fogged(map)).Select(pawn => new KeyValuePair<Pawn, Building_HoldingPlatform>(pawn, null))),
                context.Request);
            return ReadEnvelope.Ok(context, Dto.Obj(
                Dto.Field("active", true),
                Dto.Field("monolithLevel", Find.Anomaly == null ? null : (object)Find.Anomaly.Level),
                Dto.Field("held", page.Items.Where(pair => pair.Value != null).Select(pair => Describe(pair.Key, pair.Value)).ToArray()),
                Dto.Field("capturable", page.Items.Where(pair => pair.Value == null).Select(pair => Describe(pair.Key, null)).ToArray()),
                Dto.Field("platforms", Platforms(map).Select(platform => (object)Dto.Obj(
                    Dto.Field("id", ReadUtil.ThingId(platform)),
                    Dto.Field("label", platform.LabelShortCap.StripTags()),
                    Dto.Field("containmentStrength", Holder(platform) == null ? null : (object)Math.Round(Holder(platform).ContainmentStrength, 1)),
                    Dto.Field("held", platform.HeldPawn == null ? null : ReadUtil.ThingId(platform.HeldPawn)))).ToArray()),
                Dto.Field("codex", DefDatabase<EntityCategoryDef>.AllDefsListForReading.OrderBy(category => category.listOrder).Select(category => (object)Dto.Obj(
                    Dto.Field("category", category.LabelCap.ToString()),
                    Dto.Field("discovered", Find.EntityCodex.DiscoveredCount(category)),
                    Dto.Field("entries", !codex ? null : DefDatabase<EntityCodexEntryDef>.AllDefsListForReading.Where(entry => entry.category == category && entry.Visible).OrderBy(entry => entry.orderInCategory)
                        .Select(entry => (object)(entry.Discovered
                            ? Dto.Obj(
                                Dto.Field("defName", entry.defName),
                                Dto.Field("label", entry.LabelCap.ToString()),
                                Dto.Field("description", entry.Description.StripTags()),
                                Dto.Field("researchUnlocks", entry.discoveredResearchProjects == null || entry.discoveredResearchProjects.Count == 0 ? null : entry.discoveredResearchProjects.Select(project => (object)project.LabelCap.ToString()).ToArray()))
                            : Dto.Obj(Dto.Field("defName", entry.defName), Dto.Field("label", null), Dto.Field("discovered", false)))).ToArray()))).ToArray())),
                page.Truncated,
                page.NextCursor);
        }
    }
}
