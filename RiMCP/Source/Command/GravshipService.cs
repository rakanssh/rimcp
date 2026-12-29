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
    // Odyssey gravship travel as the pilot console runs it: the launch ritual (pilot, copilot, who
    // boards), the game's confirmation of what stays behind, the destination given to the tile picker
    // with its own checks, the confirmation near other settlements, then placing the landing.
    // Every question the game asks goes to answer_dialog; nothing is answered for the agent.
    internal static class GravshipService
    {
        internal const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
        internal static readonly FieldInfo VisitorsLeave = typeof(Dialog_BeginGravshipLaunch).GetField("forceVisitorsToLeave", Instance);
        internal static readonly FieldInfo BoardAnimals = typeof(Dialog_BeginGravshipLaunch).GetField("boardColonyAnimals", Instance);
        internal static readonly FieldInfo BoardMechs = typeof(Dialog_BeginGravshipLaunch).GetField("boardColonyMechs", Instance);


        internal static Building_GravEngine Engine(Map map, string engineId, List<Building_GravEngine> engines)
        {
            if (engines.Count == 0)
            {
                throw new CommandException(404, "No gravship on this map: no grav engine of the colony's.");
            }
            if (string.IsNullOrWhiteSpace(engineId))
            {
                if (engines.Count > 1)
                {
                    throw new CommandException(400, "This map has " + engines.Count + " grav engines; give engineId.");
                }
                return engines[0];
            }
            Building_GravEngine engine = engines.FirstOrDefault(each => Lookup.Is(each, engineId));
            if (engine == null)
            {
                throw new CommandException(404, "No grav engine '" + engineId + "' on this map.");
            }
            return engine;
        }

        public static BridgeResponse Launch(BridgeRequest request, RouteMatch route)
        {
            LaunchBody body = CommandUtil.ReadBody<LaunchBody>(request);
            if (string.IsNullOrWhiteSpace(body.Tile))
            {
                throw new CommandException(400, "Give tile: the destination, as list_world gives it (such as 1234,0).");
            }
            if (string.IsNullOrWhiteSpace(body.PilotId))
            {
                throw new CommandException(400, "Give pilotId: the colonist who pilots (get_gravship lists who can).");
            }
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            CommandContext context = CommandUtil.ContextFor(body.MapId);
            CommandUtil.RequireCurrentMap(context);
            Map map = context.Map;
            if (body.Confirm != true)
            {
                return CommandEnvelope.Ok(context, false, Plan(map, body, false).Data);
            }
            RequestKey key = RequestKey.For("launch_gravship", requestId, map, body.EngineId, body.Tile, body.PilotId, body.CopilotId, body.Crew == null ? null : string.Join(",", body.Crew), body.BoardAnimals, body.BoardMechs, body.VisitorsLeave);
            return CommandReceipts.Once(context, key, () => Plan(map, body, true));
        }

        // Checks everything the console, the ritual window and the tile picker check, in that order;
        // with go, starts the launch ritual and keeps the destination for the tile picker.
        internal static CommandResult Plan(Map map, LaunchBody body, bool go)
        {
            Building_GravEngine engine = Engine(map, body.EngineId, GravshipStatus.Engines(map));
            List<CompPilotConsole> consoles = GravshipStatus.Consoles(engine);
            CompPilotConsole console = string.IsNullOrWhiteSpace(body.ConsoleId) ? consoles.FirstOrDefault(each => each.CanUseNow().Accepted) ?? consoles.FirstOrDefault()
                : consoles.FirstOrDefault(each => Lookup.Is(each.parent, body.ConsoleId));
            PlanetTile tile = CaravanService.ParseTile(body.Tile);
            string asked = "Launch " + engine.RenamableLabel + " to tile " + body.Tile;
            if (go)
            {
                AgentLog.About(asked, engine);
            }
            List<string> refusals = new List<string>();
            Dictionary<string, object> data = Dto.Obj(
                Dto.Field("gravship", GravshipStatus.Describe(engine, ReadDetail.Summary)));
            if (console == null)
            {
                refusals.Add(string.IsNullOrWhiteSpace(body.ConsoleId) ? "No pilot console is linked to the grav engine." : "No pilot console '" + body.ConsoleId + "' on this gravship.");
            }
            else
            {
                AcceptanceReport usable = console.CanUseNow();
                if (!usable.Accepted)
                {
                    refusals.Add((usable.Reason ?? "The console cannot be used now.").StripTags());
                }
            }
            string destinationRefusal;
            data["destination"] = GravshipStatus.Destination(engine, tile, out destinationRefusal);
            if (destinationRefusal != null)
            {
                refusals.Add(destinationRefusal.StripTags());
            }
            if (GravshipStatus.Flight() != null || GravshipFlight.Pending)
            {
                refusals.Add("A gravship flight or launch is already under way (get_gravship shows it).");
            }
            Pawn pilot = PawnReadService.FindPawn(map, body.PilotId.Trim());
            Pawn copilot = string.IsNullOrWhiteSpace(body.CopilotId) ? null : PawnReadService.FindPawn(map, body.CopilotId.Trim());
            if (pilot == null || !pilot.IsColonistPlayerControlled)
            {
                refusals.Add("pilotId is not a colonist on this map.");
            }
            if (!string.IsNullOrWhiteSpace(body.CopilotId) && (copilot == null || !copilot.IsColonistPlayerControlled))
            {
                refusals.Add("copilotId is not a colonist on this map.");
            }
            Precept_Ritual ritual = pilot == null || pilot.Ideo == null ? null : pilot.Ideo.GetPrecept(PreceptDefOf.GravshipLaunch) as Precept_Ritual;
            if (pilot != null && ritual == null)
            {
                refusals.Add(AgentLog.Name(pilot) + "'s ideoligion has no gravship launch ritual.");
            }
            Dialog_BeginGravshipLaunch dialog = null;
            if (refusals.Count == 0)
            {
                TargetInfo target = console.parent;
                // Precept_GravshipLaunch.GetRitualBeginWindow shows CanStartRitualNow's refusal as a
                // message; it is asked first here, so a refusal opens nothing.
                string cannot = ritual.behavior.CanStartRitualNow(target, ritual, pilot, null);
                if (!string.IsNullOrEmpty(cannot))
                {
                    refusals.Add(cannot.StripTags());
                }
                else
                {
                    dialog = ritual.GetRitualBeginWindow(target, null, null, pilot, null, pilot) as Dialog_BeginGravshipLaunch;
                    if (dialog == null)
                    {
                        refusals.Add("The launch ritual's window did not open as expected.");
                    }
                    else
                    {
                        List<RitualService.RitualRoleBody> roles = new List<RitualService.RitualRoleBody> { new RitualService.RitualRoleBody { Role = "pilot", Pawns = new[] { body.PilotId.Trim() } } };
                        if (copilot != null)
                        {
                            roles.Add(new RitualService.RitualRoleBody { Role = "copilot", Pawns = new[] { body.CopilotId.Trim() } });
                        }
                        // Everyone else boards as a spectator unless crew names who: the ritual's
                        // participants are who goes (GravshipUtility.PreLaunchConfirmation).
                        IEnumerable<string> crew = body.Crew != null ? body.Crew.Where(id => !string.IsNullOrWhiteSpace(id)).Select(id => id.Trim())
                            : map.mapPawns.FreeColonistsSpawned.Where(pawn => pawn != pilot && pawn != copilot).Select(pawn => pawn.ThingID);
                        List<string> crewIds = crew.ToList();
                        List<string> boardRefusals = new List<string>();
                        if (crewIds.Count > 0)
                        {
                            roles.Add(new RitualService.RitualRoleBody { Role = "spectate", Pawns = crewIds.ToArray() });
                        }
                        foreach (string problem in RitualService.Fill(map, dialog, roles.ToArray()))
                        {
                            // A colonist who cannot join (asleep in bed, downed) is said, not a refusal, when
                            // the crew was not named.
                            if (body.Crew == null && problem.Contains("cannot spectate"))
                            {
                                boardRefusals.Add(problem);
                            }
                            else
                            {
                                refusals.Add(problem);
                            }
                        }
                        data["cannotJoin"] = boardRefusals.Count == 0 ? null : boardRefusals.ToArray();
                        VisitorsLeave.SetValue(dialog, body.VisitorsLeave ?? true);
                        BoardAnimals.SetValue(dialog, body.BoardAnimals ?? true);
                        BoardMechs.SetValue(dialog, body.BoardMechs ?? true);
                        // The ritual's participants board; a colonist outside it stays behind unless it is
                        // already on the substructure at launch (GravshipUtility.PreLaunchConfirmation).
                        RitualRoleAssignments assignments = RitualService.AssignmentsOf(dialog);
                        List<Pawn> participants = assignments.Participants;
                        data["ritualParticipants"] = participants.Select(pawn => (object)AgentLog.Name(pawn)).ToArray();
                        List<string> outside = map.mapPawns.FreeColonistsSpawned.Where(pawn => !participants.Contains(pawn) && !engine.ValidSubstructureAt(pawn.Position)).Select(pawn => AgentLog.Name(pawn)).ToList();
                        data["colonistsNotInRitual"] = outside.Count == 0 ? null : outside.ToArray();
                        if (outside.Count > 0)
                        {
                            data["warning"] = string.Join(", ", outside.ToArray()) + " take no part in the launch ritual and are off the gravship now: unless they are on its substructure when it launches, they stay behind. The game lists who stays in its confirmation.";
                        }
                    }
                }
            }
            data["boarding"] = Dto.Obj(
                Dto.Field("visitorsLeave", body.VisitorsLeave ?? true),
                Dto.Field("boardAnimals", body.BoardAnimals ?? true),
                Dto.Field("boardMechs", ModsConfig.BiotechActive ? (object)(body.BoardMechs ?? true) : null));
            data["steps"] = new object[]
            {
                "1. The launch ritual: the pilot" + (copilot != null ? " and copilot go" : " goes") + " to the console and the crew boards; it can be interrupted, and then nothing launches.",
                map.listerThings.AnyThingWithDef(ThingDefOf.GravAnchor) ? "2. The map has a grav anchor: the game asks no confirmation of what stays behind." : "2. The game asks to confirm the launch, listing what stays behind (gravship.leftBehind): a dialog for answer_dialog.",
                "3. RimMCP gives the tile picker this destination, checked again as the picker checks it; if it is refused then, nothing launches and get_gravship says why.",
                "4. Near other settlements the game asks to confirm the landing site (destination.gameWillAsk): a dialog for answer_dialog. Fuel is spent and the gravship takes off.",
                "5. On arrival the landing area is placed with land_gravship (get_gravship flight.landing)."
            };
            if (refusals.Count > 0)
            {
                data["outcome"] = "refused";
                data["reasons"] = refusals.ToArray();
                if (go)
                {
                    AgentLog.Refused(asked, string.Join(" ", refusals.ToArray()), engine);
                }
                return new CommandResult(false, data);
            }
            if (!go)
            {
                data["outcome"] = "wouldLaunch";
                data["note"] = "Nothing changed. Give confirm=true to start the launch ritual; it cannot be undone once the gravship takes off.";
                return new CommandResult(false, data);
            }
            GravshipFlight.Expect(engine, console, tile);
            RitualService.Begin(dialog);
            bool started = map.lordManager.lords.Any(lord => lord.LordJob is LordJob_Ritual && ((LordJob_Ritual)lord.LordJob).Ritual == ritual);
            if (!started)
            {
                GravshipFlight.Clear("The launch ritual did not start.");
                AgentLog.Refused(asked, "The launch ritual did not start.", engine);
                data["outcome"] = "rejected";
                data["reason"] = "The launch ritual did not start.";
                return new CommandResult(false, data);
            }
            AgentLog.Done("Started the launch ritual for " + engine.RenamableLabel + " to tile " + body.Tile, engine);
            data["outcome"] = "ritualStarted";
            data["pendingLaunch"] = GravshipFlight.Describe();
            return new CommandResult(true, data);
        }

        public static BridgeResponse Land(BridgeRequest request, RouteMatch route)
        {
            LandBody body = CommandUtil.ReadBody<LandBody>(request);
            string requestId = CommandUtil.ValidateRequestId(body.RequestId);
            CommandContext context = CommandUtil.ContextFor(null);
            RequestKey key = RequestKey.For("land_gravship", requestId, Find.CurrentMap, body.X, body.Z, body.Rotation, body.Confirm, body.Abort);
            return CommandReceipts.Once(context, key, () => Landing(body));
        }

        internal static CommandResult Landing(LandBody body)
        {
            WorldComponent_GravshipController controller = Find.World == null ? null : Find.GravshipController;
            GravshipLandingMarker marker = controller == null || GravshipStatus.LandingMarker == null ? null : GravshipStatus.LandingMarker.GetValue(controller) as GravshipLandingMarker;
            if (controller == null || !controller.LandingAreaConfirmationInProgress || marker == null)
            {
                throw new CommandException(409, "No gravship is waiting to land.");
            }
            Map map = marker.Spawned ? marker.Map : controller.landingMap ?? Find.CurrentMap;
            Dictionary<string, object> data = new Dictionary<string, object>();
            if (body.Abort == true)
            {
                if (controller.landingMap == null)
                {
                    throw new CommandException(409, "This landing cannot be aborted (the game offers abort only when landing on an existing map).");
                }
                AgentLog.About("Abort the gravship's landing");
                List<Window> before = FollowUps.Snapshot();
                // The Abort button's question (WorldComponent_GravshipController.WorldComponentOnGUI).
                Find.WindowStack.Add(Dialog_MessageBox.CreateConfirmation("AbortLandConfirmation".Translate(), (Action)Delegate.CreateDelegate(typeof(Action), controller, typeof(WorldComponent_GravshipController).GetMethod("AbortLanding", Instance))));
                FollowUps.Report(data, "land_gravship", "Abort the gravship's landing", FollowUps.OpenedSince(before));
                data["outcome"] = "awaitingInput";
                return new CommandResult(false, data);
            }
            bool moved = false;
            if (body.X.HasValue || body.Z.HasValue || !string.IsNullOrWhiteSpace(body.Rotation))
            {
                if (!body.X.HasValue || !body.Z.HasValue)
                {
                    throw new CommandException(400, "Give both x and z: the landing area's root cell.");
                }
                Rot4 rotation = marker.GravshipRotation;
                if (!string.IsNullOrWhiteSpace(body.Rotation))
                {
                    Rot4? asked = BuildPlacement.ParseRotation(body.Rotation);
                    if (!asked.HasValue)
                    {
                        throw new CommandException(400, "rotation must be north, east, south, or west.");
                    }
                    rotation = asked.Value;
                }
                IntVec3 root = new IntVec3(body.X.Value, 0, body.Z.Value);
                Rot4 was = marker.GravshipRotation;
                marker.GravshipRotation = rotation;
                AcceptanceReport valid = root.InBounds(map) ? GravshipStatus.CheckLanding(marker, map, root) : new AcceptanceReport("GravshipOutOfBounds".Translate());
                if (!valid.Accepted)
                {
                    marker.GravshipRotation = was;
                    data["refused"] = (valid.Reason ?? "").StripTags();
                    data["landing"] = GravshipStatus.Landing(controller);
                    data["outcome"] = "refused";
                    return new CommandResult(false, data);
                }
                // As Designator_MoveGravship.DesignateSingleCell, at the root asked for.
                marker.Position = root;
                if (!marker.Spawned)
                {
                    GenSpawn.Spawn(marker, marker.Position, map);
                }
                marker.Notify_Moved();
                moved = true;
                AgentLog.Done("Placed the gravship's landing area at (" + root.x + ", " + root.z + ") facing " + BuildPlacement.RotationName(rotation));
            }
            if (body.Confirm == true)
            {
                AgentLog.About("Land the gravship");
                if (!marker.Spawned)
                {
                    throw new CommandException(409, "GravshipLandingMarkerNotPlaced".Translate().ToString().StripTags() + " Give x and z first.");
                }
                AcceptanceReport valid = GravshipStatus.CheckLanding(marker, map, marker.Position);
                if (!valid.Accepted)
                {
                    throw new CommandException(409, (valid.Reason ?? "The landing area is not valid.").StripTags());
                }
                if (Find.DesignatorManager.SelectedDesignator is Designator_MoveGravship)
                {
                    Find.DesignatorManager.Deselect();
                }
                // The Confirm button: GravshipLandingMarker.BeginLanding.
                marker.BeginLanding(controller);
                GravshipStatus.LandingMarker.SetValue(controller, null);
                AgentLog.Done("Landed the gravship");
                data["outcome"] = "landing";
                return new CommandResult(true, data);
            }
            data["landing"] = GravshipStatus.Landing(controller);
            data["outcome"] = moved ? "placed" : "unchanged";
            return new CommandResult(moved, data);
        }

        [DataContract]
        internal sealed class LaunchBody
        {
            [DataMember(Name = "mapId")] public string MapId { get; set; }
            [DataMember(Name = "engineId")] public string EngineId { get; set; }
            [DataMember(Name = "consoleId")] public string ConsoleId { get; set; }
            [DataMember(Name = "tile")] public string Tile { get; set; }
            [DataMember(Name = "pilotId")] public string PilotId { get; set; }
            [DataMember(Name = "copilotId")] public string CopilotId { get; set; }
            [DataMember(Name = "crew")] public string[] Crew { get; set; }
            [DataMember(Name = "boardAnimals")] public bool? BoardAnimals { get; set; }
            [DataMember(Name = "boardMechs")] public bool? BoardMechs { get; set; }
            [DataMember(Name = "visitorsLeave")] public bool? VisitorsLeave { get; set; }
            [DataMember(Name = "confirm")] public bool? Confirm { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }

        [DataContract]
        internal sealed class LandBody
        {
            [DataMember(Name = "x")] public int? X { get; set; }
            [DataMember(Name = "z")] public int? Z { get; set; }
            [DataMember(Name = "rotation")] public string Rotation { get; set; }
            [DataMember(Name = "confirm")] public bool? Confirm { get; set; }
            [DataMember(Name = "abort")] public bool? Abort { get; set; }
            [DataMember(Name = "requestId")] public string RequestId { get; set; }
        }
    }

    // The destination a launch_gravship launch keeps until the game's tile picker asks for it after
    // the launch ritual and the confirmation: then it is given as the picker's Next button gives the
    // selected tile (its validator, then its choice), or the picker is left to the player if refused.
    internal static class GravshipFlight
    {
        internal static readonly FieldInfo Validator = typeof(TilePicker).GetField("validator", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static readonly FieldInfo Chosen = typeof(TilePicker).GetField("tileChosen", BindingFlags.Instance | BindingFlags.NonPublic);
        internal static readonly MethodInfo StopInt = typeof(TilePicker).GetMethod("StopTargetingInt", BindingFlags.Instance | BindingFlags.NonPublic);

        internal static Building_GravEngine engine;
        internal static CompPilotConsole console;
        internal static PlanetTile tile = PlanetTile.Invalid;
        internal static int expires;
        internal static string last;

        public static bool Pending => engine != null;

        public static void Expect(Building_GravEngine forEngine, CompPilotConsole atConsole, PlanetTile to)
        {
            engine = forEngine;
            console = atConsole;
            tile = to;
            // The ritual and the confirmation take a while; a day is far longer than either.
            expires = Find.TickManager.TicksGame + 60000;
            last = null;
        }

        public static void Clear(string why)
        {
            engine = null;
            console = null;
            tile = PlanetTile.Invalid;
            last = why;
        }

        public static object Describe()
        {
            if (engine == null)
            {
                return last == null ? null : Dto.Obj(Dto.Field("ended", last));
            }
            return Dto.Obj(
                Dto.Field("engine", ReadUtil.ThingId(engine)),
                Dto.Field("tile", tile.tileId + "," + tile.Layer.LayerID),
                Dto.Field("waitingFor", "the launch ritual and the game's confirmation; then the destination is given to the tile picker"));
        }

        public static void Update()
        {
            if (engine == null || Current.Game == null || Find.World == null)
            {
                return;
            }
            try
            {
                if (engine.Destroyed || !engine.Spawned || Find.TickManager.TicksGame > expires)
                {
                    Clear(engine.Destroyed || !engine.Spawned ? "The grav engine is gone." : "The launch did not reach the destination choice within a day; the destination was dropped.");
                    return;
                }
                TilePicker picker = Find.TilePicker;
                if (picker == null || !picker.Active || !picker.ForGravship)
                {
                    return;
                }
                Func<PlanetTile, bool> validator = (Func<PlanetTile, bool>)Validator.GetValue(picker);
                Action<PlanetTile> choose = (Action<PlanetTile>)Chosen.GetValue(picker);
                PlanetTile to = tile;
                string label = engine.RenamableLabel;
                if (validator == null || choose == null)
                {
                    Clear("The tile picker could not be read; choose the destination in game.");
                    return;
                }
                if (!validator(to))
                {
                    Clear("The tile picker refused tile " + to.tileId + "," + to.Layer.LayerID + " (the game's message says why); choose the destination in game, or cancel it.");
                    AgentLog.Refused("Give " + label + " its destination", last);
                    return;
                }
                Clear("The destination was given to the tile picker.");
                StopInt.Invoke(picker, null);
                choose(to);
                AgentLog.Done("Gave " + label + " its destination, tile " + to.tileId + "," + to.Layer.LayerID);
            }
            catch (Exception error)
            {
                Clear("Giving the destination failed: " + error.Message);
                Log.Warning("RimMCP: giving the gravship its destination failed: " + error);
            }
        }
    }
}
