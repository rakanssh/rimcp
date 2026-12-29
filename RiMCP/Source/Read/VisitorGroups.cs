using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;
using Verse.AI.Group;

namespace RiMCP.Read
{
    // Groups of non-hostile visitors on a map, by the lord that leads them: why they came (the
    // LordJob), their faction's relation and goodwill, whether they carry goods to trade (a member
    // with Pawn_TraderTracker.traderKind), and whether they are leaving (an exit lord toil).
    internal static class VisitorGroups
    {
        public static object[] Of(Map map)
        {
            if (map == null || map.lordManager == null)
            {
                return null;
            }
            List<object> groups = new List<object>();
            foreach (Lord lord in map.lordManager.lords)
            {
                if (lord.faction == null || lord.faction == Faction.OfPlayer || lord.faction.HostileTo(Faction.OfPlayer))
                {
                    continue;
                }
                List<Pawn> members = lord.ownedPawns.Where(pawn => pawn.Spawned && !pawn.Position.Fogged(map)).ToList();
                if (members.Count == 0 || !members.Any(pawn => pawn.RaceProps.Humanlike))
                {
                    continue;
                }
                List<Pawn> traders = members.Where(pawn => pawn.trader != null && pawn.trader.traderKind != null).ToList();
                string toil = lord.CurLordToil == null ? null : lord.CurLordToil.GetType().Name;
                groups.Add(Dto.Obj(
                    Dto.Field("faction", Dto.Obj(
                        Dto.Field("name", lord.faction.Name),
                        Dto.Field("relation", lord.faction.PlayerRelationKind.ToString()),
                        Dto.Field("goodwill", lord.faction.PlayerGoodwill))),
                    Dto.Field("purpose", Purpose(lord.LordJob)),
                    Dto.Field("lordJob", lord.LordJob == null ? null : lord.LordJob.GetType().Name),
                    Dto.Field("leaving", toil != null && toil.Contains("Exit") ? (object)true : null),
                    Dto.Field("people", members.Count(pawn => pawn.RaceProps.Humanlike)),
                    Dto.Field("animals", members.Count(pawn => pawn.RaceProps.Animal) is int animals && animals > 0 ? (object)animals : null),
                    Dto.Field("members", members.Where(pawn => pawn.RaceProps.Humanlike).Take(8).Select(pawn => (object)SummaryDto.Pawn(pawn)).ToArray()),
                    Dto.Field("tradeGoods", traders.Count > 0),
                    Dto.Field("traders", traders.Count == 0 ? null : traders.Select(trader =>
                    {
                        List<Thing> goods = trader.trader.Goods.ToList();
                        return (object)Dto.Obj(
                            Dto.Field("pawn", SummaryDto.Pawn(trader)),
                            Dto.Field("traderKind", trader.trader.traderKind.label),
                            Dto.Field("canTradeNow", trader.trader.CanTradeNow),
                            Dto.Field("goodsStacks", goods.Count),
                            Dto.Field("goodsValue", (int)goods.Sum(thing => thing.MarketValue * thing.stackCount)));
                    }).ToArray())));
            }
            return groups.ToArray();
        }

        private static string Purpose(LordJob job)
        {
            if (job is LordJob_TradeWithColony)
            {
                return "trading: a trade caravan; trade with get_trade and trade";
            }
            if (job is LordJob_VisitColony)
            {
                return "visiting: guests who stay a while, then leave";
            }
            if (job is LordJob_DefendAttackedTraderCaravan)
            {
                return "defending their caravan, which was attacked";
            }
            if (job is LordJob_ExitOnShuttle)
            {
                return "leaving by shuttle";
            }
            if (job is LordJob_TravelAndExit || job is LordJob_Travel)
            {
                return "passing through";
            }
            if (job is LordJob_ExitMapBest || job is LordJob_ExitMapNear)
            {
                return "leaving the map";
            }
            if (job is LordJob_WaitForDurationThenExit)
            {
                return "waiting, then leaving";
            }
            return job == null ? "unknown" : job.GetType().Name;
        }
    }
}
