using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using RiMCP.Read;
using RiMCP.Util;
using UnityEngine;
using Verse;

namespace RiMCP.Command
{
    // The colony's caravans on the world map, as the player selects and orders them there:
    // right-clicking a tile sends the caravan, with what the world objects on it offer (visit,
    // trade, attack, enter, ...; FloatMenuMakerWorld.ChoicesAtFor), and the caravan's buttons
    // (Caravan.GetGizmos, with those of the world objects where it stands) settle, camp, pause,
    // or merge it.
    internal static class CaravanService
    {

        public static BridgeResponse OrderCaravan(BridgeRequest request, RouteMatch route)
        {
            CaravanBody body = CommandUtil.ReadBody<CaravanBody>(request);
            string order = Validate(body);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            RequireWorld();
            RequestKey key = body.Preview == true ? null : RequestKey.For("order_caravan", requestId, null, route["caravanId"], order, body.Tile, body.Option, body.Gizmo, body.Revision, body.On,
                body.Pawns == null ? null : string.Join(",", body.Pawns), body.Items == null ? null : string.Join(",", body.Items.Select(item => item.ThingId + "/" + item.DefName + "/" + item.Count).ToArray()));
            return CommandReceipts.Once(CommandUtil.ContextFor(null), key, () => Run(route["caravanId"], order, body));
        }

        // The fields each order takes, checked before anything runs.
        internal static string Validate(CaravanBody body)
        {
            string order = (body.Order ?? "").Trim().ToLowerInvariant();
            bool tile = !string.IsNullOrWhiteSpace(body.Tile);
            bool option = !string.IsNullOrWhiteSpace(body.Option);
            bool gizmo = !string.IsNullOrWhiteSpace(body.Gizmo);
            bool split = body.Pawns != null || body.Items != null;
            if (order != "split" && (split || body.Preview == true))
            {
                throw new CommandException(400, "pawns, items and preview are for order=split.");
            }
            switch (order)
            {
                case "split":
                    if (body.Pawns == null || body.Pawns.Length == 0 || tile || option || gizmo)
                    {
                        throw new CommandException(400, "order=split needs pawns (those who leave in the new caravan), and optionally items and preview.");
                    }
                    return order;
                case "move":
                    if (!tile || gizmo)
                    {
                        throw new CommandException(400, "order=move needs tile (and optionally option from list_caravans with tile), not gizmo.");
                    }
                    ParseTile(body.Tile);
                    return order;
                case "stop":
                    if (tile || option || gizmo)
                    {
                        throw new CommandException(400, "order=stop takes no other fields.");
                    }
                    return order;
                case "button":
                    if (!gizmo || string.IsNullOrWhiteSpace(body.Revision) || tile || option)
                    {
                        throw new CommandException(400, "order=button needs gizmo and revision from list_caravans with caravanId.");
                    }
                    return order;
                default:
                    throw new CommandException(400, "Field 'order' must be move, stop, split, or button.");
            }
        }

        internal static CommandResult Run(string caravanId, string order, CaravanBody body)
        {
            Caravan caravan = Resolve(caravanId);
            switch (order)
            {
                case "move":
                    return Move(caravan, ParseTile(body.Tile), body.Option);
                case "stop":
                    return Stop(caravan);
                case "split":
                    return Split(caravan, body);
                default:
                    return Button(caravan, body);
            }
        }

