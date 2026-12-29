using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;
using RimWorld;
using RimWorld.Planet;
using RiMCP.Bridge;
using RiMCP.Read;
using Verse;

namespace RiMCP.Command
{
    // Transport pods and shuttles: loading them as the Load button's window does, and launching them
    // as the Launch button does, without the window or the world map. The load window's own model
    // (opened and taken off the screen within the call, so it is never drawn) lists what can go and
    // starts the loading, so the game's checks apply; launching runs the game's own destination check
    // and the options a world object offers at the tile.
    internal static class TransporterService
    {

        // ---- Loading ----

        public static BridgeResponse LoadTransporters(BridgeRequest request, RouteMatch route)
        {
            LoadBody body = CommandUtil.ReadBody<LoadBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (body.PodIds == null || body.PodIds.Length == 0)
            {
                throw new CommandException(400, "Missing required field 'podIds': the pods (from list_transporters) to load together.");
            }
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            bool preview = body.Preview == true;
            RequestKey key = preview ? null : RequestKey.For("load_transporters", requestId, context.Map, string.Join(",", body.PodIds),
                body.Pawns == null ? null : string.Join(",", body.Pawns), body.Items == null ? null : string.Join(",", body.Items.Select(item => item.ThingId + "/" + item.DefName + "/" + item.Count).ToArray()));
            return CommandReceipts.Once(context, key, () => Load(context.Map, body, preview));
        }

        internal static CommandResult Load(Map map, LoadBody body, bool preview)
        {
            List<CompTransporter> pods = body.PodIds.Select(id => Resolve(map, id)).Distinct().ToList();
            string asked = "Load " + pods.Count + " " + (pods.Count == 1 ? pods[0].parent.LabelShort : "transporters");
            if (!preview)
            {
                AgentLog.About(asked, pods[0].parent);
            }
            Dictionary<string, object> data = Dto.Obj(Dto.Field("pods", pods.Select(pod => (object)ReadUtil.ThingId(pod.parent)).ToArray()));
            Command_LoadToTransporter load = LoadButton(pods[0]);
            if (load == null)
            {
                return Rejected(data, asked, preview, pods[0].LoadingInProgressOrReadyToLaunch
                    ? "These pods are already loading; cancel the loading with its button (list_gizmos and use_gizmo) to change what goes."
                    : "The pod offers no Load button now.");
            }
            if (load.Disabled)
            {
                return Rejected(data, asked, preview, string.IsNullOrEmpty(load.disabledReason) ? "The Load button is unavailable." : load.disabledReason.StripTags());
            }
            // As selecting the pods together and pressing Load: the button's own checks run, and the
            // window it opens is taken off the screen before it is drawn.
            CaravanTransfer.SetField(load, "transporters", new List<CompTransporter>(pods));
            List<Window> before = FollowUps.Snapshot();
            string message = null;
            Selection.With(pods[0].parent, () => GameMessages.Capture(() => { load.ProcessInput(new UnityEngine.Event()); return true; }, preview, out message));
            Dialog_LoadTransporters dialog = FollowUps.OpenedSince(before).OfType<Dialog_LoadTransporters>().FirstOrDefault();
            if (dialog == null)
            {
                return Rejected(data, asked, preview, message ?? "The game did not open loading for these pods.");
            }
            Find.WindowStack.TryRemove(dialog, false);

            List<TransferableOneWay> rows = CaravanTransfer.Get<List<TransferableOneWay>>(dialog, "transferables");
            CaravanTransfer.Choose(rows, body.Pawns, body.Items);
            CaravanTransfer.Call(dialog, "CountToTransferChanged");
            data["chosen"] = CaravanTransfer.Chosen(rows);
            data["estimate"] = Dto.Obj(
                Dto.Field("mass", Math.Round(CaravanTransfer.Get<float>(dialog, "MassUsage"), 1)),
                Dto.Field("massCapacity", Math.Round(CaravanTransfer.Get<float>(dialog, "MassCapacity"), 1)));
            List<Pawn> pawns = TransferableUtility.GetPawnsFromTransferables(rows);
            if (preview)
            {
                string problem;
                bool fine = GameMessages.Capture(() => (bool)CaravanTransfer.Call(dialog, "CheckForErrors", pawns), true, out problem);
                data["problem"] = fine ? null : problem ?? "The game refuses this load.";
                data["pawns"] = CaravanTransfer.Rows(rows, true);
                data["items"] = CaravanTransfer.Rows(rows, false);
                data["outcome"] = "preview";
                return new CommandResult(false, data);
            }
            string refused = null;
            Press.Execute(data, GameActions.Of(new[] { typeof(Dialog_LoadTransporters) }), "load_transporters", "Load transporters", pods[0].parent, map, LocalTargetInfo.Invalid, () =>
            {
                GameMessages.Capture(() => CaravanTransfer.Call(dialog, "TryAccept"), false, out refused);
            });
            if (data.ContainsKey("dialogs"))
            {
                AgentLog.Partly(asked, "the game asks to confirm first", pods[0].parent);
                data["outcome"] = "awaitingInput";
                return new CommandResult(false, data);
            }
            if (pods.All(pod => pod.LoadingInProgressOrReadyToLaunch))
            {
                AgentLog.Done(asked + ": colonists are bringing the cargo", pods[0].parent);
                data["outcome"] = "applied";
                return new CommandResult(true, data);
            }
            return Rejected(data, asked, preview, refused ?? "The game did not start loading.");
        }

