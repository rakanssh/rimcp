using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using RiMCP.Command;
using RiMCP.Read;
using RiMCP.Settings;
using RiMCP.Shared;

namespace RiMCP.Bridge
{
    internal static class BridgeRouter
    {
        private static readonly Dictionary<string, BridgeRoute.Handler> Handlers = new Dictionary<string, BridgeRoute.Handler>
        {
            { "game-context", GameReadService.GetGameContext },
            { "mods", ModReadService.ListMods },
            { "mod", ModReadService.GetMod },
            { "game-log", GameLogReadService.GetLog },
            { "game-settings", GameSettingsReadService.GetSettings },
            { "set-game-settings", GameSettingsCommandService.SetSettings },
            { "colony-status", GameReadService.GetColonyStatus },
            { "pawns", PawnReadService.ListPawns },
            { "pawn", PawnReadService.GetPawn },
            { "resources", ResourceReadService.ListResources },
            { "things", ThingReadService.FindThings },
            { "map-view", MapViewReadService.GetMapView },
            { "designate", DesignationCommandService.Designate },
            { "set-zone", ZoneCommandService.SetZone },
            { "set-storage", ZoneCommandService.SetStorage },
            { "set-growing-zone", ZoneCommandService.SetGrowingZone },
            { "check-placement", BuildService.CheckPlacement },
            { "check-reachable", RiMCP.Read.Layout.CheckReachable },
            { "mineables", RiMCP.Read.MineableReadService.FindMineables },
            { "place-blueprint", BuildService.PlaceBlueprint },
            { "install-building", InstallCommandService.InstallBuilding },
            { "trade", TradeReadService.GetTrade },
            { "make-trade", TradeService.Trade },
            { "caravans", CaravanReadService.GetCaravans },
            { "order-caravan", CaravanService.OrderCaravan },
            { "form-caravan", CaravanFormService.FormCaravan },
            { "surgeries", SurgeryReadService.ListSurgeries },
            { "policies", PolicyReadService.GetPolicies },
            { "set-policy", PolicyService.SetPolicy },
            { "set-surgery", SurgeryService.SetSurgery },
            { "set-area", ZoneCommandService.SetArea },
            { "order-pawn", PawnOrderCommandService.OrderPawn },
            { "drop-gear", DropGearCommandService.DropGear },
            { "work", WorkReadService.ListWork },
            { "production", ProductionReadService.ListProduction },
            { "bill", ProductionReadService.GetBill },
            { "set-bill", ProductionCommandService.SetBill },
            { "workshops", ProductionReadService.ListWorkshops },
            { "workshop", ProductionReadService.GetWorkshop },
            { "add-bill-to-workshop", ProductionCommandService.AddBillToWorkshop },
            { "zones", ZoneReadService.ListZones },
            { "zone", ZoneReadService.GetZone },
            { "environment", EnvironmentReadService.GetEnvironment },
            { "room", RoomReadService.GetRoom },
            { "power", PowerReadService.GetPower },
            { "threats", ThreatReadService.ListThreats },
            { "research", ResearchReadService.GetResearch },
            { "ideoligions", IdeoligionReadService.ListIdeoligions },
            { "ideoligion", IdeoligionReadService.GetIdeoligion },
            { "quests", QuestWorldReadService.ListQuests },
            { "events", EventReadService.GetEvents },
            { "answer-letter", DecisionCommandService.AnswerLetter },
            { "respond-to-quest", DecisionCommandService.RespondToQuest },
            { "tell-player", NoteCommandService.TellPlayer },
            { "answer-dialog", DecisionCommandService.AnswerDialog },
            { "assign-owner", OwnerCommandService.AssignOwner },
            { "pawn-actions", PawnActionService.ListPawnActions },
            { "choose-pawn-action", PawnActionService.ChoosePawnAction },
            { "gizmos", GizmoService.ListGizmos },
            { "set-building-toggle", GizmoService.SetBuildingToggle },
            { "use-gizmo", GizmoService.UseGizmo },
            { "buildings", BuildingReadService.ListBuildings },
            { "building", BuildingReadService.GetBuilding },
            { "world", QuestWorldReadService.ListWorld },
            { "defs-search", DefReadService.SearchDefs },
            { "def", DefReadService.GetDef },
            { "set-pawn-drafted", PawnCommandService.SetDrafted },
            { "set-pawn-work-priority", PawnCommandService.SetWorkPriority },
            { "set-work-priorities", WorkPriorityService.SetWorkPriorities },
            { "set-watch", RiMCP.Watch.WatchService.SetWatch },
            { "cancel-watch", RiMCP.Watch.WatchService.CancelWatch },
            { "set-notifications", RiMCP.Watch.WatchService.SetNotifications },
            { "watches", RiMCP.Watch.WatchService.ListWatches },
            { "watch-events", RiMCP.Watch.WatchService.GetWatchEvents },
            { "set-pawn-assignment", PawnAssignmentCommandService.SetAssignment },
            { "designate-animal", AnimalCommandService.SetDesignation },
            { "designate-animals", AnimalCommandService.SetSpeciesDesignation },
            { "gravship", GravshipReadService.GetGravship },
            { "launch-gravship", GravshipService.Launch },
            { "land-gravship", GravshipService.Land },
            { "set-animal-training", AnimalCommandService.SetTraining },
            { "set-animal-settings", AnimalManagementService.SetAnimalSettings },
            { "auto-slaughter", AnimalManagementService.GetAutoSlaughter },
            { "set-auto-slaughter", AnimalManagementService.SetAutoSlaughter },
            { "set-pen", AnimalManagementService.SetPen },
            { "transporters", TransporterReadService.GetTransporters },
            { "rename-pawn", PawnIdentityService.RenamePawn },
            { "banish-pawn", PawnIdentityService.BanishPawn },
            { "growth-moment", GrowthMomentService.Choose },
            { "create-xenogerm", GeneAssemblerService.CreateXenogerm },
            { "start-ritual", RitualService.StartRitual },
            { "style-pawn", StylingService.StylePawn },
            { "use-permit", RoyaltyService.UsePermit },
            { "entities", EntityReadService.GetEntities },
            { "plans", PlanReadService.GetPlans },
            { "set-plan", PlanService.SetPlan },
            { "set-entity", EntityService.SetEntity },
            { "mech-groups", MechGroupReadService.GetMechGroups },
            { "set-mech-group", MechGroupService.SetMechGroup },
            { "load-transporters", TransporterService.LoadTransporters },
            { "launch-transporters", TransporterService.LaunchTransporters },
            { "set-research-current", ResearchCommandService.SetCurrent },
            { "set-game-speed", TimeCommandService.SetGameSpeed },
            { "advance-time", TimeCommandService.StartAdvance },
            { "get-advance", TimeCommandService.GetAdvance },
            { "get-operation", SessionCommandService.GetOperation },
            { "cancel-operation", SessionCommandService.CancelOperation },
            { "list-saves", SessionCommandService.ListSaves },
            { "save-game", SessionCommandService.SaveGame },
            { "load-game", SessionCommandService.LoadGame },
            { "leave-game", SessionCommandService.LeaveGame },
            { "list-scenarios", SetupCommandService.ListScenarios },
            { "get-setup", SetupCommandService.GetSetup },
            { "find-starting-sites", SetupCommandService.FindStartingSites },
            { "start-setup", SetupCommandService.StartSetup },
            { "cancel-setup", SetupCommandService.CancelSetup },
            { "setup-back", SetupCommandService.SetupBack },
            { "set-setup-storyteller", SetupCommandService.SetStoryteller },
            { "generate-world", SetupCommandService.GenerateWorld },
            { "choose-starting-site", SetupCommandService.ChooseStartingSite },
            { "set-setup-ideoligion", SetupCommandService.SetIdeoligion },
            { "edit-setup-ideoligion", SetupCommandService.EditIdeoligion },
            { "reform-ideoligion", SetupCommandService.ReformIdeoligion },
            { "set-starting-pawns", SetupCommandService.SetStartingPawns },
            { "start-game", SetupCommandService.StartGame },
            { "answer-confirmation", SetupCommandService.AnswerConfirmation },
            { "tools", ToolReadService.GetTools },
            { "access", (request, route) => ToolReadService.GetAccess(BridgeRuntime.Access) },
            { "agent-log", AgentLogReadService.GetLog }
        };