        // Right-clicking a tile: with an option, the one a world object there offers; without, the
        // plain walk the caravan makes to an empty tile.
        internal static CommandResult Move(Caravan caravan, PlanetTile tile, string optionLabel)
        {
            string name = caravan.Label;
            string asked = "Send the caravan " + name + " to tile " + tile;
            AgentLog.About(asked);
            Dictionary<string, object> data = Dto.Obj(Dto.Field("caravan", Summary(caravan)));
            string refusal = MoveRefusal(caravan, tile);
            if (refusal != null)
            {
                AgentLog.Refused(asked, refusal);
                return Rejected(data, refusal);
            }
            if (!string.IsNullOrWhiteSpace(optionLabel))
            {
                List<FloatMenuOption> options = FloatMenuMakerWorld.ChoicesAtFor(tile, caravan);
                FloatMenuOption chosen = options.FirstOrDefault(option => string.Equals(option.Label.StripTags(), optionLabel.Trim(), StringComparison.OrdinalIgnoreCase));
                if (chosen == null)
                {
                    throw new CommandException(409, "No option '" + optionLabel.Trim() + "' at tile " + tile + "; list_caravans with caravanId and tile lists them.");
                }
                ActionOrigin origin = GameActions.ForWorldOption(chosen);
                if (origin.Unsupported != null)
                {
                    throw new CommandException(409, "'" + chosen.Label.StripTags() + "' is not supported: " + origin.Unsupported);
                }
                if (chosen.Disabled || chosen.action == null)
                {
                    string why = chosen.Label.StripTags();
                    AgentLog.Refused(asked, why);
                    return Rejected(data, why);
                }
                Press.Execute(data, origin, "order_caravan", chosen.Label.StripTags(), null, null, LocalTargetInfo.Invalid, () => chosen.action());
                data["caravan"] = Summary(caravan);
                if (Cancelled(data))
                {
                    AgentLog.Refused(asked, chosen.Label.StripTags() + " asked for a world-map target");
                    return Rejected(data, "'" + chosen.Label.StripTags() + "' asked for a target on the world map; it was cancelled, as Escape does.");
                }
                Press.Report(data, "Sent the caravan " + name + " to " + chosen.Label.StripTags());
                data["outcome"] = "applied";
                return new CommandResult(true, data);
            }
            if (caravan.pather.Moving && caravan.pather.Destination == tile && caravan.pather.ArrivalAction == null)
            {
                AgentLog.NoChange("The caravan " + name + " was already going to tile " + tile);
                data["outcome"] = "alreadySatisfied";
                return new CommandResult(false, data);
            }
            caravan.pather.StartPath(tile, null, true, true);
            data["caravan"] = Summary(caravan);
            AgentLog.Done("Sent the caravan " + name + " to tile " + tile);
            data["outcome"] = "applied";
            return new CommandResult(true, data);
        }

        internal static string MoveRefusal(Caravan caravan, PlanetTile tile)
        {
            if (!tile.Valid || tile.Layer == null || tile.tileId < 0 || tile.tileId >= tile.Layer.TilesCount)
            {
                return "No such tile.";
            }
            if (tile.Layer != caravan.Tile.Layer)
            {
                return "The tile is on another layer of the world than the caravan.";
            }
            if (Find.World.Impassable(tile))
            {
                return "The tile is impassable.";
            }
            if (!Find.WorldReachability.CanReach(caravan, tile))
            {
                return "The caravan cannot reach that tile.";
            }
            if (caravan.CantMove)
            {
                return caravan.ImmobilizedByMass ? "The caravan carries too much to move." : "The caravan cannot move now.";
            }
            return null;
        }

        internal static CommandResult Stop(Caravan caravan)
        {
            string name = caravan.Label;
            AgentLog.About("Stop the caravan " + name);
            Dictionary<string, object> data = Dto.Obj(Dto.Field("caravan", Summary(caravan)));
            if (!caravan.pather.Moving)
            {
                AgentLog.NoChange("The caravan " + name + " was not moving");
                data["outcome"] = "alreadySatisfied";
                return new CommandResult(false, data);
            }
            caravan.pather.StopDead();
            data["caravan"] = Summary(caravan);
            AgentLog.Done("Stopped the caravan " + name);
            data["outcome"] = "applied";
            return new CommandResult(true, data);
        }

