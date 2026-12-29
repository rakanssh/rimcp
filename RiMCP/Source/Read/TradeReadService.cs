using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using UnityEngine;
using Verse;
using RiMCP.Command;
using static RiMCP.Command.TradeService;

namespace RiMCP.Read
{
    // The read half of TradeService: the reply of GetTrade.
    internal static class TradeReadService
    {
        public static BridgeResponse GetTrade(BridgeRequest request, RouteMatch route)
        {
            string caravanId = ReadContext.From(request).Request.Get("caravanId");
            RimWorld.Planet.Caravan caravan = string.IsNullOrWhiteSpace(caravanId) ? null : CaravanService.Resolve(caravanId);
            ReadContext context = caravan == null ? ReadContext.FromMap(request) : ReadContext.From(request);
            Map map = context.Map;
            string traderId = context.Request.Get("traderId");
            if (string.IsNullOrWhiteSpace(traderId))
            {
                return ReadEnvelope.Ok(context, Dto.Obj(Dto.Field("traders", Traders(map, caravan).Select(Describe).ToArray())));
            }
            string side = (context.Request.Get("side") ?? "all").Trim().ToLowerInvariant();
            if (side != "all" && side != "trader" && side != "colony")
            {
                throw new BridgeException(400, "Field 'side' must be all, trader, or colony.");
            }
            TraderRef trader = ResolveTrader(map, caravan, traderId.Trim());
            Pawn negotiator = ResolveNegotiator(map, caravan, trader, context.Request.Get("negotiatorId"));

            Dictionary<string, object> data = null;
            bool truncated = false;
            int? next = null;
            WithSession(trader, negotiator, deal =>
            {
                IEnumerable<Tradeable> rows = deal.AllTradeables.Where(tradeable => !tradeable.IsCurrency)
                    .Where(tradeable => side == "all" || (side == "trader" ? tradeable.CountHeldBy(Transactor.Trader) > 0 : tradeable.CountHeldBy(Transactor.Colony) > 0))
                    .OrderBy(tradeable => tradeable.ThingDef == null ? "" : tradeable.ThingDef.label, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(tradeable => tradeable.Label, StringComparer.OrdinalIgnoreCase);
                Page<Tradeable> page = new Page<Tradeable>(rows, context.Request);
                truncated = page.Truncated;
                next = page.NextCursor;
                data = Dto.Obj(
                    Dto.Field("trader", Describe(trader)),
                    Dto.Field("negotiator", SummaryDto.Pawn(negotiator)),
                    Dto.Field("silver", Silver(deal)),
                    Dto.Field("cannotSell", deal.cannotSellReasons.Count == 0 ? null : deal.cannotSellReasons.Select(reason => reason.StripTags()).ToArray()),
                    Dto.Field("items", page.Items.Select(Row).ToArray()));
            });
            return ReadEnvelope.Ok(context, data, truncated, next);
        }
    }
}