        internal static Command_LoadToTransporter LoadButton(CompTransporter pod)
        {
            return Selection.With(pod.parent, () => pod.CompGetGizmosExtra().OfType<Command_LoadToTransporter>().FirstOrDefault());
        }

        // ---- Launching ----

        public static BridgeResponse LaunchTransporters(BridgeRequest request, RouteMatch route)
        {
            LaunchBody body = CommandUtil.ReadBody<LaunchBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            if (string.IsNullOrWhiteSpace(body.PodId) || string.IsNullOrWhiteSpace(body.Tile))
            {
                throw new CommandException(400, "Give podId (from list_transporters) and tile (as list_world gives it).");
            }
            PlanetTile tile = CaravanService.ParseTile(body.Tile);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            RequestKey key = RequestKey.For("launch_transporters", requestId, context.Map, body.PodId, body.Tile, body.Option, body.LaunchUnfinished == true);
            return CommandReceipts.Once(context, key, () => Launch(context.Map, body, tile));
        }

        internal static CommandResult Launch(Map map, LaunchBody body, PlanetTile tile)
        {
            CompTransporter pod = Resolve(map, body.PodId);
            CompLaunchable launchable = pod.Launchable;
            string asked = "Launch " + pod.parent.LabelShort + " to tile " + tile;
            AgentLog.About(asked, pod.parent);
            Dictionary<string, object> data = Dto.Obj(Dto.Field("pod", ReadUtil.ThingId(pod.parent)), Dto.Field("tile", ReadUtil.TileId(tile)));
            if (launchable == null)
            {
                return Rejected(data, asked, false, "This transporter cannot launch.");
            }
            AcceptanceReport can = launchable.CanLaunch(null);
            if (!can.Accepted)
            {
                return Rejected(data, asked, false, string.IsNullOrEmpty(can.Reason) ? "It cannot launch now." : can.Reason.StripTags());
            }
            if (CaravanTransfer.Get<bool>(launchable, "AnyInGroupHasAnythingLeftToLoad") && body.LaunchUnfinished != true)
            {
                return Rejected(data, asked, false, "Not everything assigned has been loaded yet; wait, or give launchUnfinished: true to launch anyway, as the game's confirmation allows.");
            }
            if (!tile.Valid || tile.Layer == null || tile.tileId < 0 || tile.tileId >= tile.Layer.TilesCount)
            {
                return Rejected(data, asked, false, "No such tile.");
            }
            string refusal = TargetRefusal(tile);
            if (refusal != null)
            {
                return Rejected(data, asked, false, refusal);
            }
            int max = MaxDistance(launchable, tile);
            int distance = Find.WorldGrid.TraversalDistanceBetween(map.Tile, tile, true, int.MaxValue, true);
            if (distance > max)
            {
                return Rejected(data, asked, false, "The tile is " + distance + " tiles away; with this fuel they reach " + max + ".");
            }
            List<CompTransporter> group = Group(pod, map);
            List<FloatMenuOption> options = CompLaunchable.GetOptionsForTile(tile, group.Cast<IThingHolder>(), launchable.TryLaunch).ToList();
            FloatMenuOption chosen;
            if (string.IsNullOrWhiteSpace(body.Option))
            {
                if (options.Count(option => !option.Disabled) != 1)
                {
                    throw new CommandException(409, "Choose option: " + (options.Count == 0 ? "none is offered at that tile." : string.Join("; ", options.Select(option => option.Label.StripTags()).ToArray())) + ".");
                }
                chosen = options.First(option => !option.Disabled);
            }
            else
            {
                chosen = options.FirstOrDefault(option => string.Equals(option.Label.StripTags(), body.Option.Trim(), StringComparison.OrdinalIgnoreCase));
                if (chosen == null)
                {
                    throw new CommandException(409, "No option '" + body.Option.Trim() + "' at that tile; list_transporters with podId and tile lists them.");
                }
            }
            if (chosen.Disabled || chosen.action == null)
            {
                return Rejected(data, asked, false, chosen.Label.StripTags());
            }
            ActionOrigin origin = GameActions.ForWorldOption(chosen);
            if (origin.Unsupported != null)
            {
                throw new CommandException(409, "'" + chosen.Label.StripTags() + "' is not supported: " + origin.Unsupported);
            }
            data["option"] = chosen.Label.StripTags();
            Press.Execute(data, origin, "launch_transporters", chosen.Label.StripTags(), pod.parent, map, LocalTargetInfo.Invalid, () => chosen.action());
            object value;
            Dictionary<string, object> targeting = data.TryGetValue("targeting", out value) ? value as Dictionary<string, object> : null;
            if (targeting != null && (targeting["targeting"] as string) == "cancelled")
            {
                return Rejected(data, asked, false, "'" + chosen.Label.StripTags() + "' asks for a spot on the destination map, which agents cannot give yet; choose another option.");
            }
            if (!pod.parent.Destroyed && pod.parent.Spawned && data.ContainsKey("dialogs"))
            {
                // The game asks first, as for a gift with a trade request's items aboard; the pods
                // launch once answer_dialog accepts.
                data["outcome"] = "waiting";
                return new CommandResult(false, data);
            }
            if (!pod.parent.Destroyed && pod.parent.Spawned)
            {
                return Rejected(data, asked, false, "The game did not launch.");
            }
            Press.Report(data, "Launched to tile " + tile + ": " + chosen.Label.StripTags());
            data["outcome"] = "applied";
            return new CommandResult(true, data);
        }