        // As the Split caravan window does, without showing it: the window's own model (never opened)
        // takes the chosen pawns and items into a new caravan on the same tile, with its own checks.
        internal static CommandResult Split(Caravan caravan, CaravanBody body)
        {
            bool preview = body.Preview == true;
            string asked = "Split the caravan " + caravan.Label;
            if (!preview)
            {
                AgentLog.About(asked);
            }
            Dialog_SplitCaravan dialog = new Dialog_SplitCaravan(caravan);
            CaravanTransfer.Call(dialog, "CalculateAndRecacheTransferables");
            List<TransferableOneWay> rows = CaravanTransfer.Get<List<TransferableOneWay>>(dialog, "transferables");
            CaravanTransfer.Choose(rows, body.Pawns, body.Items);
            CaravanTransfer.Call(dialog, "CountToTransferChanged");
            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("caravan", Summary(caravan)),
                Dto.Field("moving", CaravanTransfer.Chosen(rows)),
                Dto.Field("estimate", Dto.Obj(
                    Dto.Field("staying", Side(dialog, "Source")),
                    Dto.Field("leaving", Side(dialog, "Dest")))));
            List<Pawn> pawns = TransferableUtility.GetPawnsFromTransferables(rows);
            if (preview)
            {
                string problem;
                bool fine = GameMessages.Capture(() => (bool)CaravanTransfer.Call(dialog, "CheckForErrors", pawns), true, out problem);
                data["problem"] = fine ? null : problem ?? "The game refuses this split.";
                data["pawns"] = CaravanTransfer.Rows(rows, true);
                data["items"] = CaravanTransfer.Rows(rows, false);
                data["outcome"] = "preview";
                return new CommandResult(false, data);
            }
            string message;
            bool split = GameMessages.Capture(() => (bool)CaravanTransfer.Call(dialog, "TrySplitCaravan"), false, out message);
            Caravan made = split ? pawns.Select(pawn => pawn.GetCaravan()).FirstOrDefault(each => each != null && each != caravan) : null;
            if (made == null)
            {
                string why = message ?? "The game did not split the caravan.";
                AgentLog.Refused(asked, why);
                return Rejected(data, why);
            }
            AgentLog.Done("Split " + pawns.Count + " pawns off the caravan " + caravan.Label + " into " + made.Label);
            data["caravan"] = caravan.Destroyed ? null : Summary(caravan);
            data["newCaravan"] = Summary(made);
            data["outcome"] = "applied";
            return new CommandResult(true, data);
        }

        internal static object Side(Dialog_SplitCaravan dialog, string side)
        {
            (float days, float tillRot) food = CaravanTransfer.Get<(float, float)>(dialog, side + "DaysWorthOfFood");
            return Dto.Obj(
                Dto.Field("mass", Math.Round(CaravanTransfer.Get<float>(dialog, side + "MassUsage"), 1)),
                Dto.Field("massCapacity", Math.Round(CaravanTransfer.Get<float>(dialog, side + "MassCapacity"), 1)),
                Dto.Field("daysOfFood", food.days >= 600f ? null : (object)Math.Round(food.days, 1)));
        }

