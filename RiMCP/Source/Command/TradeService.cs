using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RiMCP.Bridge;
using RiMCP.Read;
using UnityEngine;
using Verse;

namespace RiMCP.Command
{
    // Trading without the trade window. The window (Dialog_Trade) is a view over the game's trade
    // session: TradeSession holds the trader, the negotiator and a TradeDeal whose tradeables carry
    // the prices, which follow the negotiator's Trade price improvement, the trader and the faction.
    // Here the same session is opened for one call and closed again: reading lists the deal's
    // tradeables, and trading sets their counts as the window's arrows do and accepts the deal with
    // TradeDeal.TryExecute, as the window's Accept button does.
    //
    // Who may trade follows how the game starts a trade: with a trader on the map, the right-click
    // Trade option (FloatMenuOptionProvider_Trade) and its checks; with a ship in orbit, a comms
    // console the negotiator can use (Building_CommsConsole.GetFailureReason) and the ship's own
    // check (TradeShip.CanCommunicateWith). The negotiator's walk to the trader or the console is
    // skipped; it must be able to reach it.
    internal static class TradeService
    {
        public const string Caravan = "caravan";
        public const string Orbital = "orbital";
        public const string SettlementKind = "settlement";


        public static BridgeResponse Trade(BridgeRequest request, RouteMatch route)
        {
            TradeBody body = CommandUtil.ReadBody<TradeBody>(request);
            if (string.IsNullOrWhiteSpace(body.TraderId))
            {
                throw new CommandException(400, "Missing required field 'traderId'.");
            }
            ValidateItems(body.Items);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            bool byCaravan = !string.IsNullOrWhiteSpace(body.CaravanId);
            CommandContext context = CommandUtil.ContextFor(byCaravan ? null : body.MapId);
            if (!byCaravan)
            {
                CommandUtil.RequireMap(context);
            }
            Map map = byCaravan ? null : context.Map;
            bool preview = body.Preview == true;
            RequestKey key = preview ? null : RequestKey.For("trade", requestId, map, body.CaravanId, body.TraderId.Trim(), body.NegotiatorId, string.Join(";", body.Items.Select(item => item.Id.Trim() + "," + item.Count).ToArray()), body.AcceptTraderShortFunds == true, body.Gift == true);
            return CommandReceipts.Once(context, key, () => Run(map, body, preview));
        }