        // While RimWorld loads, saves, or changes games, the game may be half built, so only these
        // answer: they read the operation registry, not the game.
        private static readonly HashSet<string> AnswerWhileBusy = new HashSet<string> { "get-operation", "cancel-operation", "tools" };

        // While an operation holds the game unchanged (between a save and the leave or load after
        // it), changes are refused, except stopping or answering that operation.
        private static readonly HashSet<string> ChangeWhileHeld = new HashSet<string> { "cancel-operation", "answer-confirmation" };

        private static readonly BridgeRoute[] Routes = CreateRoutes();

        static BridgeRouter()
        {
            ToolManifest.Validate(Handlers.Keys);
        }

        public static BridgeResponse Handle(BridgeRequest bridgeRequest)
        {
            try
            {
                bool pathMatched = false;
                foreach (BridgeRoute route in Routes)
                {
                    RouteMatch match;
                    if (!route.TryMatchPath(bridgeRequest.Uri.AbsolutePath, out match))
                    {
                        continue;
                    }

                    pathMatched = true;
                    if (route.MethodMatches(bridgeRequest.Method))
                    {
                        return Logged(route) ? Recorded(route, bridgeRequest, match) : Dispatch(route, bridgeRequest, match);
                    }
                }

                return pathMatched ? BridgeResponse.Error(405, "Method not allowed for endpoint.") : BridgeResponse.Error(404, "Unknown endpoint.");
            }
            catch (BridgeException ex)
            {
                return BridgeResponse.Error(ex.StatusCode, ex.Message);
            }
            catch (Exception ex)
            {
                LogFailure(ex);
                return BridgeResponse.Error(500, ex.GetType().Name + ": " + ex.Message);
            }
        }