        internal static CommandResult Button(Caravan caravan, CaravanBody body)
        {
            List<GizmoEntry> gizmos = Buttons(caravan);
            if (Revision(caravan, gizmos) != body.Revision.Trim())
            {
                throw new CommandException(409, "The caravan's buttons changed since they were read; read them again with list_caravans.");
            }
            GizmoEntry entry = gizmos.FirstOrDefault(each => each.Id == body.Gizmo.Trim());
            if (entry == null)
            {
                throw new CommandException(400, "No button '" + body.Gizmo.Trim() + "'.");
            }
            string label = entry.Command.LabelCap.StripTags();
            string pressed = "The caravan " + caravan.Label + ": " + label;
            AgentLog.About(pressed);
            if (entry.Command.Disabled)
            {
                throw new CommandException(409, "'" + label + "' is unavailable" + (string.IsNullOrEmpty(entry.Command.disabledReason) ? "." : ": " + entry.Command.disabledReason.StripTags()));
            }
            if (entry.Origin.Unsupported != null)
            {
                throw new CommandException(409, "'" + label + "' is not supported: " + entry.Origin.Unsupported);
            }
            Command_Toggle toggle = entry.Command as Command_Toggle;
            if (toggle != null && !body.On.HasValue)
            {
                throw new CommandException(400, "'" + label + "' is a toggle; give on: true or false.");
            }
            Dictionary<string, object> data = Dto.Obj(Dto.Field("caravan", Summary(caravan)), Dto.Field("gizmo", label));
            bool changed = true;
            Action press;
            if (toggle != null)
            {
                press = () =>
                {
                    changed = toggle.isActive() != body.On.Value;
                    if (changed)
                    {
                        toggle.toggleAction();
                    }
                };
            }
            else
            {
                press = () => entry.Command.ProcessInput(new Event());
            }
            Press.Execute(data, entry.Origin, "order_caravan", label, null, null, LocalTargetInfo.Invalid, press);
            if (Cancelled(data))
            {
                AgentLog.Refused(pressed, "it asked for a world-map target");
                return Rejected(data, "'" + label + "' asks for a target on the world map, which this tool cannot give; it was cancelled, as Escape does. Send the caravan with order=move instead.");
            }
            if (changed)
            {
                Press.Report(data, pressed + (toggle != null ? (body.On.Value ? " on" : " off") : ""));
            }
            else
            {
                AgentLog.NoChange(pressed + ": already so");
            }
            data["outcome"] = changed ? "applied" : "alreadySatisfied";
            if (!caravan.Destroyed)
            {
                data["caravan"] = Summary(caravan);
            }
            return new CommandResult(changed, data);
        }

        internal static bool Cancelled(Dictionary<string, object> data)
        {
            object value;
            Dictionary<string, object> targeting = data.TryGetValue("targeting", out value) ? value as Dictionary<string, object> : null;
            return targeting != null && (targeting["targeting"] as string) == "cancelled";
        }

        internal static CommandResult Rejected(Dictionary<string, object> data, string reason)
        {
            data["outcome"] = "rejected";
            data["reason"] = reason;
            return new CommandResult(false, data);
        }

        // The caravan's own buttons and those the world objects where it stands give it, as the
        // world map shows them with the caravan selected. Development buttons are left out.
        internal static List<GizmoEntry> Buttons(Caravan caravan)
        {
            List<GizmoEntry> gizmos = new List<GizmoEntry>();
            IEnumerable<Gizmo> all = caravan.GetGizmos();
            foreach (WorldObject here in Find.WorldObjects.AllWorldObjects.Where(each => each != caravan && each.Tile == caravan.Tile))
            {
                all = all.Concat(here.GetCaravanGizmos(caravan));
            }
            foreach (Gizmo gizmo in all.ToList())
            {
                Verse.Command command = gizmo as Verse.Command;
                if (command == null || !command.Visible || (command.Label ?? "").StartsWith("DEV:", StringComparison.Ordinal))
                {
                    continue;
                }
                ActionOrigin origin = GameActions.ForButton(command, null);
                // The caravan's buttons are what this tool presses; one that asks for a world
                // target is cancelled after it starts, as Escape does, and says so.
                if (!origin.IsMod && (origin.Unsupported == GameActions.WorldTargetReason || origin.Unsupported == GameActions.SettleReason))
                {
                    origin.Unsupported = null;
                }
                if (!origin.IsMod && command.Label == "CommandSplitCaravan".Translate().ToString())
                {
                    origin.Unsupported = "It opens the split window; split with order=split.";
                }
                gizmos.Add(new GizmoEntry { Id = (gizmos.Count + 1).ToString(), Command = command, Kind = command is Command_Toggle ? "toggle" : "action", Origin = origin });
            }
            return gizmos;
        }

