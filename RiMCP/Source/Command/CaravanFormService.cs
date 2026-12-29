using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Forming a caravan as the Form caravan window does, without showing it: the window's own model
    // (never opened) lists who and what can go, checks the choice with the window's own rules, and
    // sends it, so pawns gather the items and leave by the map edge toward the destination. On a
    // map the colony is leaving (a finished site or camp), the same window reforms the caravan at once.
    // The windows' rows and checks live in private members, so they are reached by reflection; a game
    // version without them fails with a clear error rather than guessing.
    internal static class CaravanFormService
    {
        public static BridgeResponse FormCaravan(BridgeRequest request, RouteMatch route)
        {
            FormBody body = CommandUtil.ReadBody<FormBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            PlanetTile? destination = string.IsNullOrWhiteSpace(body.DestinationTile) ? (PlanetTile?)null : CaravanService.ParseTile(body.DestinationTile);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireMap(context);
            bool preview = body.Preview == true;
            RequestKey key = preview ? null : RequestKey.For("form_caravan", requestId, context.Map, body.DestinationTile, body.AutoSupplies, body.Pawns == null ? null : string.Join(",", body.Pawns), body.Items == null ? null : string.Join(",", body.Items.Select(item => item.ThingId + "/" + item.DefName + "/" + item.Count).ToArray()));
            return CommandReceipts.Once(context, key, () => Run(context.Map, body, destination, preview));
        }

        private static CommandResult Run(Map map, FormBody body, PlanetTile? destination, bool preview)
        {
            bool reform = Reforming(map);
            string asked = (reform ? "Reform a caravan on " : "Form a caravan from ") + map.Parent.LabelCap + (destination.HasValue ? " to tile " + destination.Value : "");
            if (!preview)
            {
                AgentLog.About(asked);
            }
            Dictionary<string, object> data = Dto.Obj(Dto.Field("mode", reform ? "reform" : "form"));
            string refusal = Refusal(map, reform, destination);
            if (refusal != null)
            {
                if (!preview)
                {
                    AgentLog.Refused(asked, refusal);
                }
                data["outcome"] = "rejected";
                data["reason"] = refusal;
                return new CommandResult(false, data);
            }

            Dialog_FormCaravan dialog = new Dialog_FormCaravan(map, reform, null, false);
            CaravanTransfer.SetField(dialog, "autoSelectTravelSupplies", body.AutoSupplies == true);
            CaravanTransfer.Call(dialog, "CalculateAndRecacheTransferables");
            if (destination.HasValue)
            {
                // As choosing the route on the world map does: the exit tile toward it, and supplies
                // chosen for the trip when autoSupplies is on.
                dialog.Notify_ChoseRoute(destination.Value);
            }
            List<TransferableOneWay> rows = CaravanTransfer.Get<List<TransferableOneWay>>(dialog, "transferables");
            CaravanTransfer.Choose(rows, body.Pawns, body.Items);
            CaravanTransfer.Call(dialog, "Notify_TransferablesChanged");
            data["chosen"] = CaravanTransfer.Chosen(rows);
            data["estimate"] = Estimate(dialog, destination.HasValue);

            List<Pawn> pawns = TransferableUtility.GetPawnsFromTransferables(rows);
            if (preview)
            {
                string problem;
                bool fine = GameMessages.Capture(() => (bool)CaravanTransfer.Call(dialog, "CheckForErrors", pawns), true, out problem);
                data["problem"] = fine ? null : problem ?? "The game refuses this caravan.";
                data["pawns"] = CaravanTransfer.Rows(rows, true);
                data["items"] = CaravanTransfer.Rows(rows, false);
                data["outcome"] = "preview";
                return new CommandResult(false, data);
            }

            string message = null;
            Press.Execute(data, GameActions.Of(new[] { typeof(Dialog_FormCaravan) }), "form_caravan", reform ? "Reform caravan" : "Form caravan", null, map, LocalTargetInfo.Invalid, () =>
            {
                GameMessages.Capture(() => CaravanTransfer.Call(dialog, "TrySend"), false, out message);
            });
            if (data.ContainsKey("dialogs"))
            {
                AgentLog.Partly(asked, "the game asks to confirm first");
                data["outcome"] = "awaitingInput";
                return new CommandResult(false, data);
            }
            Caravan made = pawns.Select(pawn => pawn.GetCaravan()).FirstOrDefault(each => each != null);
            if (reform && made != null)
            {
                AgentLog.Done("Reformed the caravan " + made.Label);
                data["caravan"] = Dto.Obj(Dto.Field("id", made.ID), Dto.Field("name", made.Label), Dto.Field("tile", ReadUtil.TileId(made.Tile)));
                data["outcome"] = "applied";
                return new CommandResult(true, data);
            }
            if (!reform && pawns.Any(CaravanFormingUtility.IsFormingCaravan))
            {
                AgentLog.Done(asked + ": " + pawns.Count + " pawns are gathering the items");
                data["forming"] = true;
                data["outcome"] = "applied";
                return new CommandResult(true, data);
            }
            string why = message ?? "The game did not form the caravan.";
            AgentLog.Refused(asked, why);
            data["outcome"] = "rejected";
            data["reason"] = why;
            return new CommandResult(false, data);
        }

        private static bool Reforming(Map map)
        {
            FormCaravanComp comp = map.Parent == null ? null : map.Parent.GetComponent<FormCaravanComp>();
            return comp != null && comp.Reform;
        }

        // The conditions under which the game shows the Form or Reform caravan button.
        internal static string Refusal(Map map, bool reform, PlanetTile? destination)
        {
            FormCaravanComp comp = map.Parent == null ? null : map.Parent.GetComponent<FormCaravanComp>();
            if (reform)
            {
                if (!comp.CanFormOrReformCaravanNow)
                {
                    return "The caravan cannot reform now: colonists are in danger or out of control.";
                }
                if (GenHostility.AnyHostileActiveThreatToPlayer(map, true))
                {
                    return "CommandReformCaravanFailHostilePawns".Translate().ToString().StripTags();
                }
            }
            else if (!map.IsPlayerHome && (comp == null || !comp.CanFormOrReformCaravanNow))
            {
                return "A caravan cannot be formed on this map now.";
            }
            if (destination.HasValue)
            {
                PlanetTile tile = destination.Value;
                if (!tile.Valid || tile.Layer == null || tile.tileId < 0 || tile.tileId >= tile.Layer.TilesCount)
                {
                    return "No such destination tile.";
                }
                if (tile.Layer != map.Tile.Layer)
                {
                    return "The destination is on another layer of the world.";
                }
                if (Find.World.Impassable(tile) || !Find.WorldReachability.CanReach(map.Tile, tile))
                {
                    return "The caravan cannot reach that tile.";
                }
            }
            return null;
        }

        private static object Estimate(Dialog_FormCaravan dialog, bool routed)
        {
            (float days, float tillRot) food = CaravanTransfer.Get<(float, float)>(dialog, "DaysWorthOfFood");
            int ticks = routed ? CaravanTransfer.Get<int>(dialog, "TicksToArrive") : 0;
            return Dto.Obj(
                Dto.Field("mass", Math.Round(dialog.MassUsage, 1)),
                Dto.Field("massCapacity", Math.Round(dialog.MassCapacity, 1)),
                Dto.Field("daysOfFood", food.days >= 600f ? null : (object)Math.Round(food.days, 1)),
                Dto.Field("foodRotsInDays", food.tillRot >= 600f ? null : (object)Math.Round(food.tillRot, 1)),
                Dto.Field("travelDays", routed ? (object)Math.Round(ticks / 60000.0, 1) : null));
        }

        [DataContract]
        internal sealed class FormBody
        {
            [DataMember(Name = "mapId")]
            public string MapId { get; set; }

            [DataMember(Name = "pawns")]
            public string[] Pawns { get; set; }

            [DataMember(Name = "items")]
            public TransferItem[] Items { get; set; }

            [DataMember(Name = "destinationTile")]
            public string DestinationTile { get; set; }

            [DataMember(Name = "autoSupplies")]
            public bool? AutoSupplies { get; set; }

            [DataMember(Name = "preview")]
            public bool? Preview { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }
}