        // With the stack trace, once per kind of failure, so a player's bug report has it.
        internal static void LogFailure(Exception ex)
        {
            try
            {
                Verse.Log.WarningOnce("RimMCP: a request failed: " + ex, (ex.GetType().FullName + ex.Message).GetHashCode());
            }
            catch
            {
                // Logging must never fail the reply.
            }
        }

        // Calls that change the game go into the agent log, refused ones included.
        private static bool Logged(BridgeRoute route)
        {
            return route.Spec.Name != null && !route.MethodMatches("GET") && !Unlogged.Contains(route.Spec.Name);
        }

        private static readonly HashSet<string> Unlogged = new HashSet<string> { "find_starting_sites" };

        private static BridgeResponse Recorded(BridgeRoute route, BridgeRequest bridgeRequest, RouteMatch match)
        {
            AgentLog.Begin(route.Spec.Name, bridgeRequest.Client);
            BridgeResponse response;
            try
            {
                response = Dispatch(route, bridgeRequest, match);
            }
            catch (BridgeException ex)
            {
                AgentLog.End(ex.StatusCode, ex.Message, null);
                throw;
            }
            catch (Exception ex)
            {
                AgentLog.End(500, ex.GetType().Name + ": " + ex.Message, null);
                throw;
            }
            AgentLog.End(response.StatusCode, response.ErrorMessage, response.Changed);
            return response;
        }

        // A section the tool does not list is refused, not ignored, so the agent learns the right name.
        private static string IncludeRefusal(ToolSpec spec, BridgeRequest request)
        {
            List<string> asked = ReadRequest.FromUri(request.Uri).Include.ToList();
            if (asked.Count == 0 || spec.Name == null)
            {
                return null;
            }
            object value;
            Dictionary<string, object> properties = spec.InputSchema.TryGetValue("properties", out value) ? value as Dictionary<string, object> : null;
            Dictionary<string, object> include = properties != null && properties.TryGetValue("include", out value) ? value as Dictionary<string, object> : null;
            Dictionary<string, object> items = include != null && include.TryGetValue("items", out value) ? value as Dictionary<string, object> : null;
            string[] sections = items != null && items.TryGetValue("enum", out value) ? value as string[] ?? new string[0] : new string[0];
            if (sections.Length == 0)
            {
                return spec.Name + " takes no include.";
            }
            List<string> unknown = asked.Where(section => !sections.Contains(section, StringComparer.OrdinalIgnoreCase)).ToList();
            return unknown.Count == 0 ? null : spec.Name + " has no include section " + string.Join(", ", unknown.ToArray()) + "; it has " + string.Join(", ", sections) + ".";
        }