        // Each item needs an id and a count other than zero, and an id once: checked before anything.
        internal static void ValidateItems(TradeItem[] items)
        {
            if (items == null || items.Length == 0)
            {
                throw new CommandException(400, "Missing required field 'items'.");
            }
            if (items.Length > 100)
            {
                throw new CommandException(400, "At most 100 items per trade.");
            }
            HashSet<string> seen = new HashSet<string>();
            foreach (TradeItem item in items)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id))
                {
                    throw new CommandException(400, "Each item needs an id from get_trade.");
                }
                if (!item.Count.HasValue || item.Count.Value == 0)
                {
                    throw new CommandException(400, "Item " + item.Id + " needs a count: positive to buy, negative to sell.");
                }
                if (!seen.Add(item.Id.Trim()))
                {
                    throw new CommandException(400, "Item " + item.Id + " is listed twice.");
                }
            }
        }

        internal static CommandResult Run(Map map, TradeBody body, bool preview)
        {
            RimWorld.Planet.Caravan caravan = string.IsNullOrWhiteSpace(body.CaravanId) ? null : CaravanService.Resolve(body.CaravanId);
            bool gift = body.Gift == true;
            TraderRef trader = ResolveTrader(map, caravan, body.TraderId.Trim(), gift);
            Pawn negotiator = ResolveNegotiator(map, caravan, trader, body.NegotiatorId);
            Faction receiver = trader.Trader.Faction;
            if (gift && (receiver == null || receiver == Faction.OfPlayer))
            {
                throw new CommandException(409, trader.Label + " has no faction to give gifts to.");
            }
            string asked = (gift ? "Give gifts to " : "Trade with ") + trader.Label;
            AgentLog.About(asked, Targets(trader, negotiator));
            AgentLog.Decision();

            CommandResult result = null;
            WithSession(trader, negotiator, gift, deal =>
            {
                List<object> lines = new List<object>();
                List<string> refusals = new List<string>();
                List<string> bought = new List<string>();
                List<string> sold = new List<string>();
                foreach (TradeItem item in body.Items)
                {
                    string id = item.Id.Trim();
                    int count = item.Count.Value;
                    Tradeable tradeable = FindTradeable(deal, id);
                    string reason = tradeable == null ? "No such item in this trade; get_trade lists the ids." : gift && count > 0 ? "A gift only gives: use a negative count." : Refusal(tradeable, count);
                    if (reason == null)
                    {
                        tradeable.AdjustTo(count);
                        (count > 0 ? bought : sold).Add(tradeable.Label + " x" + Math.Abs(count));
                    }
                    else
                    {
                        refusals.Add(id + ": " + reason);
                    }
                    lines.Add(Dto.Obj(
                        Dto.Field("id", id),
                        Dto.Field("label", tradeable == null ? null : tradeable.Label),
                        Dto.Field("count", count),
                        Dto.Field("unitPrice", tradeable == null || reason != null ? (object)null : Round(tradeable.GetPriceFor(count > 0 ? TradeAction.PlayerBuys : TradeAction.PlayerSells))),
                        Dto.Field("total", tradeable == null || reason != null ? (object)null : Round(tradeable.GetPriceFor(count > 0 ? TradeAction.PlayerBuys : TradeAction.PlayerSells) * Math.Abs(count))),
                        Dto.Field("outcome", reason == null ? "accepted" : "rejected"),
                        Dto.Field("reason", reason)));
                }
                deal.UpdateCurrencyCount();
                Dictionary<string, object> data = Dto.Obj(
                    Dto.Field("trader", Describe(trader)),
                    Dto.Field("negotiator", SummaryDto.Pawn(negotiator)),
                    Dto.Field("preview", preview ? (object)true : null),
                    Dto.Field("items", lines.ToArray()),
                    Dto.Field("silver", Silver(deal)));
                string what = Summary(bought, sold);

                string refused = refusals.Count > 0 ? "Not every item can be " + (gift ? "given" : "traded") + ": " + string.Join("; ", refusals.ToArray()) : null;
                string blocked;
                if (gift)
                {
                    data.Remove("silver");
                    data["goodwillChange"] = RimWorld.Planet.FactionGiftUtility.GetGoodwillChange(deal.AllTradeables, receiver);
                    data["goodwill"] = receiver.PlayerGoodwill;
                    // As the trade window's gift mode: a trader on the map must be able to carry it.
                    blocked = refused ?? (sold.Count == 0 ? "Nothing to give." : trader.Thing != null && !RimWorld.Planet.FactionGiftUtility.CheckCanCarryGift(deal.AllTradeables, trader.Trader) ? "The trader cannot carry that much." : null);
                }
                else
                {
                    blocked = refused ?? (bought.Count + sold.Count == 0 ? "Nothing to trade." : Unaffordable(deal, body.AcceptTraderShortFunds == true));
                }
                if (blocked != null || preview)
                {
                    data["outcome"] = blocked == null ? (gift ? "wouldGive" : "wouldTrade") : "rejected";
                    data["reason"] = blocked;
                    if (!preview)
                    {
                        AgentLog.Refused(asked, blocked, Targets(trader, negotiator));
                    }
                    else
                    {
                        AgentLog.NoChange("Priced a trade with " + trader.Label + (what == null ? "" : ": " + what), Targets(trader, negotiator));
                    }
                    result = new CommandResult(false, data);
                    return;
                }

                if (gift)
                {
                    // As the trade window's Offer gifts button: the goods go to the faction for goodwill.
                    RimWorld.Planet.GlobalTargetInfo look = trader.Settlement != null ? new RimWorld.Planet.GlobalTargetInfo(trader.Settlement) : trader.Thing != null ? new RimWorld.Planet.GlobalTargetInfo(trader.Thing) : RimWorld.Planet.GlobalTargetInfo.Invalid;
                    RimWorld.Planet.FactionGiftUtility.GiveGift(deal.AllTradeables, receiver, look);
                    data["goodwillAfter"] = receiver.PlayerGoodwill;
                    data["outcome"] = "applied";
                    AgentLog.Done("Gave " + string.Join(", ", sold.ToArray()) + " to " + receiver.Name, Targets(trader, negotiator));
                    result = new CommandResult(true, data);
                    return;
                }
                bool traded;
                bool accepted = deal.TryExecute(out traded);
                if (accepted && traded)
                {
                    // Closing the window hands over a quest the trader carries, as Dialog_Trade.Close does.
                    Pawn traderPawn = trader.Thing as Pawn;
                    if (traderPawn != null && traderPawn.mindState != null && traderPawn.mindState.hasQuest)
                    {
                        TradeUtility.ReceiveQuestFromTrader(traderPawn, negotiator);
                    }
                    data["outcome"] = "applied";
                    AgentLog.Done("Traded with " + trader.Label + ": " + what, Targets(trader, negotiator));
                    result = new CommandResult(true, data);
                    return;
                }
                data["outcome"] = "rejected";
                data["reason"] = "The game did not accept the trade; the negotiator may be unwilling, as a message in game says.";
                AgentLog.Refused(asked, (string)data["reason"], Targets(trader, negotiator));
                result = new CommandResult(false, data);
            });
            return result;
        }

        // Why the trade window would not let this count be set: the trader will not deal in it, or
        // there are not that many to buy or sell (the window's own over- and underflow reports).
        internal static string Refusal(Tradeable tradeable, int count)
        {
            if (tradeable.IsCurrency || !tradeable.Interactive)
            {
                return "Silver is paid automatically; trade other items.";
            }
            if (!tradeable.TraderWillTrade)
            {
                return "TraderWillNotTrade".Translate().ToString().StripTags();
            }
            AcceptanceReport report = tradeable.CanAdjustTo(count);
            if (!report.Accepted)
            {
                int held = tradeable.CountHeldBy(count > 0 ? Transactor.Trader : Transactor.Colony);
                return string.IsNullOrWhiteSpace(report.Reason)
                    ? (count > 0 ? "The trader has only " : "The colony has only ") + held + " to trade."
                    : report.Reason.StripTags();
            }
            return null;
        }

        // The Accept button's checks before TryExecute: the colony must afford it, and a trader
        // short of silver is accepted only when the player confirms, as the window asks.
        internal static string Unaffordable(TradeDeal deal, bool acceptShortFunds)
        {
            Tradeable currency = deal.CurrencyTradeable;
            if (currency != null && currency.CountPostDealFor(Transactor.Colony) < 0)
            {
                return "MessageColonyCannotAfford".Translate().ToString().StripTags();
            }
            if (!deal.DoesTraderHaveEnoughSilver() && !acceptShortFunds)
            {
                return "ConfirmTraderShortFunds".Translate().ToString().StripTags() + " Give acceptTraderShortFunds to trade anyway.";
            }
            return null;
        }

        internal static object Silver(TradeDeal deal)
        {
            Tradeable currency = deal.CurrencyTradeable;
            if (currency == null)
            {
                return null;
            }
            return Dto.Obj(
                Dto.Field("colony", currency.CountHeldBy(Transactor.Colony)),
                Dto.Field("trader", currency.CountHeldBy(Transactor.Trader)),
                Dto.Field("change", currency.CountToTransfer),
                Dto.Field("colonyAfter", currency.CountPostDealFor(Transactor.Colony)),
                Dto.Field("traderAfter", currency.CountPostDealFor(Transactor.Trader)));
        }

        internal static object Row(Tradeable tradeable)
        {
            int colony = tradeable.CountHeldBy(Transactor.Colony);
            int trader = tradeable.CountHeldBy(Transactor.Trader);
            Thing thing = tradeable.AnyThing;
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(thing)),
                Dto.Field("label", tradeable.Label),
                Dto.Field("defName", tradeable.ThingDef == null ? null : tradeable.ThingDef.defName),
                Dto.Field("stuff", tradeable.StuffDef == null ? null : tradeable.StuffDef.defName),
                Dto.Field("quality", ReadUtil.QualityLabel(thing)),
                Dto.Field("colonyCount", colony),
                Dto.Field("traderCount", trader),
                Dto.Field("buyPrice", trader > 0 && tradeable.TraderWillTrade ? (object)Round(tradeable.GetPriceFor(TradeAction.PlayerBuys)) : null),
                Dto.Field("sellPrice", colony > 0 && tradeable.TraderWillTrade ? (object)Round(tradeable.GetPriceFor(TradeAction.PlayerSells)) : null),
                Dto.Field("traderWillTrade", tradeable.TraderWillTrade ? null : (object)false));
        }

        internal static Tradeable FindTradeable(TradeDeal deal, string id)
        {
            return deal.AllTradeables.FirstOrDefault(tradeable => tradeable.thingsColony.Concat(tradeable.thingsTrader).Any(thing => Lookup.Is(thing, id)));
        }

        // Opens the game's trade session for one call and always closes it again. Refused while the
        // player has a trade open, which uses the same session.
        internal static void WithSession(TraderRef trader, Pawn negotiator, Action<TradeDeal> use)
        {
            WithSession(trader, negotiator, false, use);
        }

        internal static void WithSession(TraderRef trader, Pawn negotiator, bool gift, Action<TradeDeal> use)
        {
            if (TradeSession.Active)
            {
                throw new CommandException(409, "A trade is already open in game; finish or close it first.");
            }
            // As TradeSession.SetupWith, without its on-screen message about what cannot be sold:
            // the reply carries those reasons instead.
            TradeSession.trader = trader.Trader;
            TradeSession.playerNegotiator = negotiator;
            TradeSession.giftMode = gift;
            try
            {
                TradeSession.deal = new TradeDeal();
                use(TradeSession.deal);
            }
            finally
            {
                TradeSession.Close();
            }
        }

        internal static IEnumerable<TraderRef> Traders(Map map, RimWorld.Planet.Caravan caravan)
        {
            if (caravan != null)
            {
                // A caravan trades with the settlements where it stands, as visiting one offers.
                foreach (RimWorld.Planet.Settlement settlement in Find.WorldObjects.Settlements.Where(each => each.Tile == caravan.Tile && each.Faction != Faction.OfPlayer && each.TraderKind != null))
                {
                    yield return new TraderRef { Trader = settlement, Settlement = settlement, Kind = SettlementKind, Id = settlement.GetUniqueLoadID(), Label = settlement.LabelCap };
                }
                yield break;
            }
            foreach (Pawn pawn in map.mapPawns.AllPawnsSpawned.Where(pawn => pawn.TraderKind != null && PawnReadService.Visible(map, pawn)))
            {
                yield return new TraderRef { Trader = pawn, Thing = pawn, Kind = Caravan, Id = pawn.ThingID, Label = pawn.LabelShortCap };
            }
            foreach (TradeShip ship in map.passingShipManager.passingShips.OfType<TradeShip>())
            {
                yield return new TraderRef { Trader = ship, Ship = ship, Kind = Orbital, Id = ship.GetUniqueLoadID(), Label = ship.TraderName };
            }
        }

        internal static TraderRef ResolveTrader(Map map, RimWorld.Planet.Caravan caravan, string id, bool gift = false)
        {
            TraderRef trader = Traders(map, caravan).FirstOrDefault(each => each.Id == id || (each.Thing != null && each.Thing.GetUniqueLoadID() == id));
            if (trader == null)
            {
                throw new CommandException(404, caravan != null
                    ? "No settlement to trade with where this caravan stands; get_trade with caravanId and without traderId lists them."
                    : "No such trader on this map. get_trade without traderId lists them.");
            }
            if (trader.Settlement != null)
            {
                // A hostile settlement takes gifts but does not trade, as its Offer gifts option shows.
                RimWorld.FloatMenuAcceptanceReport report = RimWorld.Planet.CaravanArrivalAction_Trade.CanTradeWith(caravan, trader.Settlement);
                if (gift && !report.Accepted)
                {
                    report = RimWorld.Planet.CaravanArrivalAction_OfferGifts.CanOfferGiftsTo(caravan, trader.Settlement);
                }
                if (!report.Accepted)
                {
                    throw new CommandException(409, string.IsNullOrEmpty(report.FailReason) ? (string.IsNullOrEmpty(report.FailMessage) ? trader.Label + " will not trade with this caravan now." : report.FailMessage.StripTags()) : report.FailReason.StripTags());
                }
            }
            if (trader.Settlement == null && !trader.Trader.CanTradeNow)
            {
                throw new CommandException(409, trader.Label + " cannot trade now.");
            }
            return trader;
        }

        // The given negotiator, checked as the game checks who may trade; without one, the colonist
        // with the best Trade price improvement who passes the same checks.
        internal static Pawn ResolveNegotiator(Map map, RimWorld.Planet.Caravan caravan, TraderRef trader, string negotiatorId)
        {
            if (caravan != null)
            {
                Faction faction = trader.Settlement.Faction;
                if (string.IsNullOrWhiteSpace(negotiatorId))
                {
                    Pawn found = RimWorld.Planet.BestCaravanPawnUtility.FindBestNegotiator(caravan, faction, trader.Settlement.TraderKind);
                    if (found == null)
                    {
                        throw new CommandException(409, "No one in the caravan can trade with " + trader.Label + ".");
                    }
                    return found;
                }
                Pawn member = caravan.PawnsListForReading.FirstOrDefault(pawn => Lookup.Is(pawn, negotiatorId));
                if (member == null || !caravan.IsOwner(member))
                {
                    throw new CommandException(404, "The negotiator must be a colonist in the caravan.");
                }
                AcceptanceReport can = member.Downed || member.InMentalState ? new AcceptanceReport("they cannot act now.") : member.CanTradeWith(faction, trader.Settlement.TraderKind);
                if (!can.Accepted)
                {
                    throw new CommandException(409, member.LabelShortCap + " cannot trade with " + trader.Label + ": " + (string.IsNullOrEmpty(can.Reason) ? "the game refuses." : can.Reason.StripTags()));
                }
                return member;
            }
            if (!string.IsNullOrWhiteSpace(negotiatorId))
            {
                Pawn pawn = PawnReadService.FindPawn(map, negotiatorId.Trim());
                if (pawn == null)
                {
                    throw new CommandException(404, "Negotiator not found.");
                }
                string reason = NegotiatorRefusal(map, trader, pawn);
                if (reason != null)
                {
                    throw new CommandException(409, pawn.LabelShortCap + " cannot trade with " + trader.Label + ": " + reason);
                }
                return pawn;
            }
            Pawn best = map.mapPawns.FreeColonistsSpawned
                .Where(pawn => NegotiatorRefusal(map, trader, pawn) == null)
                .OrderByDescending(pawn => pawn.GetStatValue(StatDefOf.TradePriceImprovement))
                .FirstOrDefault();
            if (best == null)
            {
                throw new CommandException(409, "No colonist can trade with " + trader.Label + " now.");
            }
            return best;
        }

        internal static string NegotiatorRefusal(Map map, TraderRef trader, Pawn pawn)
        {
            if (!pawn.IsColonistPlayerControlled || pawn.Downed || pawn.Dead)
            {
                return "only a free colonist who can act can negotiate.";
            }
            if (trader.Ship != null)
            {
                Building_CommsConsole[] consoles = map.listerBuildings.AllBuildingsColonistOfClass<Building_CommsConsole>().ToArray();
                if (consoles.Length == 0)
                {
                    return "the colony has no comms console.";
                }
                // The console's own right-click menu: one option per ship, or one disabled option
                // saying why the console cannot be used.
                string why = null;
                foreach (Building_CommsConsole console in consoles)
                {
                    List<FloatMenuOption> options = console.GetFloatMenuOptions(pawn).ToList();
                    FloatMenuOption call = options.FirstOrDefault(option => option.Label != null && option.Label.Contains(trader.Ship.GetCallLabel()));
                    if (call != null && !call.Disabled)
                    {
                        return null;
                    }
                    FloatMenuOption shown = call ?? options.FirstOrDefault(option => option.Disabled);
                    why = why ?? (shown == null ? null : shown.Label.StripTags());
                }
                return why ?? "no comms console offers a call to the ship.";
            }
            if (map != Verse.Find.CurrentMap)
            {
                return "the game's Trade option works on the map shown in game; switch to map " + map.uniqueID + " first.";
            }
            return CaravanTradeRefusal(map, (Pawn)trader.Thing, pawn);
        }

        // The right-click Trade option on the trader, gathered as FloatMenuMakerMap gathers it.
        internal static string CaravanTradeRefusal(Map map, Pawn traderPawn, Pawn negotiator)
        {
            FloatMenuOptionProvider provider = new FloatMenuOptionProvider_Trade();
            FloatMenuContext context = new FloatMenuContext(new List<Pawn> { negotiator }, traderPawn.DrawPos, map);
            FloatMenuOptionProvider previous = FloatMenuMakerMap.currentProvider;
            FloatMenuMakerMap.currentProvider = provider;
            try
            {
                if (context.FirstSelectedPawn == null || !provider.Applies(context) || !provider.TargetPawnValid(traderPawn, context))
                {
                    return "the game offers this pawn no Trade option on that trader" + (negotiator.Drafted ? " while drafted" : "") + ".";
                }
                FloatMenuOption option = provider.GetOptionsFor(traderPawn, context).FirstOrDefault();
                if (option == null)
                {
                    return "the game offers no Trade option on that trader.";
                }
                return option.Disabled ? option.Label.StripTags() : null;
            }
            finally
            {
                FloatMenuMakerMap.currentProvider = previous;
            }
        }

        internal static object Describe(TraderRef trader)
        {
            Faction faction = trader.Trader.Faction;
            return Dto.Obj(
                Dto.Field("id", trader.Id),
                Dto.Field("kind", trader.Kind),
                Dto.Field("label", trader.Label),
                Dto.Field("traderKind", trader.Trader.TraderKind == null ? null : ReadUtil.Def(trader.Trader.TraderKind)),
                Dto.Field("faction", SummaryDto.FactionIdentity(faction)),
                Dto.Field("canTradeNow", trader.Trader.CanTradeNow),
                Dto.Field("position", trader.Thing == null ? null : ReadUtil.Cell(trader.Thing.Position)),
                Dto.Field("tile", trader.Settlement == null ? null : ReadUtil.TileId(trader.Settlement.Tile)),
                Dto.Field("ticksUntilDeparture", trader.Ship == null ? (object)null : trader.Ship.ticksUntilDeparture));
        }

        internal static object[] Targets(TraderRef trader, Pawn negotiator)
        {
            return trader.Thing == null ? new object[] { negotiator } : new object[] { trader.Thing, negotiator };
        }

        internal static string Summary(List<string> bought, List<string> sold)
        {
            List<string> parts = new List<string>();
            if (bought.Count > 0)
            {
                parts.Add("bought " + string.Join(", ", bought.ToArray()));
            }
            if (sold.Count > 0)
            {
                parts.Add("sold " + string.Join(", ", sold.ToArray()));
            }
            return parts.Count == 0 ? null : string.Join("; ", parts.ToArray());
        }

        internal static double Round(float price)
        {
            return Math.Round(price, 2);
        }

        internal sealed class TraderRef
        {
            public ITrader Trader;
            public Thing Thing;
            public TradeShip Ship;
            public RimWorld.Planet.Settlement Settlement;
            public string Kind;
            public string Id;
            public string Label;
        }

        [DataContract]
        internal sealed class TradeItem
        {
            [DataMember(Name = "id")]
            public string Id { get; set; }

            [DataMember(Name = "count")]
            public int? Count { get; set; }
        }

        [DataContract]
        internal sealed class TradeBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "traderId")]
            public string TraderId { get; set; }

            [DataMember(Name = "caravanId")]
            public string CaravanId { get; set; }

            [DataMember(Name = "gift")]
            public bool? Gift { get; set; }

            [DataMember(Name = "negotiatorId")]
            public string NegotiatorId { get; set; }

            [DataMember(Name = "items")]
            public TradeItem[] Items { get; set; }

            [DataMember(Name = "preview")]
            public bool? Preview { get; set; }

            [DataMember(Name = "acceptTraderShortFunds")]
            public bool? AcceptTraderShortFunds { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }
}