        // What CompLaunchable.ChoseWorldTarget refuses at the tile before range: a world object that
        // is no launch target, and (Odyssey) one only a gravship with a signal jammer can reach.
        internal static string TargetRefusal(PlanetTile tile)
        {
            WorldObject target = Find.WorldObjects.WorldObjectAt<WorldObject>(tile);
            if (target == null)
            {
                return null;
            }
            if (!target.def.validLaunchTarget)
            {
                return "MessageWorldObjectIsInvalid".Translate(target.Named("OBJECT")).ToString().StripTags();
            }
            if (ModsConfig.OdysseyActive && target.RequiresSignalJammerToReach)
            {
                return "TransportPodDestinationRequiresSignalJammer".Translate().ToString().StripTags();
            }
            return null;
        }

        internal static int MaxDistance(CompLaunchable launchable, PlanetTile tile)
        {
            float fuel = CaravanTransfer.Get<float>(launchable, "MinFuelLevelInGroup");
            return launchable.MaxLaunchDistanceAtFuelLevel(fuel, tile.Layer ?? launchable.parent.Tile.Layer);
        }

        // ---- Shared ----

        internal static CommandResult Rejected(Dictionary<string, object> data, string asked, bool preview, string reason)
        {
            if (!preview)
            {
                AgentLog.Refused(asked, reason);
            }
            data["outcome"] = "rejected";
            data["reason"] = reason;
            return new CommandResult(false, data);
        }