        private static BridgeResponse Dispatch(BridgeRoute route, BridgeRequest bridgeRequest, RouteMatch match)
        {
            AccessState access = BridgeRuntime.Access;
            if (!access.Enabled)
            {
                return BridgeResponse.Error(403, "RimMCP is disabled in its settings.");
            }
            if (!access.AllowsTool(route.Spec))
            {
                return BridgeResponse.Error(403, access.Allows(route.Spec.Group)
                    ? route.Spec.Name + " is turned off in RimMCP settings (access: " + AccessPresets.Label(access.Preset) + ")."
                    : (route.Spec.Name ?? route.Template) + " is disabled: the " + ToolGroups.Label(route.Spec.Group) + " group is off in RimMCP settings (access: " + AccessPresets.Label(access.Preset) + ").");
            }
            if (route.Spec.Name != null)
            {
                BridgeRuntime.CountCall(route.Spec.Name);
            }
            string unknownSection = route.MethodMatches("GET") ? IncludeRefusal(route.Spec, bridgeRequest) : null;
            if (unknownSection != null)
            {
                return BridgeResponse.Error(400, unknownSection);
            }
            if (!AnswerWhileBusy.Contains(route.Spec.HandlerId) && GameIsChanging())
            {
                Operation changing = OperationRunner.Active;
                return BridgeResponse.Error(503, "RimWorld is loading, saving, or changing games" + (changing == null ? "" : " (operation " + changing.Id + ", " + changing.Tool + ")") + ", so the game cannot be read or changed right now. Check progress with get_operation, then try again.");
            }
            if (!route.MethodMatches("GET"))
            {
                if (GameContext.InMultiplayer)
                {
                    return BridgeResponse.Error(409, "RimMCP does not change the game or control time during a Multiplayer session, so every player's game stays in sync. Reads still work.");
                }
                LoadGuardBody guard = CommandUtil.ReadBody<LoadGuardBody>(bridgeRequest);
                // A retry of a request already recorded gets its operation back: while that
                // operation holds the game, and after it loaded another game. The registry
                // refuses a requestId reused with other arguments.
                RequestRecord retried = OperationRunner.FindRequest(guard.RequestId);
                if (retried != null && retried.Tool != route.Spec.Name)
                {
                    retried = null;
                }
                Operation holding = OperationRunner.ProtectingGame ? OperationRunner.Active : null;
                if (holding != null && !ChangeWhileHeld.Contains(route.Spec.HandlerId) && (retried == null || retried.OperationId != holding.Id))
                {
                    return BridgeResponse.Error(409, "Operation " + holding.Id + " (" + holding.Tool + ") saved the colony and is about to replace the game, so the game is held unchanged until then. Check it with get_operation.");
                }
                string expected = guard.ExpectedLoadId;
                string loaded = GameContext.LoadId;
                if (expected != null && expected != loaded && retried == null)
                {
                    return BridgeResponse.Error(409, "This command expected load " + expected + ", but the loaded game is " + (loaded ?? "none") + ". Another save was loaded; read the colony again before acting.");
                }
            }
            return route.Handle(bridgeRequest, match);
        }

        private static bool GameIsChanging()
        {
            return OperationRunner.ReplacingGame || Verse.LongEventHandler.AnyEventNowOrWaiting;
        }

        [DataContract]
        private sealed class LoadGuardBody
        {
            [DataMember(Name = "expectedLoadId")]
            public string ExpectedLoadId { get; set; }

            [DataMember(Name = "requestId")]
            public string RequestId { get; set; }
        }

        // Routes are tried in this order and the first whose path matches answers, so a literal
        // segment must come before a {capture} at the same place: /v1/caravans/form before
        // /v1/caravans/{caravanId}. Sorting by specificity (stable, so the manifest order holds
        // otherwise) makes that true whatever order the manifest lists them in.
        private static BridgeRoute[] CreateRoutes()
        {
            return ToolManifest.All
                .Select(spec => BridgeRoute.Create(spec, Handlers[spec.HandlerId]))
                .OrderBy(route => route.Specificity, StringComparer.Ordinal)
                .ToArray();
        }

        // Pairs of routes, by tool name, where the earlier one's path template takes paths the
        // later one is written for, with the same method: the later can never answer.
        internal static List<string> Shadowed(IList<BridgeRoute> routes)
        {
            List<string> shadowed = new List<string>();
            for (int i = 0; i < routes.Count; i++)
            {
                for (int j = i + 1; j < routes.Count; j++)
                {
                    if (string.Equals(routes[i].Method, routes[j].Method, StringComparison.OrdinalIgnoreCase) && routes[i].Covers(routes[j]))
                    {
                        shadowed.Add((routes[j].Spec == null ? routes[j].Template : routes[j].Spec.Name) + " (" + routes[j].Template + ") is shadowed by " + (routes[i].Spec == null ? routes[i].Template : routes[i].Spec.Name) + " (" + routes[i].Template + ")");
                    }
                }
            }
            return shadowed;
        }

        internal static List<string> ShadowedInManifestOrder()
        {
            return Shadowed(ToolManifest.All.Select(spec => BridgeRoute.Create(spec, Handlers[spec.HandlerId])).ToList());
        }

        internal static List<string> ShadowedNow()
        {
            return Shadowed(Routes);
        }

    }
}