        internal static string Revision(Caravan caravan, List<GizmoEntry> gizmos)
        {
            return Fingerprint.Of(GameContext.LoadId + "\ncaravan " + caravan.ID + "\n" + string.Join("\n", gizmos.Select(entry => entry.Id + "\t" + entry.Command.GetType().FullName + "\t" + entry.Command.Label + "\t" + entry.Command.Disabled).ToArray()));
        }

        // What right-clicking a tile offers this caravan, with the travel time there.
        internal static object TileOptions(Caravan caravan, PlanetTile tile)
        {
            string refusal = MoveRefusal(caravan, tile);
            List<object> options = new List<object>();
            if (refusal == null)
            {
                foreach (FloatMenuOption option in FloatMenuMakerWorld.ChoicesAtFor(tile, caravan))
                {
                    options.Add(Dto.Obj(
                        Dto.Field("option", option.Label.StripTags()),
                        Dto.Field("disabled", option.Disabled ? (object)true : null)));
                }
            }
            int ticks = refusal == null ? CaravanArrivalTimeEstimator.EstimatedTicksToArrive(caravan.Tile, tile, caravan) : 0;
            return Dto.Obj(
                Dto.Field("tile", ReadUtil.TileId(tile)),
                Dto.Field("canMove", refusal == null),
                Dto.Field("reason", refusal),
                Dto.Field("travelDays", refusal == null ? (object)Math.Round(ticks / 60000.0, 1) : null),
                Dto.Field("worldObjects", Find.WorldObjects.AllWorldObjects.Where(each => each.Tile == tile).Select(each => (object)Dto.Obj(
                    Dto.Field("id", each.ID), Dto.Field("label", each.LabelCap), Dto.Field("def", each.def.defName))).ToArray()),
                Dto.Field("options", options.ToArray()));
        }

        internal static Dictionary<string, object> Summary(Caravan caravan)
        {
            bool moving = caravan.pather != null && caravan.pather.Moving;
            return Dto.Obj(
                Dto.Field("id", caravan.ID),
                Dto.Field("name", caravan.Label),
                Dto.Field("tile", ReadUtil.TileId(caravan.Tile)),
                Dto.Field("pawns", caravan.PawnsListForReading.Count),
                Dto.Field("moving", moving),
                Dto.Field("paused", caravan.pather != null && caravan.pather.Paused ? (object)true : null),
                Dto.Field("resting", caravan.NightResting ? (object)true : null),
                Dto.Field("destination", moving ? ReadUtil.TileId(caravan.pather.Destination) : null),
                Dto.Field("arrivalAction", moving && caravan.pather.ArrivalAction != null ? caravan.pather.ArrivalAction.Label : null),
                Dto.Field("arrivalDays", moving ? (object)Math.Round(CaravanArrivalTimeEstimator.EstimatedTicksToArrive(caravan, true) / 60000.0, 1) : null),
                Dto.Field("daysOfFood", Math.Round(caravan.DaysWorthOfFood.days, 1)),
                Dto.Field("mass", Dto.Obj(Dto.Field("usage", Math.Round(caravan.MassUsage, 1)), Dto.Field("capacity", Math.Round(caravan.MassCapacity, 1)))),
                Dto.Field("cantMove", caravan.CantMove ? (object)true : null));
        }