        internal static IEnumerable<CompTransporter> Pods(Map map)
        {
            return map.listerThings.ThingsInGroup(ThingRequestGroup.Transporter)
                .Where(thing => thing.Faction == Faction.OfPlayer && !thing.Position.Fogged(map))
                .Select(thing => thing.TryGetComp<CompTransporter>())
                .Where(comp => comp != null);
        }

        internal static CompTransporter Resolve(Map map, string id)
        {
            string trimmed = (id ?? "").Trim();
            CompTransporter pod = Pods(map).FirstOrDefault(each => Lookup.Is(each.parent, trimmed));
            if (pod == null)
            {
                throw new CommandException(404, "No transporter '" + trimmed + "'; list_transporters lists them.");
            }
            return pod;
        }

        internal static List<CompTransporter> Group(CompTransporter pod, Map map)
        {
            return pod.groupID < 0 ? new List<CompTransporter> { pod } : pod.TransportersInGroup(map) ?? new List<CompTransporter> { pod };
        }

        internal static Dictionary<string, object> Describe(CompTransporter pod, Map map)
        {
            CompLaunchable launchable = pod.Launchable;
            AcceptanceReport can = launchable == null ? new AcceptanceReport("It cannot launch.") : launchable.CanLaunch(null);
            return Dto.Obj(
                Dto.Field("id", ReadUtil.ThingId(pod.parent)),
                Dto.Field("label", pod.parent.LabelCap),
                Dto.Field("x", pod.parent.Position.x),
                Dto.Field("z", pod.parent.Position.z),
                Dto.Field("groupId", pod.groupID < 0 ? null : (object)pod.groupID),
                Dto.Field("loading", pod.LoadingInProgressOrReadyToLaunch ? (object)true : null),
                Dto.Field("anythingLeftToLoad", pod.LoadingInProgressOrReadyToLaunch ? (object)pod.AnyInGroupHasAnythingLeftToLoad : null),
                Dto.Field("mass", Math.Round(pod.MassUsage, 1)),
                Dto.Field("massCapacity", Math.Round(pod.MassCapacity, 1)),
                Dto.Field("fuel", launchable == null ? null : (object)Math.Round(launchable.FuelLevel, 1)),
                Dto.Field("canLaunch", can.Accepted),
                Dto.Field("cannotLaunch", can.Accepted ? null : (string.IsNullOrEmpty(can.Reason) ? "Not now." : can.Reason.StripTags())));
        }

        [DataContract]
        internal sealed class LoadBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "podIds")] public string[] PodIds { get; set; }
            [DataMember(Name = "pawns")] public string[] Pawns { get; set; }
            [DataMember(Name = "items")] public TransferItem[] Items { get; set; }
            [DataMember(Name = "preview")] public bool? Preview { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }

        [DataContract]
        internal sealed class LaunchBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "podId")] public string PodId { get; set; }
            [DataMember(Name = "tile")] public string Tile { get; set; }
            [DataMember(Name = "option")] public string Option { get; set; }
            [DataMember(Name = "launchUnfinished")] public bool? LaunchUnfinished { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }
}