        internal static Dictionary<string, object> Details(Caravan caravan)
        {
            Dictionary<string, object> data = Summary(caravan);
            data["members"] = caravan.PawnsListForReading.Select(pawn =>
            {
                Dictionary<string, object> dto = SummaryDto.Pawn(pawn);
                dto["role"] = caravan.IsOwner(pawn) ? "member" : pawn.IsPrisoner ? "prisoner" : pawn.RaceProps.Animal ? "animal" : "other";
                dto["downed"] = pawn.Downed ? (object)true : null;
                dto["health"] = pawn.health == null || pawn.health.summaryHealth == null ? null : (object)Math.Round(pawn.health.summaryHealth.SummaryHealthPercent, 2);
                return (object)dto;
            }).ToArray();
            data["items"] = CaravanInventoryUtility.AllInventoryItems(caravan)
                .GroupBy(thing => thing.def)
                .OrderByDescending(group => group.Sum(thing => thing.stackCount * thing.GetStatValue(StatDefOf.Mass)))
                .Select(group => (object)Dto.Obj(Dto.Field("defName", group.Key.defName), Dto.Field("label", group.Key.label), Dto.Field("count", group.Sum(thing => thing.stackCount))))
                .ToArray();
            List<GizmoEntry> gizmos = Buttons(caravan);
            data["revision"] = Revision(caravan, gizmos);
            data["buttons"] = gizmos.Select(entry => (object)Dto.Obj(
                Dto.Field("id", entry.Id),
                Dto.Field("label", entry.Command.LabelCap.StripTags()),
                Dto.Field("kind", entry.Kind),
                Dto.Field("on", entry.Command is Command_Toggle && ((Command_Toggle)entry.Command).isActive != null ? (object)((Command_Toggle)entry.Command).isActive() : null),
                Dto.Field("disabledReason", entry.Command.Disabled ? (string.IsNullOrEmpty(entry.Command.disabledReason) ? "Unavailable." : entry.Command.disabledReason.StripTags()) : null),
                Dto.Field("origin", entry.Origin.Mod),
                Dto.Field("unsupported", entry.Origin.Unsupported))).ToArray();
            return data;
        }

        internal static IEnumerable<Caravan> PlayerCaravans()
        {
            return Find.WorldObjects.Caravans.Where(caravan => caravan.IsPlayerControlled).OrderBy(caravan => caravan.ID);
        }

        internal static Caravan Resolve(string id)
        {
            string trimmed = (id ?? "").Trim();
            Caravan caravan = PlayerCaravans().FirstOrDefault(each => each.ID.ToString() == trimmed || each.GetUniqueLoadID() == trimmed);
            if (caravan == null)
            {
                throw new CommandException(404, "No such caravan of the colony; list_caravans lists them.");
            }
            return caravan;
        }

        // A tile as list_world and list_caravans give it ("tileId,layerId"), or a bare tile id on the surface.
        internal static PlanetTile ParseTile(string text)
        {
            string trimmed = (text ?? "").Trim();
            int id;
            if (int.TryParse(trimmed, out id))
            {
                return id < 0 ? PlanetTile.Invalid : (Current.Game == null || Current.Game.World == null ? new PlanetTile(id, 0) : new PlanetTile(id, Find.WorldGrid.Surface));
            }
            string[] parts = trimmed.Split(',');
            int layer;
            if (parts.Length == 2 && int.TryParse(parts[0].Trim(), out id) && int.TryParse(parts[1].Trim(), out layer) && id >= 0 && layer >= 0)
            {
                return new PlanetTile(id, layer);
            }
            throw new CommandException(400, "Field 'tile' must be a tile id as list_world gives it, such as 1234,0.");
        }

        internal static void RequireWorld()
        {
            if (Current.ProgramState != ProgramState.Playing || Current.Game == null || Find.World == null)
            {
                throw new CommandException(409, "No game is loaded.");
            }
        }

        [DataContract]
        internal sealed class CaravanBody
        {
            [DataMember(Name = "order")]
            public string Order { get; set; }

            [DataMember(Name = "tile")]
            public string Tile { get; set; }

            [DataMember(Name = "option")]
            public string Option { get; set; }

            [DataMember(Name = "gizmo")]
            public string Gizmo { get; set; }

            [DataMember(Name = "revision")]
            public string Revision { get; set; }

            [DataMember(Name = "on")]
            public bool? On { get; set; }

            [DataMember(Name = "pawns")]
            public string[] Pawns { get; set; }

            [DataMember(Name = "items")]
            public TransferItem[] Items { get; set; }

            [DataMember(Name = "preview")]
            public bool? Preview { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }
    }
}
