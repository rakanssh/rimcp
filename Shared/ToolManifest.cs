#nullable disable
using System;
using System.Collections.Generic;
using System.Linq;

namespace RiMCP.Shared
{
    internal sealed class ToolSpec
    {
        public readonly string HandlerId;
        // Access group from ToolGroups; null for bridge routes that are always reachable.
        public readonly string Group;
        public readonly string Name;
        public readonly string Description;
        public readonly string Method;
        public readonly string PathTemplate;
        public readonly string[] QueryKeys;
        public readonly string[] BodyKeys;
        public readonly Dictionary<string, object> InputSchema;
        public readonly Dictionary<string, object> Annotations;
        public readonly bool ExposeAsMcp;

        public ToolSpec(string handlerId, string group, string name, string description, string method, string pathTemplate, string[] queryKeys, string[] bodyKeys, Dictionary<string, object> inputSchema, Dictionary<string, object> annotations, bool exposeAsMcp)
        {
            HandlerId = handlerId;
            Group = group;
            Name = name;
            Description = description;
            Method = method;
            PathTemplate = pathTemplate;
            QueryKeys = queryKeys ?? new string[0];
            BodyKeys = bodyKeys ?? new string[0];
            InputSchema = inputSchema ?? new Dictionary<string, object>();
            Annotations = annotations ?? new Dictionary<string, object>();
            ExposeAsMcp = exposeAsMcp;
        }

        public Dictionary<string, object> ToDto()
        {
            return J(
                F("handlerId", HandlerId),
                F("group", Group),
                F("name", Name),
                F("description", Description),
                F("method", Method),
                F("pathTemplate", PathTemplate),
                F("queryKeys", QueryKeys),
                F("bodyKeys", BodyKeys),
                F("inputSchema", InputSchema),
                F("annotations", Annotations),
                F("exposeAsMcp", ExposeAsMcp));
        }

        private static KeyValuePair<string, object> F(string name, object value)
        {
            return new KeyValuePair<string, object>(name, value);
        }

        private static Dictionary<string, object> J(params KeyValuePair<string, object>[] fields)
        {
            Dictionary<string, object> dto = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> field in fields)
            {
                dto[field.Key] = field.Value;
            }
            return dto;
        }
    }

    internal sealed class ToolProperty
    {
        public readonly string Name;
        public readonly Dictionary<string, object> Schema;

        public ToolProperty(string name, Dictionary<string, object> schema)
        {
            Name = name;
            Schema = schema;
        }
    }

    // Players enable tools by group. A tool added later inherits its group's setting.
    internal static class ToolGroups
    {
        public const string Observe = "observe";
        public const string Diagnostics = "diagnostics";
        public const string Time = "time";
        public const string Administration = "administration";
        public const string Orders = "orders";
        public const string PawnControl = "pawnControl";
        public const string Decisions = "decisions";
        public const string GameSettings = "gameSettings";
        public const string GameSetup = "gameSetup";

        public static readonly string[] All = { Observe, Diagnostics, Time, Administration, Orders, PawnControl, Decisions, GameSettings, GameSetup };

        public static string Label(string group)
        {
            switch (group)
            {
                case Observe: return "Observe";
                case Diagnostics: return "Diagnostics";
                case Time: return "Time";
                case Administration: return "Administration";
                case Orders: return "Orders";
                case PawnControl: return "Pawn control";
                case Decisions: return "Decisions";
                case GameSettings: return "Game settings";
                case GameSetup: return "Game setup";
                default: return group;
            }
        }

        public static string Description(string group)
        {
            switch (group)
            {
                case Observe: return "Read the colony, pawns, map, defs, and time status, and be told when things happen (watches and notifications).";
                case Diagnostics: return "Read loaded mods, the game log, and game options.";
                case Time: return "Pause, set the speed, and advance time.";
                case Administration: return "Change work priorities, assignments, policies, bills, surgery, zones and storage, research, animals, xenogerms, mech groups, and entity containment.";
                case Orders: return "Map orders: forbid, haul, cut, harvest, mine, deconstruct, paint, and cancel; animal designations; blueprints and plans; moving buildings; and caravans and transport pods.";
                case PawnControl: return "Draft pawns and give them direct orders: equip, wear, drop gear, move, attack, rescue, and tend; press their buttons, restyle them, and call royal aid.";
                case Decisions: return "Answer letters and quest offers: who joins the colony, what comes to it, and which rewards; trade with caravans and ships; and start rituals.";
                case GameSettings: return "Change the storyteller, difficulty, and global game options.";
                case GameSetup: return "Save, load, and leave games, and set up new ones. It can abandon a colony or overwrite a save, so only Full control includes it.";
                default: return "";
            }
        }
    }

    internal static class ToolManifest
    {
        public const string Version = "1";

        public static readonly string[] SharedReadKeys = { "mapId", "detail", "include", "limit", "cursor", "idsOnly" };

        private static readonly ToolSpec[] specs = Create();

        public static IEnumerable<ToolSpec> All
        {
            get { return specs; }
        }

        public static IEnumerable<ToolSpec> McpTools
        {
            get { return specs.Where(spec => spec.ExposeAsMcp); }
        }

        public static Dictionary<string, object> ToDto()
        {
            return J(
                F("manifestVersion", Version),
                F("tools", specs.Select(spec => spec.ToDto()).ToArray()));
        }

        public static void Validate(IEnumerable<string> knownHandlerIds)
        {
            List<string> errors = new List<string>();
            HashSet<string> names = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> routes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> handlers = knownHandlerIds == null
                ? null
                : new HashSet<string>(knownHandlerIds, StringComparer.Ordinal);

            foreach (ToolSpec spec in specs)
            {
                string routeKey = spec.Method + " " + spec.PathTemplate;
                if (!routes.Add(routeKey))
                {
                    errors.Add("Duplicate route " + routeKey);
                }
                if (handlers != null && !handlers.Contains(spec.HandlerId))
                {
                    errors.Add("Unknown handlerId " + spec.HandlerId + " for " + routeKey);
                }
                if (!spec.ExposeAsMcp)
                {
                    continue;
                }
                if (string.IsNullOrWhiteSpace(spec.Name))
                {
                    errors.Add("Missing MCP name for " + routeKey);
                }
                if (!ToolGroups.All.Contains(spec.Group))
                {
                    errors.Add("Unknown access group '" + spec.Group + "' for " + spec.Name);
                }
                else if (!names.Add(spec.Name))
                {
                    errors.Add("Duplicate MCP tool " + spec.Name);
                }
                foreach (string capture in PathCaptures(spec.PathTemplate))
                {
                    if (!SchemaHasProperty(spec.InputSchema, capture))
                    {
                        errors.Add("Path capture {" + capture + "} is missing from input schema for " + spec.Name);
                    }
                }
            }

            if (errors.Count > 0)
            {
                throw new InvalidOperationException("Invalid RimMCP tool manifest: " + string.Join("; ", errors.ToArray()));
            }
        }

        private static ToolSpec[] Create()
        {
            return new[]
            {
                Get(ToolGroups.Observe, "game-context", "get_game_context", "Start here: the current map and map ids, time, pause and speed, storyteller, difficulty, expansions, and versions (game, RimMCP, and the build target, with a note on a mismatch). agentReference is the path of the game-rules reference for agents. include=[\"mods\"] lists every mod.", "/v1/game-context", Input(MapId(), Include("mods"))),
                Get(ToolGroups.Diagnostics, "mods", "list_mods", "Loaded mods in load order (positions from 0), or scope=installed for every installed mod, with the game version, pending changes, and the game's warnings about the mod list.", "/v1/mods", Input(Limit(), Cursor(), IdsOnly(),Prop("scope", EnumString("Mod inventory to inspect. Defaults to loaded.", "loaded", "installed")), Prop("query", Str("Optional search text for mod name or package id."))), "scope", "query"),
                Get(ToolGroups.Diagnostics, "mod", "get_mod", "One mod's metadata, dependencies, compatibility, assemblies, and settings panel names (not its settings values).", "/v1/mods/{packageId}", RequiredOnly(Prop("packageId", Str("Exact package id from list_mods, preserving any suffix distinguishing local and Workshop copies.")))),
                Get(ToolGroups.Diagnostics, "game-log", "get_game_log", "Recent in-game log entries, newest first (not the full Player.log). include=[\"stackTrace\"] or detail=full adds stack traces. The cursor is an offset into the current history.", "/v1/debug/log", Input(Detail(), Include("stackTrace"), Limit(), Cursor(), Prop("level",EnumString("Severity filter. Defaults to all.", "all", "message", "warning", "error")), Prop("query", Str("Optional case-insensitive search in messages and stack traces."))), "level", "query"),
                Get(ToolGroups.Diagnostics, "game-settings", "get_game_settings", "Global game options and the colony's storyteller and difficulty, with the choices. Global options work without a colony.", "/v1/settings", RequiredOnly()),
                Put(ToolGroups.GameSettings, "set-game-settings", "set_game_settings", "Change global options or the colony's storyteller or difficulty preset; only the fields given change. Changing only the storyteller keeps a custom difficulty.", "/v1/settings", GameSettingsInput(), IdempotentMutation(), Body("storytellerDefName", "difficultyDefName", "runInBackground", "pauseOnLoad", "automaticPauseMode", "autosaveIntervalDays", "volumeMaster", "volumeMusic", "learningHelper", "dismissLesson")),
                Get(ToolGroups.Observe, "colony-status", "get_colony_status", "Colony dashboard: top risks, each naming its culprits with ids and a drill-down hint (bills that cannot run, broken-down buildings, food rotting in warm storage, a freezer not cold and why, Patient or Firefighter work set low, no doctor), and food: stored meals and nutrition, daily use, days left and trend. daysLeft counts stored food only, as the Low food alert does; outsideStorageNutrition and daysLeftWithOutsideStorage add fresh, unforbidden, reachable food lying outside storage, and lowFood names where it lies and whether the storage that takes it has room.", "/v1/colony-status", Input(MapId())),
                Get(ToolGroups.Observe, "pawns", "list_pawns", "Pawns by filter (designated: only pawns with a Hunt, Tame or other mark). guests adds visitor groups with purpose, goodwill and trade goods. include=[\"assignments\"] adds Assign-tab settings, what each owns, and a prisoner's recruitment. wildAnimals with groupBy=species sums wildlife by species.", "/v1/pawns", Input(MapId(), Detail(), Include(PawnSections.Concat(new[] { "assignmentOptions" }).ToArray()), Limit(), Cursor(), IdsOnly(), Prop("filter", PawnFilter()), Prop("groupBy", EnumString("With filter=wildAnimals: species gives one entry per species instead of per animal.", "species"))), "filter", "groupBy"),
                Get(ToolGroups.Observe, "pawn", "get_pawn", "One pawn: needs, mood, health (each lowered capacity with its cause; why a downed pawn is down), skills and traits. A colony pawn being carried or inside a container on the map is found too, with held (carriedBy or heldIn, and where). include adds thoughts (the Needs tab's mood list), work, assignments, training, gear, relations or royalty; detail=full adds them all.", "/v1/pawns/{id}", Required(Prop("id", Str("Pawn ThingID or load id.")), MapId(), Prop("detail", EnumString("Defaults to normal; full adds every include section.", "summary", "normal", "full")), Include(PawnSections))),
                Get(ToolGroups.Observe, "resources", "list_resources", "Map resources by def, with food, medicine, stacks, forbidden, roof and rot; count is all on the map, stored what is in stockpiles and shelves (what the Low food and Low medicine alerts count). Fogged items are hidden.", "/v1/resources", Input(MapId(), Detail(), Limit(), Cursor(), IdsOnly())),
                Get(ToolGroups.Observe, "things", "find_things", "Find haulable items with id, position, count, forbidden and storage; filth=true finds filth instead, with its cleanliness, whether it is in the Home area (cleaners clean only there) and reachable, and its room. Filter by def, category, excludeCategory (with its subcategories), label, forbidden, inStorage, or distance from x,z (sorted nearest first). Unexplored areas are not searched.", "/v1/things", Input(MapId(), Detail(), Limit(), Cursor(), IdsOnly(),Prop("def", Str("Exact ThingDef defName, such as Steel or MealSimple.")), Prop("filth", Bool("List filth instead of items; def, query, x, z and radius still filter.")), Prop("category", Str("ThingCategoryDef defName, such as Foods, Medicine, Weapons, or ResourcesRaw.")), Prop("excludeCategory", J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "ThingCategoryDef defNames to leave out, subcategories included."))), Prop("query", Str("Text to find in the item label or defName.")), Prop("forbidden", Bool("Only forbidden (true) or only allowed (false) items.")), Prop("inStorage", Bool("Only items in storage that accepts them (true), or only items outside it (false).")), Prop("x", Int("Search centre x.", 0, 1000)), Prop("z", Int("Search centre z.", 0, 1000)), Prop("radius", Int("Search radius in cells around x and z.", 1, 500))), "def", "category", "excludeCategory", "query", "forbidden", "inStorage", "x", "z", "radius", "filth"),
                Get(ToolGroups.Observe, "map-view", "get_map_view", "A character map, one character per cell, rows[0] the north edge: pawns (colonists in capitals, named in the legend), buildings, trees, items, zones, water. Defaults to 32x32 around the colonists, at most 40x40; layers adds roof, designation or terrain grids; terrain gives each cell's terrain def with its cleanliness, beauty, path cost and whether it is a floor.", "/v1/map/view", InputWithOptionalMap(true, new string[0], Prop("x", Int("West edge of the view.", 0, 1000)), Prop("z", Int("South edge of the view.", 0, 1000)), Prop("width", Int("Columns, 1 to 40. Defaults to 32.", 1, 40)), Prop("height", Int("Rows, 1 to 40. Defaults to 32.", 1, 40)), Prop("layers", J(F("type", "array"), F("items", EnumString("Extra layer.", "roof", "designations", "terrain")), F("description", "Extra grids to include.")))), "x", "z", "width", "height", "layers"),
                Get(ToolGroups.Observe, "mineables", "find_mineables", "Mineable ore on explored cells, by def with its yield, in clusters (rect, cells, total yield, how many designated, distance), nearest first; includeRock adds plain rock. Mine with designate kind=mine and the rect, or defName with allMap.", "/v1/mineables", Input(MapId(), Prop("defName", Str("Only this mineable ThingDef, such as MineableSteel.")), Prop("x", Int("Measure distance from this cell's x.", 0, 1000)), Prop("z", Int("Measure distance from this cell's z.", 0, 1000)), Prop("includeRock", Bool("Also count plain rock types."))), "defName", "x", "z", "includeRock"),
                Get(ToolGroups.Observe, "check-reachable", "check_reachable", "Whether colonists can reach a thing (targetId) or cell (x,z), which cannot, and with pawnId whether that pawn can, safely or not; room gives the room there and its doors with each side's reach. Uses the game's own reachability.", "/v1/reachable", Input(MapId(), Prop("targetId", Str("A thing's ThingID or load id.")), Prop("x", Int("Cell x.", 0, 1000)), Prop("z", Int("Cell z.", 0, 1000)), Prop("pawnId", Str("Optional: a pawn to check."))), "targetId", "x", "z", "pawnId"),
                Get(ToolGroups.Observe, "check-placement", "check_placement", "Whether a building or floor fits at x,z, or where it fits in an area up to 20x20, with the game's build checks: positions, rejections by reason, cost and blockers. At one position: layout warnings (doors), a cooler's sides, a turbine's wind path, and power wiring. Changes nothing.", "/v1/placement", InputWithOptionalMap(true, new[] { "def", "x", "z" }, Prop("def", Str("Building or floor defName, such as Campfire, FueledStove, Wall, WoodPlankFloor, or with DLCs a bridge or substructure.")), Prop("stuff", Str("Material defName for buildings made from one, such as WoodLog or Steel. Defaults to the game's choice.")), Prop("rotation", EnumString("Facing. Defaults to the building's usual facing.", "north", "east", "south", "west")), Prop("x", Int("Position x, or the west edge of the positions to check.", 0, 1000)), Prop("z", Int("Position z, or the south edge of the positions to check.", 0, 1000)), Prop("width", Int("Positions to check west to east, 1 to 20. Defaults to 1.", 1, 20)), Prop("height", Int("Positions to check south to north, 1 to 20. Defaults to 1.", 1, 20))), "def", "stuff", "rotation", "x", "z", "width", "height"),
                Get(ToolGroups.Observe, "work", "list_work", "Work priorities as the Work tab shows them, with each pawn's job and draft state: columns in the game's order, 1 to 4, 0 off, null where it cannot. workOrder is the order a pawn looks for work; urgentFirst the emergency work it takes first. detail=normal names each work type.", "/v1/work", Input(MapId(), Detail(), Include("schedule"), Limit(), Cursor())),
                Get(ToolGroups.Observe, "production", "list_production", "Production bills, each with a state (active, suspended, done, paused, or targetReached) and, when active, what blocks it: missingIngredients, ingredientsReserved (enough only counting items another job holds now), noWorker, needsFuel, or workbenchUnusable. detail=normal adds the usable ingredients needed and available (every usable item the bill may take, in reach and radius); oneKind means one craft takes each ingredient from a single kind, and mostOfOneKind is the most of any one kind (each corpse species is its own kind).", "/v1/production", Input(MapId(), Detail(), Limit(), Cursor())),
                Get(ToolGroups.Observe, "bill", "get_bill", "One bill by id: state, blockers, and the usable ingredients it needs and has (allowed, unforbidden, in its radius, reachable).", "/v1/bills/{id}", Required(Prop("id", Str("Bill id returned by list_production.")), MapId())),
                Put(ToolGroups.Administration, "set-bill", "set_bill", "Update, delete, or move (to position, 0 at the top) a bill by id, as the bill window does: repeat, store, skill, radius, ingredient filter (as set_storage), who may do it, and what a TargetCount bill counts (with default counting, a stackable counts only stored and carried items, as the game does). get_bill shows the current settings.", "/v1/bills/{id}", SetBillInput(), IdempotentDestructiveMutation(), Body("mapId", "mode", "position", "suspended", "repeatModeDefName", "repeatCount", "targetCount", "pauseWhenSatisfied", "unpauseWhenYouHave", "ingredientSearchRadius", "allowedSkillMin", "allowedSkillMax", "storeModeDefName", "storeZoneId", "ingredientAllowAll", "ingredientDisallowAll", "ingredientAllow", "ingredientDisallow", "worker", "countEquipped", "countTainted", "countHitPointsMin", "countHitPointsMax", "countQualityMin", "countQualityMax", "countLimitToAllowedStuff", "countZoneId", "requestId")),
                Get(ToolGroups.Observe, "workshops", "list_workshops", "Workbenches that take bills, with bill and recipe counts. include=[\"recipes\"] or detail=full adds the recipes that can be added.", "/v1/workshops", Input(MapId(), Detail(), Include("recipes"), Limit(), Cursor())),
                Get(ToolGroups.Observe, "workshop", "get_workshop", "Get one workshop by ThingID or load id, including current bills and available recipes that can be added at that bench.", "/v1/workshops/{id}", Required(Prop("id", Str("Workshop ThingID or load id from list_workshops.")), MapId())),
                Post(ToolGroups.Administration, "add-bill-to-workshop", "add_bill_to_workshop", "Add a bill for a recipe; duplicates are allowed. The settings are set_bill's. As in game, it does the recipe once unless repeatModeDefName is Forever, or TargetCount with targetCount. search_defs lists bill mode defs; list_zones gives stockpile ids for SpecificStockpile.", "/v1/workshops/{workshopId}/bills", AddBillToWorkshopInput(), AdditiveMutation(), Body("mapId", "recipeDefName", "suspended", "repeatModeDefName", "repeatCount", "targetCount", "pauseWhenSatisfied", "unpauseWhenYouHave", "ingredientSearchRadius", "allowedSkillMin", "allowedSkillMax", "storeModeDefName", "storeZoneId", "ingredientAllowAll", "ingredientDisallowAll", "ingredientAllow", "ingredientDisallow", "worker", "countEquipped", "countTainted", "countHitPointsMin", "countHitPointsMax", "countQualityMin", "countQualityMax", "countLimitToAllowedStuff", "countZoneId", "requestId")),
                Get(ToolGroups.Observe, "zones", "list_zones", "Stockpiles, growing zones and allowed areas. A stockpile gives priority and what it accepts by top category (all, some, none). A growing zone's harvest splits ripe plants (growers take them) from harvestableEarly (only a Harvest designation takes them), with yields and days to ripen.", "/v1/zones", Input(MapId(), Detail(), Limit(), Cursor())),
                Get(ToolGroups.Observe, "zone", "get_zone", "One zone or area by id. A stockpile gives priority, what it accepts, and what it holds by def, with days until the soonest stack rots. A growing zone gives its crop, growth and harvest as list_zones does. include=[\"cells\"] lists up to 200 cells.", "/v1/zones/{id}", Required(Prop("id", Str("Zone id returned by list_zones.")), MapId(), Include("cells"))),
                Get(ToolGroups.Observe, "environment", "get_environment", "Weather, season, conditions, hazards, and enclosed rooms with role, size, unroofed cells, temperature, storage, the coolers that cool them, and stored food rotting there. On an Odyssey vacuum map, each room's vacuum and airtightness. Rooms open to the outdoors or fogged are left out; get_room gives one room's stats and what makes its cleanliness.", "/v1/environment", Input(MapId(), Limit(), Cursor())),
                Get(ToolGroups.Observe, "room", "get_room", "One room as the game's room readout shows it: impressiveness, wealth, space, beauty, cleanliness and the rest, each with its score and stage, starred (forRole) when its role cares. cleanliness adds what makes it up: filth (each with cleanliness, Home area and reachability), floors by terrain, and other things, so you can tell cleaning from laying a floor.", "/v1/room", InputWithOptionalMap(true, new string[0], Prop("roomId", Str("A room id from get_environment, or give x and z.")), Prop("x", Int("A cell in the room.", 0, 1000)), Prop("z", Int("A cell in the room.", 0, 1000))), "roomId", "x", "z"),
                Get(ToolGroups.Observe, "power", "get_power", "Get power grid, stored energy, generation/consumption, and powered component context. include=[\"conduits\"] gives each grid's transmitter cells (conduits and buildings that carry power) as compact runs along x, such as \"126-131,118\": far cheaper than list_buildings category=Conduit.", "/v1/power", Input(MapId(), Detail(), Include("conduits"), Limit(), Cursor())),
                Get(ToolGroups.Observe, "threats", "list_threats", "Active threats: hostiles, manhunters, predators hunting the colony's people or animals, and fires. Fogged ones are hidden.", "/v1/threats", Input(MapId(), Detail(), Limit(), Cursor())),
                Get(ToolGroups.Observe, "research", "get_research", "Current research, what stops it (noProject, missingResearchBench, or noResearcher), and paged projects; availableOnly lists those that can start now.", "/v1/research", Input(Detail(), Limit(), Cursor(), Prop("availableOnly",Bool("Only projects that can be started now. Needs a loaded colony."))), "availableOnly"),
                Get(ToolGroups.Observe, "ideoligions", "list_ideoligions", "Ideoligions with identity, memes, culture, and mode flags; active=false and an empty list without Ideology.", "/v1/ideoligions", Input()),
                Get(ToolGroups.Observe, "ideoligion", "get_ideoligion", "One ideoligion by id from list_ideoligions, with description and precepts. For the colony's own: each role's holder, requirements, eligible members and apparel; each ritual's timing, roles, what can host it (hostedBy, buildingDefs) with placement requirements, and the buildings that can start it now or why not.", "/v1/ideoligions/{id}", Required(Prop("id", Str("Ideoligion id returned by list_ideoligions.")))),
                Get(ToolGroups.Observe, "quests", "list_quests", "Quests as the Quests tab lists them; tab picks available, active or historical. An available quest shows canAccept or why not, expiry, rewardChoices and the colonists who can accept it; an accepted one its accepter and reward. detail=normal adds what the tab's panel shows: the description and its descriptionParts, timeLimits (an ongoing quest's countdowns, with ticksLeft), lookTargets and selectTargets (pawn, thing or world object ids, tile, and for a world object travel days from the colony), involved factions and hyperlinks. Quest parts are not listed: the tab does not show them.", "/v1/quests", Input(Detail(), Limit(), Cursor(), Prop("tab",EnumString("Quests tab. Defaults to all three.", "available", "active", "historical"))), "tab"),
                Post(ToolGroups.Decisions, "answer-letter", "answer_letter", "Answer a letter waiting (letterId) as its dialog does, by option and revision from get_events; refused if its options changed since. dismiss: true dismisses it where the game allows. Shown in game. If the answer leads to another question, dialogs has it for answer_dialog.", "/v1/letters/{letterId}/answer", AnswerLetterInput(), Mutation(false, true), Body("option", "revision", "dismiss", "requestId")),
                Post(ToolGroups.Decisions, "tell-player", "tell_player", "Tell the player something in game in your own words: a plan, a warning, something to look at. A message labelled as yours; attention=true sends a letter, which may pause. Up to 280 characters, one every 10 seconds, 3 letters a day.", "/v1/notes", TellPlayerInput(), Mutation(false, false), Body("text", "about", "x", "z", "attention", "requestId")),
                Post(ToolGroups.Observe, "set-watch", "set_watch", "Be told when something happens instead of polling. A watch is a subject (kind with id, defName, text or x,z), field, op and value; holdHours waits until it has held; mode once or repeat. An impossible condition is refused with the valid fields. Every load drops all watches.", "/v1/watches", SetWatchInput(), Mutation(false, false), Body("mapId", "requestId", "kind", "id", "defName", "text", "x", "z", "field", "op", "value", "holdHours", "mode", "minGapHours", "label")),
                Post(ToolGroups.Observe, "set-notifications", "set_notifications", "Choose which letters, messages and alerts the watch log writes with no watch set, and minSeverity (low to critical, from the letter's pause mode, message type or alert priority; a letter that expires always passes). Alert flapping filters: alertHoldMinutes, criticalBypassesHold, alertGapMinutes; rawAlerts writes every change. Returns the settings and notTold.", "/v1/watches/notifications", Input(Prop("letters", Bool("Write a line for each letter.")), Prop("messages", Bool("Write a line for each on-screen message and each repeat.")), Prop("alerts", Bool("Write a line when an alert appears, clears or changes.")), Prop("minSeverity", EnumString("Leave out lines below this severity.", "low", "medium", "high", "critical")), Prop("alertHoldMinutes", Int("Game minutes an alert must show before it is written; 0 at once.", 0, 1440)), Prop("alertGapMinutes", Int("Game minutes within which an alert back after clearing counts as flapping; 0 off.", 0, 1440)), Prop("criticalBypassesHold", Bool("Write critical alerts at once, without the hold.")), Prop("rawAlerts", Bool("Write every alert add and removal, unfiltered."))), IdempotentMutation(), Body("letters", "messages", "alerts", "minSeverity", "alertHoldMinutes", "alertGapMinutes", "criticalBypassesHold", "rawAlerts")),
                Post(ToolGroups.Observe, "cancel-watch", "cancel_watch", "Cancel a watch by id.", "/v1/watches/{watchId}/cancel", Required(Prop("watchId", Str("Watch id from set_watch or list_watches."))), IdempotentMutation(), Body()),
                Post(ToolGroups.Decisions, "respond-to-quest", "respond_to_quest", "Accept a quest offer as the Quests tab does (reward by index for rewardChoices; accepter when one is needed), or dismiss or restore a quest. A question the game asks first comes back for answer_dialog.", "/v1/quests/{questId}/response", RespondToQuestInput(), Mutation(false, true), Body("action", "reward", "accepter", "requestId")),
                Post(ToolGroups.Observe, "answer-dialog", "answer_dialog", "Answer a dialog from get_events (interactionId), opened by an agent's call or by the game, by page and option id as a click does; cancel=true closes it as Escape does. Refused once that page is no longer showing.", "/v1/interactions/{interactionId}/answer", AnswerDialogInput(), Mutation(false, true), Body("page", "option", "value", "cancel", "aimId", "aimX", "aimZ", "requestId")),
                Post(ToolGroups.Administration, "assign-owner", "assign_owner", "Assign a pawn to a bed, throne, or other building with owners, or unassign one, with the Assign dialog's checks (who it takes, bed size and kind, ideoligion). Assigning to a full bed replaces an owner, as in game; unassigned lists who lost it.", "/v1/buildings/{buildingId}/owners", AssignOwnerInput(), Mutation(false, true), Body("mapId", "pawnId", "action", "requestId")),
                Get(ToolGroups.Observe, "pawn-actions", "list_pawn_actions", "The right-click menu a pawn gets on a thing (targetId) or cell (x,z), as the game builds it: each option's id, text, disabled reason and origin; whyNoOptions explains an empty menu. On a drug, ifTaken says what taking it would do to this pawn.", "/v1/pawns/{pawnId}/actions", InputWithOptionalMap(true, new[] { "pawnId" }, Prop("pawnId", Str("Pawn ThingID or load id.")), Prop("targetId", Str("A thing's or pawn's ThingID or load id.")), Prop("x", Int("Cell x.", 0, 1000)), Prop("z", Int("Cell z.", 0, 1000))), "targetId", "x", "z"),
                Post(ToolGroups.PawnControl, "choose-pawn-action", "choose_pawn_action", "Choose an option from list_pawn_actions (its revision and option, same target) as a click does; refused if the menu changed. An option that asks for a target takes aimId or aimX,aimZ; dialogs has any question that follows.", "/v1/pawns/{pawnId}/actions", ChoosePawnActionInput(), Mutation(false, true), Body("mapId", "targetId", "x", "z", "revision", "option", "aimId", "aimX", "aimZ", "requestId")),
                Get(ToolGroups.Observe, "gizmos", "list_gizmos", "The buttons a building or pawn (thingId) shows when selected: id, label, kind (toggle with on, action, or target with what it takes), disabledReason, origin, unsupported with why, and the tool that presses it. detail=normal adds descriptions.", "/v1/things/{thingId}/gizmos", InputWithOptionalMap(true, new[] { "thingId" }, Prop("thingId", Str("The building's or pawn's ThingID or load id.")), Prop("detail", EnumString("Defaults to summary; normal adds descriptions and each button's tool.", "summary", "normal", "full")), Limit(), Cursor())),
                Post(ToolGroups.Administration, "set-building-toggle", "set_building_toggle", "Turn a building toggle from list_gizmos on or off (gizmo, revision, on): power switch, door held open, medical bed, hold fire. targetTempC sets a cooler's or heater's target. bedFor sets a bed for colonists, prisoners or slaves; the game's question comes back in dialogs.", "/v1/buildings/{buildingId}/toggles", SetBuildingToggleInput(), IdempotentMutation(), Body("mapId", "gizmo", "revision", "on", "bedFor", "targetTempC", "requestId")),
                Post(ToolGroups.PawnControl, "use-gizmo", "use_gizmo", "Press a button from list_gizmos (gizmo, revision) as a click does: an action, a toggle (on), or a target button with targetId or x,z (and destination for a second target), checked by the button's own rules. dialogs has any question that follows.", "/v1/things/{thingId}/gizmos", UseGizmoInput(), Mutation(false, true), Body("mapId", "gizmo", "revision", "on", "targetId", "x", "z", "destinationId", "destinationX", "destinationZ", "requestId")),
                Get(ToolGroups.Observe, "events", "get_events", "What the game is telling the player: alerts with culprits, letters waiting with their options, messages on screen now, the History tab's letters and messages (since: the cursor from the last call), and open dialogs for answer_dialog. detail=normal adds alert explanations and letter texts.", "/v1/events", ObjectSchema(J(F("since", Str("history.cursor from the previous call.")), F("limit", Int("History entries; defaults to 20.", 1, 100)), F("detail", EnumString("Defaults to summary.", "summary", "normal", "full")))), "since"),
                Get(ToolGroups.Observe, "watches", "list_watches", "The watches set, each with its condition, value now, hold and fire counts; eventsFile to tail (filter it line-buffered), statusFile, and skillFile, the rimcp-events skill on reading them; the cursor for list_watch_events; the fields each kind can watch; and which notification lines are written.", "/v1/watches", Input(Prop("detail", EnumString("Defaults to summary; normal adds the fields each kind can watch.", "summary", "normal", "full")), Include("fields"), Limit(), Cursor())),
                Get(ToolGroups.Observe, "watch-events", "list_watch_events", "The watch log's lines after since (cursor from the last call), oldest first: fired watches, lifecycle lines, and letter, message and alert lines, as eventsFile has them, for a client that cannot tail a file. reset means since is too old; the last 500 lines are kept.", "/v1/watches/events", Input(Prop("since", Int("cursor from the previous call; 0 for all kept.", 0, int.MaxValue)), Prop("session", Str("session from the previous call.")), Limit()), "since", "session"),
                Get(ToolGroups.Observe, "buildings", "list_buildings", "Colony buildings, compact, with rotation, owners and a bed's room. category filters (production, power, bed, storage, or a defName substring). detail=normal adds power (and why it is off), fuel, brokenDown with what a repair needs, bills and cooler sides; include=[\"construction\"] lists blueprints and frames with what blocks them.", "/v1/buildings", Input(MapId(), Detail(), Include("contents", "construction"), Limit(), Cursor(), Prop("category", BuildingCategory())), "category"),
                Get(ToolGroups.Observe, "building", "get_building", "One building, blueprint or frame by id: rotation, size, power and why it is off, brokenDown and who can repair it, fuel, bills, contents, owners, the inspect pane's lines, a cooler's sides, a turbine's wind path, and a turret's gun, fuel and activation. aimId or aimX,aimZ judges a shot there.", "/v1/buildings/{id}", Required(Prop("id", Str("Building ThingID or load id from list_buildings.")), MapId(), Prop("aimId", Str("For a turret: a target thing or pawn to judge a shot at.")), Prop("aimX", Int("For a turret: a target cell's x.", 0, 1000)), Prop("aimZ", Int("For a turret: a target cell's z.", 0, 1000))), "aimId", "aimX", "aimZ"),
                Get(ToolGroups.Observe, "world", "list_world", "List world-level context: factions and world objects. include=[\"travel\"] adds each object's travel estimate from the colony: days as the world route planner gives them for an average caravan on foot, and path length in tiles.", "/v1/world", Input(Limit(), Cursor(), Include("travel"))),
                Get(ToolGroups.Observe, "defs-search", "search_defs", "Search loaded defs by kind (any Def type without the Def suffix, aliases such as research, or all), query, and category. sourceMod is the defining mod, not later patchers.", "/v1/defs/search", Input(Limit(), Cursor(), Prop("kind",DefKind()), Prop("query", Str("Search text for defName, label, or description.")), Prop("category", Str("Optional category filter."))), "kind", "query", "category"),
                Get(ToolGroups.Observe, "def", "get_def", "One def by defName (optionally of a kind): a recipe's benches, research and skills; a building's recipes; a thing's madeBy. A drug with pawnId gives ifTakenBy: what one dose would do to that pawn (downed or not, capacities, addiction, overdose, mood).", "/v1/defs/{defName}", Required(Prop("defName", Str("Def name to retrieve.")), Prop("kind", DefKind()), Prop("pawnId", Str("For a drug or other ingestible that gives hediffs: preview one dose for this pawn (ifTakenBy).")), MapId()), "kind", "pawnId"),
                Put(ToolGroups.PawnControl, "set-pawn-drafted", "set_pawn_drafted", "Draft or undraft one player-controlled pawn by ThingID or load id.", "/v1/pawns/{pawnId}/drafted", RequiredWithMap(Prop("pawnId", Str("Pawn ThingID or load id.")), Prop("drafted", Bool("Whether the pawn should be drafted."))), IdempotentMutation(), Body("mapId", "drafted")),
                Put(ToolGroups.Administration, "set-pawn-work-priority", "set_pawn_work_priority", "Set a player pawn's priority for a work type: 0 disables it, 1 is highest, 4 lowest.", "/v1/pawns/{pawnId}/work/{workTypeDefName}", RequiredWithMap(Prop("pawnId", Str("Pawn ThingID or load id.")), Prop("workTypeDefName", Str("WorkTypeDef defName.")), Prop("priority", Int("Priority from 0 to 4.", 0, 4))), IdempotentMutation(), Body("mapId", "priority")),
                Post(ToolGroups.Administration, "set-work-priorities", "set_work_priorities", "Set work priorities for several pawns at once, as the Work tab does: each change gives pawnIds, workTypes and a priority (0 off, 1 to 4), a later change winning. All are checked first; any refusal applies nothing. A priority other than 0 or 3 turns on manual priorities.", "/v1/work/priorities", WorkPrioritiesInput(), Mutation(false, false), Body("mapId", "requestId", "changes")),
                Put(ToolGroups.Administration, "set-pawn-assignment", "set_pawn_assignment", "Set one Assign-tab setting: schedule, policy, medical care, self-tend, hostility response, allowed area, carried medicine, or a prisoner's or slave's interaction mode, with the tabs' rules and warnings. list_pawns include=[\"assignmentOptions\"] lists the choices.", "/v1/pawns/{pawnId}/assignments/{assignmentKind}", PawnAssignmentInput(), IdempotentMutation(), Body("mapId", "assignments", "policyKind", "policyId", "care", "enabled", "mode", "areaId", "count", "medicineDefName", "interactionModeDefName", "confirm")),
                Get(ToolGroups.Observe, "gravship", "get_gravship", "The colony's gravships (Odyssey) as the pilot console shows them: can it launch and why not, fuel, range (in tiles of the layer it is on; orbit's range factor of 20 makes it far shorter there), cooldown, pilots, and who a launch leaves behind. tile previews a destination; suggest lists accepted ones; flight follows a launch to landing.", "/v1/gravship", Input(MapId(), Detail(), Prop("tile", Str("A destination tile as list_world gives it.")), Prop("engineId", Str("A grav engine's id, when the map has more than one.")), Prop("suggest", Bool("Also list a few destinations the tile picker would accept, nearest first."))), "tile", "engineId", "suggest"),
                Post(ToolGroups.Orders, "launch-gravship", "launch_gravship", "Launch a gravship to a world tile. Without confirm=true it previews every check and the steps; nothing changes. With confirm=true it starts the launch ritual (pilot, copilot, crew); the game's confirmations come to answer_dialog. Irreversible once it takes off.", "/v1/gravship/launch", Input(new[] { "tile", "pilotId" }, MapId(), Prop("tile", Str("Destination tile, such as 1234,0.")), Prop("pilotId", Str("The pilot colonist.")), Prop("copilotId", Str("An optional copilot.")), Prop("crew", StrArray("Colonists who board as the ritual's spectators; default every colonist on the map. Crew adds launch quality only up to 5. Colonists outside the ritual and off the ship stay behind.")), Prop("engineId", Str("The grav engine, when the map has more than one.")), Prop("consoleId", Str("The pilot console, when the ship has more than one.")), Prop("boardAnimals", Bool("Colony animals board (default true).")), Prop("boardMechs", Bool("Colony mechs board (default true).")), Prop("visitorsLeave", Bool("Visitors are made to leave (default true).")), Prop("confirm", Bool("Start the launch; without it, a preview.")), Prop("requestId", SafeRetry())), Mutation(true, true), Body("mapId", "tile", "pilotId", "copilotId", "crew", "engineId", "consoleId", "boardAnimals", "boardMechs", "visitorsLeave", "confirm", "requestId")),
                Post(ToolGroups.Orders, "land-gravship", "land_gravship", "Place an arriving gravship's landing area (x,z root cell and rotation, with the Move button's checks) and land with confirm=true, or abort=true for the game's abort question. get_gravship flight.landing shows the area and valid spots.", "/v1/gravship/landing", Input(Prop("x", Int("Root cell x.", 0, 1000)), Prop("z", Int("Root cell z.", 0, 1000)), Prop("rotation", EnumString("The ship's facing.", "north", "east", "south", "west")), Prop("confirm", Bool("Land at the placed area.")), Prop("abort", Bool("Ask to abort the landing.")), Prop("requestId", SafeRetry())), Mutation(true, true), Body("x", "z", "rotation", "confirm", "abort", "requestId")),
                Post(ToolGroups.Orders, "designate-animals", "designate_animals", "Mark wild animals of one species to hunt or tame (or none to clear), nearest first, with the designators' warnings: species from list_pawns groupBy=species, count, near (colony, x,z, or a pawn id), adults only. Returns those marked and any refused.", "/v1/animals/designations", Input(new[] { "species", "action" }, MapId(), Prop("species", Str("Species defName or label.")), Prop("action", EnumString("What to mark them for.", "hunt", "tame", "none")), Prop("count", Int("How many to mark.", 1, 500)), Prop("near", Str("colony, a cell x,z, or a pawn id: the nearest are marked first.")), Prop("adults", Bool("Only adults.")), Prop("requestId", SafeRetry())), IdempotentMutation(), Body("mapId", "species", "action", "count", "near", "adults", "requestId")),
                Put(ToolGroups.Orders, "designate-animal", "designate_animal", "Set or clear one animal's hunt, tame, or slaughter designation. list_pawns shows designations, and filter=designated lists the marked pawns.", "/v1/animals/{pawnId}/designation", RequiredWithMap(Prop("pawnId", Str("Animal pawn ThingID or load id.")), Prop("action", AnimalDesignationAction())), IdempotentDestructiveMutation(), Body("mapId", "action")),
                Put(ToolGroups.Administration, "set-animal-settings", "set_animal_settings", "Set a colony animal's master (a pawn id, or none) and whether it follows its master when drafted or doing field work, as the Animals tab does; these need Obedience learned. get_pawn with include=[\"training\"] shows the settings and who can be master.", "/v1/animals/{pawnId}/settings", Input(new[] { "pawnId" }, MapId(), Prop("pawnId", Str("Colony animal pawn ThingID or load id.")), Prop("master", Str("A colonist id from masterCandidates, or none.")), Prop("followDrafted", Bool("Follow the master when the master is drafted.")), Prop("followFieldwork", Bool("Follow the master on field work, such as hunting or taming.")), Prop("requestId", SafeRetry())), IdempotentMutation(), Body("mapId", "master", "followDrafted", "followFieldwork", "requestId")),
                Get(ToolGroups.Observe, "transporters", "list_transporters", "The colony's transport pods and shuttles: group, loading, mass and capacity, fuel, and whether they can launch. podId adds its contents and cargo to load; with tile also the distance, fuel range and launch options there.", "/v1/transporters", Input(MapId(), Prop("podId", Str("A pod from list_transporters.")), Prop("tile", Str("A tile as list_world gives it, such as 1234,0.")), Limit(), Cursor()), "podId", "tile"),
                Get(ToolGroups.Observe, "auto-slaughter", "get_auto_slaughter", "The auto-slaughter limits per animal kind, as the Animals tab's window shows them (-1 is no limit), with how many the colony has and the animals now marked for slaughter.", "/v1/auto-slaughter", Input(MapId(), Prop("defName", Str("One animal kind."))), "defName"),
                Put(ToolGroups.Administration, "set-auto-slaughter", "set_auto_slaughter", "Change auto-slaughter limits per animal kind (from get_auto_slaughter): maxTotal, maxMales, maxMalesYoung, maxFemales, maxFemalesYoung (-1 for no limit), allowSlaughterPregnant, allowSlaughterBonded. Only the fields given change. Returns the animals now marked.", "/v1/auto-slaughter", AutoSlaughterInput(), IdempotentMutation(), Body("mapId", "entries", "requestId")),
                Get(ToolGroups.Observe, "plans", "list_plans", "The map's plans (the Plan tools' colored cell markings): id, label, color, hidden, cell count and a cell; detail=full adds up to 400 cells. Also the planning colors set_plan takes.", "/v1/plans", Input(MapId(), Prop("detail", EnumString("Defaults to summary; full adds up to 400 cells per plan.", "summary", "normal", "full")), Limit(), Cursor())),
                Get(ToolGroups.Observe, "entities", "list_entities", "Anomaly entities: the codex by category, held entities with containment settings, escape interval, required strength and study progress, entities capturable now, and the holding platforms with their strength.", "/v1/entities", Input(MapId(), Prop("detail", EnumString("Defaults to summary: codex counts only; normal or full adds its entries.", "summary", "normal", "full")), Include("codex"), Limit(), Cursor())),
                Post(ToolGroups.Administration, "reform-ideoligion", "reform_ideoligion", "Reform a fluid ideoligion (Ideology) as the Reform window does, once it has the points: one choose-one change (structure, a meme, or styles) plus precept edits and names. preview lists the precepts after and those lost; the game's question comes back for answer_dialog.", "/v1/ideoligions/{ideoId}/reform", ReformIdeoligionInput(), Mutation(true, true), Body("mapId", "structure", "memes", "styles", "precepts", "name", "adjective", "memberName", "preview", "requestId")),
                Put(ToolGroups.Administration, "set-entity", "set_entity", "Change an Anomaly entity's containment as the Entity tab does: containmentMode and extractBioferrite for a held entity; platformId to capture or transfer one to a holding platform (checked as the button's targeting is); cancelTransfer drops that order.", "/v1/entities/{entityId}", Input(new[] { "entityId" }, MapId(), Prop("entityId", Str("Entity pawn id from list_entities.")), Prop("platformId", Str("A holding platform's id.")), Prop("cancelTransfer", Bool("Cancel a capture or transfer order.")), Prop("containmentMode", EnumString("What to do with the held entity.", "MaintainOnly", "Study", "Release", "Execute")), Prop("extractBioferrite", Bool("Extract bioferrite from the held entity.")), Prop("requestId", SafeRetry())), IdempotentMutation(), Body("mapId", "platformId", "cancelTransfer", "containmentMode", "extractBioferrite", "requestId")),
                Get(ToolGroups.Observe, "mech-groups", "list_mech_groups", "Mechanitors' control groups (Biotech), as their gizmos and the Mechs tab show them: each mechanitor's bandwidth, and each group's number, work mode, recharge thresholds and mechs; the work modes there are; and mechs no one oversees.", "/v1/mech-groups", Input(MapId(), Prop("detail", EnumString("Defaults to summary: mechs as id and label, work modes by defName; normal adds their details.", "summary", "normal", "full")), Limit(), Cursor())),
                Put(ToolGroups.Administration, "set-mech-group", "set_mech_group", "Change a mechanitor's control group (pawnId, group from list_mech_groups): workMode, mechs to move into it, and rechargeBelow and rechargeUntil, the energy levels (0 to 1) at which its mechs go to recharge and stop.", "/v1/mechanitors/{pawnId}/control-group", Input(new[] { "pawnId", "group" }, MapId(), Prop("pawnId", Str("The mechanitor's id.")), Prop("group", Int("Control group number from list_mech_groups.", 1, 20)), Prop("workMode", Str("MechWorkModeDef defName.")), Prop("mechs", StrArray("Ids of mechs to move into this group.")), Prop("rechargeBelow", Num("Energy level at which mechs go to recharge, 0 to 1.", 0, 1)), Prop("rechargeUntil", Num("Energy level at which they stop recharging, 0 to 1.", 0, 1)), Prop("requestId", SafeRetry())), IdempotentMutation(), Body("mapId", "group", "workMode", "mechs", "rechargeBelow", "rechargeUntil", "requestId")),
                Post(ToolGroups.Decisions, "start-ritual", "start_ritual", "Start an ideoligion ritual (Ideology) as its window does: ritual (a precept id) at targetId, or bestowing, animaLinking, or a ritual ability. roles assigns pawns. preview shows roles, candidates, blockers, and colonists excluded with why; each reply gives expected quality and outcome chances. confirm=true accepts the game's question.", "/v1/rituals/start", Input(MapId(), Prop("ritual", Str("A ritual precept id from get_ideoligion, bestowing, or animaLinking.")), Prop("ability", Str("A ritual ability's AbilityDefName, instead of ritual.")), Prop("organizerId", Str("The pawn who organizes, casts the ability, or links.")), Prop("targetId", Str("The building (or pawn) to hold it at.")), Prop("roles", J(F("type", "array"), F("description", "Changes to the window's defaults: without roles, pawns are assigned as the game's window fills them when it opens (each role's best candidates, everyone else who may spectate). Each entry moves the named pawns into that role, replacing its default holders."), F("items", J(F("type", "object"), F("properties", J(F("role", Str("A role id, or spectate.")), F("pawns", StrArray("Pawn ids.")))), F("required", A("role", "pawns")), F("additionalProperties", false))))), Prop("roleToChangeTo", Str("For the role change ritual: a role precept id, or none.")), Prop("preview", Bool("Show the assignments and issues without starting.")), Prop("confirm", Bool("Accept the game's question before starting.")), Prop("requestId", SafeRetry())), Mutation(false, true), Body("mapId", "ritual", "ability", "organizerId", "targetId", "roles", "roleToChangeTo", "preview", "confirm", "requestId")),
                Post(ToolGroups.Administration, "create-xenogerm", "create_xenogerm", "Create a xenogerm at a gene assembler (Biotech) as its Recombine window does: genepacks by id from connected gene banks, a name, an optional icon. Without genepacks, or with preview, lists the genepacks and the choice's complexity, metabolism and the window's refusal.", "/v1/gene-assemblers/{buildingId}/xenogerm", Input(new[] { "buildingId" }, MapId(), Prop("buildingId", Str("A gene assembler's building id.")), Prop("genepacks", StrArray("Genepack ids to combine.")), Prop("name", Str("The xenotype's name.")), Prop("icon", Str("A XenotypeIconDef defName; defaults to the basic icon.")), Prop("preview", Bool("Show the choice and any refusal without starting.")), Prop("confirm", Bool("Replace a xenogerm already being assembled.")), Prop("requestId", SafeRetry())), Mutation(false, true), Body("mapId", "genepacks", "name", "icon", "preview", "confirm", "requestId")),
                Put(ToolGroups.Administration, "set-pen", "set_pen", "Set which animals a pen marker (from list_buildings, which shows each pen's allows) takes, as its Animals tab does: allowAll or disallowAll first, then allow and disallow animal defNames; label renames it.", "/v1/pens/{buildingId}", Input(new[] { "buildingId" }, MapId(), Prop("buildingId", Str("A pen marker's building id.")), Prop("allowAll", Bool("Take every pen animal first.")), Prop("disallowAll", Bool("Take none first.")), Prop("allow", StrArray("Animal defNames to take.")), Prop("disallow", StrArray("Animal defNames to refuse.")), Prop("label", Str("A new name.")), Prop("requestId", SafeRetry())), IdempotentMutation(), Body("mapId", "allowAll", "disallowAll", "allow", "disallow", "label", "requestId")),
                Put(ToolGroups.Administration, "set-animal-training", "set_animal_training", "Set desired training flags for one colony animal by TrainableDef defName.", "/v1/animals/{pawnId}/training", RequiredWithMap(Prop("pawnId", Str("Colony animal pawn ThingID or load id.")), Prop("assignments", TrainingAssignments())), IdempotentMutation(), Body("mapId", "assignments")),
                Put(ToolGroups.Administration, "set-research-current", "set_research_project", "Set the current research project by ResearchProjectDef defName. Returns blockers that would stop it progressing, such as a missing research bench.", "/v1/research/current", RequiredOnly(Prop("projectDefName", Str("ResearchProjectDef defName."))), IdempotentMutation(), Body("projectDefName")),
                Put(ToolGroups.Orders, "designate", "designate", "Order things by thingIds or by cell rects (optionally one defName): forbid, haul, cut, harvest, chopWood, mine, deconstruct, uninstall, paint, cancel and more, or cell orders such as smoothFloor. Each target is applied, alreadySatisfied or rejected with the reason. allMap with defName takes the whole map.", "/v1/designations", DesignateInput(), Mutation(true, true), Body("mapId", "kind", "thingIds", "rects", "defName", "allMap", "color")),
                Put(ToolGroups.Orders, "set-plan", "set_plan", "Plan cells as the Plan tools do: add rects in a color (from list_plans), joining touching plans of that color, or remove rects (only planId's when given). With planId: label renames, hidden hides, delete removes.", "/v1/plans", Input(MapId(), Prop("planId", Str("Plan id from list_plans.")), Prop("add", CellRects("Cells to plan.")), Prop("remove", CellRects("Cells to unplan.")), Prop("color", Str("A planning ColorDef defName from list_plans; needed with add.")), Prop("label", Str("New name for the plan.")), Prop("hidden", Bool("Hide or show the plan.")), Prop("delete", Bool("Delete the plan given by planId.")), Prop("requestId", SafeRetry())), Mutation(true, true), Body("mapId", "planId", "add", "remove", "color", "label", "hidden", "delete", "requestId")),
                Post(ToolGroups.Orders, "place-blueprint", "place_blueprint", "Place up to 50 blueprints (def, stuff, rotation, x,z) with the game's build tool; width and height paint a one-cell building or floor over an area. Each is applied, alreadySatisfied or rejected; warnings flag door layouts players regret. Gives cooler sides and power wiring as check_placement does.", "/v1/blueprints", PlaceBlueprintInput(), IdempotentMutation(), Body("mapId", "placements", "requestId")),
                Get(ToolGroups.Observe, "policies", "list_policies", "Apparel, food, drug and reading policies, with ids and which is the default, and the default medical care per group. kind narrows the list. policyId shows one policy: what it allows (as list_zones shows storage, with reading policies' book effects), or a drug policy's table of drugs.", "/v1/policies", Input(Prop("kind", EnumString("Which kind to list.", "apparel", "food", "drug", "reading", "medical")), Prop("policyId", Str("A policy id from list_policies.")), Prop("limit", Int("Page size per kind; defaults to 50.", 1, 200)), Cursor()), "kind", "policyId"),
                Get(ToolGroups.Observe, "surgeries", "list_surgeries", "A pawn's Operations tab: queued bills and the operations offered per part (recipeDefName, partIndex, ingredients, why greyed out). queuedStatus says whether they can happen now and why not. Success chances per surgeon, with each surgeon's medicine, whether they may do it, and why not.", "/v1/pawns/{pawnId}/surgeries", Required(Prop("pawnId", Str("Pawn ThingID or load id.")), MapId(), Prop("detail", EnumString("Defaults to summary: the best surgeon and chance per operation; normal adds each surgeon's chance; full every factor.", "summary", "normal", "full")), Limit(), Cursor())),
                Get(ToolGroups.Observe, "trade", "get_trade", "Without traderId: the traders a colonist can trade with now (caravans, ships in orbit; with caravanId, settlements on its tile). With traderId: the trade list for the negotiator: each item's id, counts on both sides, buy and sell prices, and silver. side filters.", "/v1/trade", Input(MapId(), Prop("caravanId", Str("A caravan from list_caravans, to trade from it with a settlement on its tile.")), Prop("traderId", Str("A trader id from get_trade.")), Prop("negotiatorId", Str("The colonist who negotiates; defaults to the best one who can.")), Prop("side", EnumString("Defaults to all.", "all", "trader", "colony")), Limit(), Cursor()), "caravanId", "traderId", "negotiatorId", "side"),
                Get(ToolGroups.Observe, "caravans", "list_caravans", "The colony's caravans on the world map: tile, pawns, whether moving and where to, days of food, and mass. With caravanId: members, items, and the caravan's buttons (settle, camp, pause, ...) with a revision. tile (from list_world) adds what right-clicking it offers this caravan, and the travel days.", "/v1/caravans", Input(Prop("caravanId", Str("A caravan id from list_caravans.")), Prop("tile", Str("A tile as list_world gives it, such as 1234,0.")), Limit(), Cursor()), "caravanId", "tile"),
                Put(ToolGroups.Administration, "set-policy", "set_policy", "Manage policies as the Assign tab's windows do: mode create, copy, rename, delete (refused while in use), setDefault or edit. Apparel, food and reading policies take allowAll, disallowAll, allow, disallow as set_storage does; drug policies take drugs rows; kind=medical sets default care.", "/v1/policies", PolicyInput(), Mutation(false, true), Body("kind", "mode", "policyId", "label", "allowAll", "disallowAll", "allow", "disallow", "drugs", "medical", "requestId")),
                Post(ToolGroups.Administration, "set-surgery", "set_surgery", "Queue or change surgery on a pawn as the Operations tab does: mode=add with recipeDefName and partIndex (and xenogermId) from list_surgeries; remove, move, suspend, resume by bill id. The game's questions need confirm=true or answer_dialog. Returns warnings and queuedStatus.", "/v1/pawns/{pawnId}/surgeries", SurgeryInput(), Mutation(false, true), Body("mapId", "mode", "recipeDefName", "partIndex", "xenogermId", "billId", "position", "confirm", "requestId")),
                Post(ToolGroups.Decisions, "make-trade", "trade", "Trade with a trader from get_trade: items by id, count positive to buy and negative to sell, accepted with the game's own check. caravanId trades from a caravan; gift gives for goodwill; preview prices the deal. A trader short of silver is refused unless acceptTraderShortFunds.", "/v1/trade", TradeInput(), Mutation(false, true), Body("mapId", "caravanId", "traderId", "negotiatorId", "items", "preview", "acceptTraderShortFunds", "gift", "requestId")),
                Post(ToolGroups.Orders, "order-caravan", "order_caravan", "Order a caravan as the world map does: move to a tile (option: what to do on arrival, from list_caravans with tile), stop, split off pawns and items (preview shows each side's mass and food), or press a button from list_caravans with caravanId.", "/v1/caravans/{caravanId}", CaravanInput(), Mutation(false, true), Body("order", "tile", "option", "gizmo", "revision", "on", "pawns", "items", "preview", "requestId")),
                Put(ToolGroups.Administration, "rename-pawn", "rename_pawn", "Rename a colonist (first, nick, last) or a colony animal or mech (nick), as the character card's rename button does: first and last up to 12 characters, nick up to 16; fields left out keep their value.", "/v1/pawns/{pawnId}/name", Input(new[] { "pawnId" }, MapId(), Prop("pawnId", Str("Pawn ThingID or load id.")), Prop("first", Str("First name.")), Prop("nick", Str("Nickname, or an animal's name.")), Prop("last", Str("Last name.")), Prop("requestId", SafeRetry())), IdempotentMutation(), Body("mapId", "first", "nick", "last", "requestId")),
                Post(ToolGroups.Decisions, "growth-moment", "choose_growth_moment", "Answer a child's growth moment letter (Biotech; get_events shows its growthMoment) as its window does: passions, skill defNames up to passionsToChoose from those offered, and trait, a trait id when traits are offered.", "/v1/letters/{letterId}/growth-moment", Input(new[] { "letterId" }, Prop("letterId", Str("The letter id from get_events.")), Prop("passions", StrArray("Skill defNames to gain a passion in.")), Prop("trait", Str("A trait id from the letter's traits.")), Prop("requestId", SafeRetry())), Mutation(false, true), Body("passions", "trait", "requestId")),
                Post(ToolGroups.Decisions, "banish-pawn", "banish_pawn", "Banish a free colonist or colony animal, as the character card's banish button does. Without confirm it returns the game's warning (mood, and whether they would die) and does nothing; confirm: true banishes.", "/v1/pawns/{pawnId}/banish", Input(new[] { "pawnId" }, MapId(), Prop("pawnId", Str("Pawn ThingID or load id.")), Prop("confirm", Bool("Banish after reading the consequences.")), Prop("requestId", SafeRetry())), Mutation(false, true), Body("mapId", "confirm", "requestId")),
                Post(ToolGroups.Orders, "load-transporters", "load_transporters", "Load pods or a shuttle (podIds from list_transporters) as the Load window does: pawns and items choose what goes; colonists bring the cargo. preview lists what can go, mass and capacity, and problems. dialogs has the game's warnings.", "/v1/transporters/load", Input(new[] { "podIds" }, MapId(), Prop("podIds", StrArray("Pods to load together, from list_transporters.")), Prop("pawns", StrArray("Ids of the pawns that board.")), Prop("items", TransferItems("Items to load.")), Prop("preview", Bool("Show the choices and estimate without loading.")), Prop("requestId", SafeRetry())), Mutation(false, true), Body("mapId", "podIds", "pawns", "items", "preview", "requestId")),
                Post(ToolGroups.Orders, "launch-transporters", "launch_transporters", "Launch a loaded pod group or shuttle (podId) to a tile, as the Launch button does: the fuel range applies; option picks what to do there (from list_transporters with tile); launchUnfinished goes before all cargo is aboard. The game's questions come back for answer_dialog.", "/v1/transporters/launch", Input(new[] { "podId", "tile" }, MapId(), Prop("podId", Str("A pod from list_transporters.")), Prop("tile", Str("Destination tile, such as 1234,0.")), Prop("option", Str("What to do there, by its text; needed when there is more than one.")), Prop("launchUnfinished", Bool("Launch with cargo still waiting.")), Prop("requestId", SafeRetry())), Mutation(false, true), Body("mapId", "podId", "tile", "option", "launchUnfinished", "requestId")),
                Post(ToolGroups.Orders, "form-caravan", "form_caravan", "Form a caravan as the Form caravan window does, or reform one on a map being left: pawns, items, destinationTile, autoSupplies. preview lists what can go, mass, food days and travel days, and problems. dialogs has the game's warnings; list_caravans shows it once it leaves.", "/v1/caravans/form", FormCaravanInput(), Mutation(false, true), Body("mapId", "pawns", "items", "destinationTile", "autoSupplies", "preview", "requestId")),
                Post(ToolGroups.Orders, "install-building", "install_building", "Move a building, or install a minified one, as Reinstall and Install do: an install blueprint at x,z (optional rotation) with the game's placement checks. thingId from list_buildings or find_things. A new spot replaces an earlier install blueprint.", "/v1/install", InstallBuildingInput(), IdempotentMutation(), Body("mapId", "thingId", "x", "z", "rotation", "requestId")),
                Put(ToolGroups.Administration, "set-zone", "set_zone", "Create (kind and add, with requestId), grow, shrink, rename or delete a stockpile, growing or fishing zone, with the zone tools' checks; rejected cells come back with reasons. set_storage changes what a stockpile takes.", "/v1/zones", SetZoneInput(), Mutation(false, true), Body("mapId", "zoneId", "kind", "add", "remove", "delete", "label", "fishing", "requestId")),
                Put(ToolGroups.Administration, "set-storage", "set_storage", "Set a stockpile's or storage building's priority and what it accepts: allowAll or disallowAll, then allow and disallow category or thing names; special filters change only when named. Each entry is applied, alreadySatisfied or rejected; accepts summarises the result.", "/v1/storage", SetStorageInput(), IdempotentMutation(), Body("mapId", "zoneId", "buildingId", "priority", "allowAll", "disallowAll", "allow", "disallow")),
                Put(ToolGroups.Administration, "set-growing-zone", "set_growing_zone", "Set a growing zone's crop (one the crop menu offers), and whether to sow it and cut other plants. Returns sown and harvestable cells, growth, why plants are not growing (night rest is normal), and blockers such as outOfSeason or noGrower.", "/v1/growing", SetGrowingZoneInput(), IdempotentMutation(), Body("mapId", "zoneId", "plant", "allowSow", "allowCut")),
                Put(ToolGroups.Administration, "set-area", "set_area", "Paint rects into or out of the Home area, an allowed area, or the Build roof, No roof or Snow clear area (ids from list_zones), with the game's rules for each. Rename or delete an allowed area, or create one by leaving out areaId.", "/v1/areas", SetAreaInput(), Mutation(false, true), Body("mapId", "areaId", "label", "add", "remove", "delete", "requestId")),
                Post(ToolGroups.PawnControl, "order-pawn", "order_pawn", "Order one pawn with the game's right-click checks: equip or wear an item, move to x,z, attack, rescue, tend, or clean (the room's filth, as Prioritize cleaning on each, inside the Home area only; says what it could not queue and why). move, attack and tend need it drafted. Replaces the current job; equip and wear can queue. Returns jobIssued, alreadySatisfied, rejected, or a question in dialogs.", "/v1/pawns/{pawnId}/orders", OrderPawnInput(), Mutation(true, true), Body("mapId", "order", "targetId", "x", "z", "queue", "requestId")),
                Post(ToolGroups.PawnControl, "use-permit", "use_permit", "Use a royal permit (Royalty; from get_pawn include=[\"royalty\"]) as the royal aid button does: preview lists the options (free or for honor); option picks one; a permit that needs a target takes targetId or x,z, checked as a click is.", "/v1/pawns/{pawnId}/permits", Input(new[] { "pawnId", "permit" }, MapId(), Prop("pawnId", Str("Pawn ThingID or load id.")), Prop("permit", Str("RoyalTitlePermitDef defName.")), Prop("factionId", Str("Faction load id or name, when several factions grant the permit.")), Prop("option", Str("Option number from preview.")), Prop("targetId", Str("Target thing id.")), Prop("x", Int("Target cell x.", 0, 1000)), Prop("z", Int("Target cell z.", 0, 1000)), Prop("preview", Bool("List the options without using the permit.")), Prop("requestId", SafeRetry())), Mutation(true, true), Body("mapId", "permit", "factionId", "option", "targetId", "x", "z", "preview", "requestId")),
                Post(ToolGroups.PawnControl, "style-pawn", "style_pawn", "Restyle a colonist at a styling station (Ideology) as its window does: hair, beard, faceTattoo, bodyTattoo by defName from those offered; fields left out keep theirs. preview lists the options. The pawn walks there to change.", "/v1/pawns/{pawnId}/style", Input(new[] { "pawnId", "stationId" }, MapId(), Prop("pawnId", Str("Pawn ThingID or load id.")), Prop("stationId", Str("A styling station's building id.")), Prop("hair", Str("HairDef defName.")), Prop("beard", Str("BeardDef defName.")), Prop("faceTattoo", Str("Face TattooDef defName.")), Prop("bodyTattoo", Str("Body TattooDef defName.")), Prop("preview", Bool("List the options without changing anything.")), Prop("requestId", SafeRetry())), Mutation(false, true), Body("mapId", "stationId", "hair", "beard", "faceTattoo", "bodyTattoo", "preview", "requestId")),
                Post(ToolGroups.PawnControl, "drop-gear", "drop_gear", "Make a pawn or colony prisoner drop gear as the Gear tab's drop button does: a weapon or worn apparel by a job, or an inventory stack (count) at once. thingId from get_pawn include=[\"gear\"]. Returns where it lands, or the game's question in dialogs.", "/v1/pawns/{pawnId}/drop", DropGearInput(), Mutation(false, true), Body("mapId", "thingId", "count", "requestId")),
                Put(ToolGroups.Time, "set-game-speed", "set_game_speed", "Pause the game or set its speed. Also ends any running advance_time.", "/v1/time/speed", RequiredOnly(Prop("speed", EnumString("Game speed. Ultrafast needs development mode.", "Paused", "Normal", "Fast", "Superfast", "Ultrafast"))), IdempotentMutation(), Body("speed")),
                Post(ToolGroups.Time, "advance-time", "advance_time", "Run the game up to 24 in-game hours, then pause; it stops early on a stopOn condition and reports what happened and why it ended. One run at a time. waitSeconds waits for the result; else follow with get_advance. set_game_speed stops it.", "/v1/time/advance", AdvanceTimeInput(), Mutation(false, false), Body("hours", "speed", "stopOn", "requestId"), "waitSeconds"),
                Get(ToolGroups.Observe, "get-advance", "get_advance", "The game's tick and speed, and an advance_time run (the latest, or runId): its status, what happened, and why it ended. waitSeconds waits for it to end.", "/v1/time/advance", InputWithOptionalMap(false, new string[0], Prop("runId", J(F("type", "integer"), F("minimum", 1), F("description", "Run id returned by advance_time. Defaults to the most recent run."))), Prop("waitSeconds", WaitSeconds())), "runId", "waitSeconds"),
                Get(ToolGroups.Observe, "get-operation", "get_operation", "An operation by operationId (save, load, world generation, site search...): its state, step, the game's pending question, and result. Works while RimWorld loads. The last 32 finished are kept. waitSeconds waits for it to finish.", "/v1/operations/{operationId}", InputWithOptionalMap(false, new[] { "operationId" }, Prop("operationId", Str("Operation id returned by the tool that started it.")), Prop("waitSeconds", OperationWaitSeconds())), "waitSeconds"),
                PostAnyGame(ToolGroups.Observe, "cancel-operation", "cancel_operation", "Stop an operation at its next safe step, keeping what it did; an uninterruptible step such as loading finishes first. Needs the tool that started it to be on. Works while RimWorld loads.", "/v1/operations/{operationId}/cancel", RequiredOnly(Prop("operationId", Str("Operation id returned by the tool that started it."))), IdempotentMutation(), Body()),
                Get(ToolGroups.Observe, "list-saves", "list_saves", "Save files, newest first: name, time, size, game version, whether its mods match the running ones, and commitment mode. loadedColony says whether the loaded colony is in commitment mode. Works at the main menu.", "/v1/saves", PagedInput()),
                Post(ToolGroups.GameSetup, "save-game", "save_game", "Save the colony under a name (an operation). It succeeds only when verified: the file is complete and no error was logged while saving. failed or unverified means do not rely on it. overwrite replaces a save. Not in commitment mode." + OperationRetries, "/v1/saves", SaveGameInput(), Mutation(false, true), Body("name", "overwrite", "requestId"), "waitSeconds"),
                Post(ToolGroups.GameSetup, "load-game", "load_game", "Load a save (an operation). With a colony loaded, give saveFirst or discardUnsaved=true. If the save's version or mods differ, the game asks the player and the operation waits. Not while a commitment-mode game is loaded." + OperationRetries, "/v1/session/load", ReplaceInput(true), Mutation(false, true), Body("name", "saveFirst", "discardUnsaved", "overwrite", "requestId"), "waitSeconds"),
                Post(ToolGroups.GameSetup, "leave-game", "leave_game", "Return to the main menu (an operation). Give saveFirst (a save name) or discardUnsaved=true; a failed save stops it. Commitment-mode games save to their own slot and take neither." + OperationRetries, "/v1/session/leave", ReplaceInput(false), Mutation(false, true), Body("saveFirst", "discardUnsaved", "overwrite", "requestId"), "waitSeconds"),
                Get(ToolGroups.Observe, "list-scenarios", "list_scenarios", "Scenarios for a new game, as the scenario screen lists them, and whether RimMCP can set each up (supported); manualScreens lists screens to finish in game. Works at the main menu.", "/v1/setup/scenarios", PagedInput()),
                Get(ToolGroups.Observe, "get-setup", "get_setup", "The new game being set up: its screen (stage), revision, choices and options. Setup commands take this revision as expectedRevision and are refused if the setup changed since; handoff says when to finish a screen in game.", "/v1/setup", ObjectSchema(J(F("include", J(F("type", "array"), F("items", J(F("type", "string"), F("enum", A("preceptOptions")))), F("description", "preceptOptions adds every option the custom ideoligion screen's Add buttons offer, allowed or with the reason.")))))),
                PostAnyGame(ToolGroups.Observe, "find-starting-sites", "find_starting_sites", "Search for starting tiles (an operation), longest growing period first, by biome, hilliness, river, road, coast, temperature, rainfall, growing days and distance to other factions, optionally avoiding tiles that cost goodwill. Needs the starting site screen." + OperationRetries, "/v1/setup/sites/search", SiteSearchInput(), ReadOnly(), Body("biomes", "hilliness", "river", "road", "coastal", "minTemperature", "maxTemperature", "minRainfall", "maxRainfall", "minGrowingDays", "minSettlementDistance", "maxSettlementDistance", "settlementRelations", "avoidEncroaching", "limit", "requestId"), "waitSeconds"),
                Post(ToolGroups.GameSetup, "start-setup", "start_setup", "Start setting up a new game from a scenario (an operation). With a colony loaded, give saveFirst or discardUnsaved. Then: set_setup_storyteller, generate_world, choose_starting_site, set_setup_ideoligion, set_starting_pawns, start_game." + OperationRetries, "/v1/setup", StartSetupInput(), Mutation(false, true), Body("scenario", "category", "saveFirst", "discardUnsaved", "overwrite", "requestId"), "waitSeconds"),
                PostAnyGame(ToolGroups.GameSetup, "cancel-setup", "cancel_setup", "Abandon the new game being set up, dropping its world and colonists, and return to the main menu (an operation; see get_operation)." + OperationRetries, "/v1/setup/cancel", ObjectSchema(J(F("requestId", RequestIdProperty()), F("waitSeconds", OperationWaitSeconds()))), Mutation(false, true), Body("requestId"), "waitSeconds"),
                PostAnyGame(ToolGroups.GameSetup, "setup-back", "setup_back", "Go back one setup screen, as its Back button does. Choices made on later screens may be lost, as in game.", "/v1/setup/back", RevisionInput(), Mutation(false, false), Body("expectedRevision")),
                PostAnyGame(ToolGroups.GameSetup, "set-setup-storyteller", "set_setup_storyteller", "Choose the storyteller, difficulty and commitment mode, and go on to the world screen. For custom difficulty, base is the preset to start from and settings sets controls by name within their ranges, as get_setup lists them.", "/v1/setup/storyteller", StorytellerSetupInput(), Mutation(false, false), Body("storyteller", "difficulty", "commitmentMode", "custom", "expectedRevision")),
                PostAnyGame(ToolGroups.GameSetup, "generate-world", "generate_world", "Set the world screen's options and generate the world (an operation; see get_operation), ending at the starting site screen. Options left out keep their values. Other requests wait while it generates." + OperationRetries, "/v1/setup/world", WorldSetupInput(), Mutation(false, false), Body("seed", "coverage", "rainfall", "temperature", "population", "landmarkDensity", "pollution", "expectedRevision", "requestId"), "waitSeconds"),
                PostAnyGame(ToolGroups.GameSetup, "choose-starting-site", "choose_starting_site", "Choose the starting tile, and optionally map size and season, and go on (an operation). Settling near another faction makes the game ask; with unattended setup, answer_confirmation answers it." + OperationRetries, "/v1/setup/site", SiteSetupInput(), Mutation(false, false), Body("tileId", "mapSize", "startingSeason", "expectedRevision", "requestId"), "waitSeconds"),
                PostAnyGame(ToolGroups.GameSetup, "set-setup-ideoligion", "set_setup_ideoligion", "Choose the ideoligion (Ideology): classic or preset go on; saved loads a file (an operation); customFixed and customFluid create one from a structure and memes under the meme rules, for edit_setup_ideoligion to change.", "/v1/setup/ideoligion", IdeoligionSetupInput(), Mutation(false, false), Body("mode", "preset", "structure", "memes", "file", "expectedRevision", "requestId"), "waitSeconds"),
                PostAnyGame(ToolGroups.GameSetup, "edit-setup-ideoligion", "edit_setup_ideoligion", "Edit the custom ideoligion with the screen's rules, in order: randomize, structure and memes (the rest then regenerates), culture, styles, precepts (add, replace, rename, remove), names; each applied, alreadySatisfied or rejected. done runs Next.", "/v1/setup/ideoligion/edit", EditIdeoligionInput(), Mutation(false, true), Body("randomize", "structure", "memes", "culture", "styles", "precepts", "name", "adjective", "memberName", "done", "expectedRevision")),
                PostAnyGame(ToolGroups.GameSetup, "set-starting-pawns", "set_starting_pawns", "Arrange, reroll and rename starting colonists (an operation), in order: order, preferences (age, xenotype), rerolls until a colonist meets its criteria, names. The result says what matched and what is missing, with the roster." + OperationRetries, "/v1/setup/pawns", PawnsSetupInput(), Mutation(false, true), Body("order", "preferences", "rerolls", "names", "expectedRevision", "requestId"), "waitSeconds"),
                PostAnyGame(ToolGroups.GameSetup, "start-game", "start_game", "Start the colony from the last setup screen (an operation); the result has the new loadId. The player approves this setup in game first unless unattended setup is on." + OperationRetries, "/v1/setup/start", RevisionInput(true), Mutation(false, false), Body("expectedRevision", "requestId"), "waitSeconds"),
                PostAnyGame(ToolGroups.GameSetup, "answer-confirmation", "answer_confirmation", "Answer the game's question during an operation, by confirmationId from get_operation, such as settling near a faction. Only with unattended setup on; otherwise the player answers in game. Refused once the question is stale.", "/v1/operations/{operationId}/answer", AnswerInput(), Mutation(false, false), Body("confirmationId", "accept")),
                RouteOnly("tools", "GET", "/v1/tools"),
                RouteOnly("access", "GET", "/v1/access"),
                RouteOnly("agent-log", "GET", "/v1/agent-log")
            };
        }

        // How long an operation's requestId is remembered: OperationRunner.MaxRequestRecords.
        private const string OperationRetries = " A requestId retry returns the original operation.";

        // An operation outlives the game it started in, so acting on it does not depend on which game
        // is loaded: no expectedLoadId.
        // Setup commands, likewise, act on the setup at a revision rather than on a loaded game.
        private static ToolSpec PostAnyGame(string group, string handlerId, string name, string description, string pathTemplate, Dictionary<string, object> inputSchema, Dictionary<string, object> annotations, string[] bodyKeys, params string[] queryKeys)
        {
            return new ToolSpec(handlerId, group, name, description, "POST", pathTemplate, queryKeys, bodyKeys, inputSchema, annotations, true);
        }

        private static Dictionary<string, object> RequestIdProperty()
        {
            return SafeRetry();
        }

        private static Dictionary<string, object> ExpectedRevision()
        {
            return J(F("type", "integer"), F("minimum", 0), F("description", "get_setup's revision; refused if the setup changed since."));
        }

        private static Dictionary<string, object> StrArray(string description)
        {
            return J(F("type", "array"), F("items", J(F("type", "string"))), F("maxItems", 50), F("description", description));
        }

        private static Dictionary<string, object> RevisionInput(bool operation = false)
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["expectedRevision"] = ExpectedRevision();
            if (operation)
            {
                props["requestId"] = RequestIdProperty();
                props["waitSeconds"] = OperationWaitSeconds();
            }
            return ObjectSchema(props, "expectedRevision");
        }

        private static Dictionary<string, object> StartSetupInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["scenario"] = Str("Scenario name, as list_scenarios shows it, such as Crashlanded.");
            props["category"] = Str("The scenario's category from list_scenarios, such as FromDef for a built-in one or CustomLocal for the player's own. Needed only when two share a name.");
            props["saveFirst"] = Str("When a colony is loaded: save it under this name first. Give this or discardUnsaved.");
            props["discardUnsaved"] = Bool("When a colony is loaded: drop any unsaved changes. Give this or saveFirst.");
            props["overwrite"] = Bool("Let saveFirst replace an existing save with that name.");
            props["requestId"] = RequestIdProperty();
            props["waitSeconds"] = OperationWaitSeconds();
            return ObjectSchema(props, "scenario");
        }

        private static Dictionary<string, object> StorytellerSetupInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["storyteller"] = Str("StorytellerDef name, such as Cassandra, Phoebe, or Randy.");
            props["difficulty"] = Str("DifficultyDef name: a preset, such as Peaceful, Easy, Medium, Rough, Hard, or Extreme, or the custom difficulty.");
            props["custom"] = J(
                F("type", "object"),
                F("description", "With the custom difficulty: the panel's settings."),
                F("properties", J(
                    F("base", Str("A preset to start from, as the panel's Reset menu does.")),
                    F("settings", J(
                        F("type", "array"),
                        F("maxItems", 80),
                        F("items", J(
                            F("type", "object"),
                            F("properties", J(
                                F("setting", Str("The setting's name, as get_setup lists it, such as threatScale or allowMortars.")),
                                F("value", J(F("type", "number"), F("description", "A slider's value, in its range and steps."))),
                                F("enabled", Bool("A checkbox, as the panel shows it.")))),
                            F("required", A("setting")),
                            F("additionalProperties", false))))))),
                F("additionalProperties", false));
            props["commitmentMode"] = Bool("true for commitment mode (one save, kept as you play), false to save and reload any time.");
            props["expectedRevision"] = ExpectedRevision();
            return ObjectSchema(props, "storyteller", "difficulty", "commitmentMode", "expectedRevision");
        }

        private static Dictionary<string, object> WorldSetupInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["seed"] = Str("World seed.");
            props["coverage"] = J(F("type", "integer"), F("enum", A(30, 50, 100)), F("description", "Percent of the planet to generate."));
            props["rainfall"] = Str("Overall rainfall, as get_setup lists the options, such as Normal.");
            props["temperature"] = Str("Overall temperature, as get_setup lists the options, such as Normal.");
            props["population"] = Str("Overall population, as get_setup lists the options, such as Normal.");
            props["landmarkDensity"] = Str("Landmark density (Odyssey), as get_setup lists the options.");
            props["pollution"] = J(F("type", "number"), F("minimum", 0), F("maximum", 100), F("description", "Percent of the world polluted (Biotech)."));
            props["expectedRevision"] = ExpectedRevision();
            props["requestId"] = RequestIdProperty();
            props["waitSeconds"] = OperationWaitSeconds();
            return ObjectSchema(props, "expectedRevision");
        }

        private static Dictionary<string, object> SiteSearchInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["biomes"] = StrArray("BiomeDef names to accept, such as TemperateForest or AridShrubland.");
            props["hilliness"] = StrArray("Hilliness to accept: Flat, SmallHills, LargeHills, or Mountainous.");
            props["river"] = Bool("true for tiles with a river, false for tiles without.");
            props["road"] = Bool("true for tiles with a road, false for tiles without.");
            props["coastal"] = Bool("true for coastal tiles, false for inland ones.");
            props["minTemperature"] = J(F("type", "number"), F("description", "Lowest yearly average temperature, in C."));
            props["maxTemperature"] = J(F("type", "number"), F("description", "Highest yearly average temperature, in C."));
            props["minRainfall"] = J(F("type", "number"), F("minimum", 0), F("description", "Least rainfall, in mm a year."));
            props["maxRainfall"] = J(F("type", "number"), F("minimum", 0), F("description", "Most rainfall, in mm a year."));
            props["minGrowingDays"] = Int("Shortest growing period, in days of the 60-day year (60 is year-round).", 0, 60);
            props["minSettlementDistance"] = J(F("type", "number"), F("minimum", 0), F("description", "Least distance, in world tiles, to the nearest counted settlement."));
            props["maxSettlementDistance"] = J(F("type", "number"), F("minimum", 0), F("description", "Most distance, in world tiles, to the nearest counted settlement; a site needs one within it."));
            props["settlementRelations"] = StrArray("Which settlements count for the distances, by their faction's relation to the player: Ally, Neutral, or Hostile. All, when left out.");
            props["avoidEncroaching"] = Bool("Leave out tiles near enough to a settlement that its faction would lose goodwill, as the game warns.");
            props["limit"] = Int("Most sites to return. Defaults to 10.", 1, 50);
            props["requestId"] = RequestIdProperty();
            props["waitSeconds"] = OperationWaitSeconds();
            return ObjectSchema(props);
        }

        private static Dictionary<string, object> SiteSetupInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["tileId"] = J(F("type", "integer"), F("minimum", 0), F("description", "Surface tile id, as find_starting_sites gives it."));
            props["mapSize"] = J(F("type", "integer"), F("enum", A(200, 225, 250, 275, 300, 325)), F("description", "Map size in cells along each side. Defaults to the screen's choice."));
            props["startingSeason"] = Str("Starting season: Spring, Summer, Fall, Winter, or Undefined for the game's choice.");
            props["expectedRevision"] = ExpectedRevision();
            props["requestId"] = RequestIdProperty();
            props["waitSeconds"] = OperationWaitSeconds();
            return ObjectSchema(props, "tileId", "expectedRevision");
        }

        private static Dictionary<string, object> IdeoligionSetupInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["mode"] = EnumString("classic plays without ideoligion mechanics; preset starts from a preset; saved loads a saved ideoligion; customFixed and customFluid create one from structure and memes.", "classic", "preset", "saved", "customFixed", "customFluid");
            props["preset"] = Str("With mode preset: the IdeoPresetDef name, as get_setup lists them.");
            props["structure"] = Str("With mode preset: a structure MemeDef name, as get_setup lists them; defaults to the preset's own, or a random one. With a custom mode: the structure meme, required.");
            props["memes"] = StrArray("With a custom mode: the normal MemeDef names, 1 to 4 (exactly 1 for customFluid).");
            props["file"] = Str("With mode saved: the saved ideoligion's file name, as get_setup lists them.");
            props["requestId"] = RequestIdProperty();
            props["waitSeconds"] = OperationWaitSeconds();
            props["expectedRevision"] = ExpectedRevision();
            return ObjectSchema(props, "mode", "expectedRevision");
        }

        private static Dictionary<string, object> EditIdeoligionInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["randomize"] = EnumString("Randomize all, or only the precepts, as the screen's buttons do; applied first.", "all", "precepts");
            props["structure"] = Str("The structure MemeDef name.");
            props["memes"] = StrArray("The normal MemeDef names, replacing the current ones: 1 to 4, or exactly 1 on a new fluid ideoligion.");
            props["culture"] = Str("CultureDef name, as get_setup lists them.");
            props["styles"] = StrArray("Up to three StyleCategoryDef names, the most dominant first, as get_setup lists them.");
            props["precepts"] = J(
                F("type", "array"),
                F("maxItems", 40),
                F("description", "Precept edits, in order. Each does one thing."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("add", J(
                            F("type", "object"),
                            F("description", "Add an option an Add button offers, as get_setup with include preceptOptions lists it."),
                            F("properties", J(
                                F("precept", Str("PreceptDef name.")),
                                F("pattern", Str("RitualPatternDef name, for a ritual listed with one.")),
                                F("thing", Str("ThingDef name, for a building, apparel, or other thing choice.")),
                                F("weapons", Str("WeaponClassPairDef name, for noble and despised weapons.")),
                                F("xenotype", Str("XenotypeDef name, for a preferred xenotype.")))),
                            F("required", A("precept")),
                            F("additionalProperties", false))),
                        F("id", J(F("type", "integer"), F("description", "An existing precept's id, from get_setup."))),
                        F("replaceWith", Str("With id: another PreceptDef for the precept's issue, from its replaceWith.")),
                        F("regenerate", Bool("With id: regenerate it, where its box offers that.")),
                        F("rename", Str("With id: a new name, up to 32 letters, digits, spaces, apostrophes, and hyphens.")),
                        F("remove", Bool("With id: remove it, where its box offers that.")))),
                    F("additionalProperties", false))));
            props["name"] = Str("The ideoligion's name, up to 40 letters, digits, spaces, apostrophes, and hyphens.");
            props["adjective"] = Str("Its adjective, likewise.");
            props["memberName"] = Str("What a member is called, likewise.");
            props["done"] = Bool("After the edits, go on to the next screen, as Next does.");
            props["expectedRevision"] = ExpectedRevision();
            return ObjectSchema(props, "expectedRevision");
        }

        private static Dictionary<string, object> ReformIdeoligionInput()
        {
            Dictionary<string, object> edit = EditIdeoligionInput();
            Dictionary<string, object> props = MapProperty();
            props["ideoId"] = Str("The colony's ideoligion id from get_ideoligion.");
            props["structure"] = Str("A new structure MemeDef name (one choose-one change).");
            props["memes"] = StrArray("The normal MemeDef names after adding or removing one (one choose-one change).");
            props["styles"] = StrArray("Up to three StyleCategoryDef names, the most dominant first (one choose-one change).");
            props["precepts"] = ((Dictionary<string, object>)edit["properties"])["precepts"];
            props["name"] = Str("A new name.");
            props["adjective"] = Str("A new adjective.");
            props["memberName"] = Str("A new member name.");
            props["preview"] = Bool("Check the reform and list the precepts after it and those lost, without reforming.");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "ideoId");
        }

        private static Dictionary<string, object> SetWatchInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["requestId"] = SafeRetry();
            props["kind"] = EnumString("What to watch.", "pawn", "thing", "building", "resource", "room", "research", "bill", "letter", "alert");
            props["id"] = Str("pawn, thing or bill id; or a room id from get_environment.");
            props["defName"] = Str("building or resource ThingDef, research project, LetterDef, or alert class name such as Alert_LowFood.");
            props["text"] = Str("letter: part of its label.");
            props["x"] = Int("room: a cell in the room, with z.", 0, 1000);
            props["z"] = Int("room: a cell in the room, with x.", 0, 1000);
            props["field"] = Str("Field of the kind, as set_watch lists them; need:Food style for a pawn's need.");
            props["op"] = EnumString("Comparison; defaults to eq. changes fires whenever the value changes.", "lt", "le", "gt", "ge", "eq", "ne", "changes");
            props["value"] = Str("Value to compare with, as text: a number such as \"30\", true or false, or a name such as a JobDef.");
            props["holdHours"] = Num("Fire only once the condition has held this many game hours without a break.", 0, 1440);
            props["mode"] = EnumString("once (default) is spent when it fires; repeat fires again each time the condition comes to hold, at most every minGapHours.", "once", "repeat");
            props["minGapHours"] = Num("repeat: game hours at least between firings; defaults to 1.", 0.1, 1440);
            props["label"] = Str("Your own name for it, shown in fired lines.");
            return ObjectSchema(props, "kind", "field");
        }

        private static Dictionary<string, object> WorkPrioritiesInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["mapId"] = Str("Map id; defaults to the map shown in game.");
            props["requestId"] = SafeRetry();
            props["changes"] = J(
                F("type", "array"),
                F("minItems", 1),
                F("maxItems", 50),
                F("description", "Priorities to set; at most 200 pawn and work type pairs in all."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("pawnIds", J(F("type", "array"), F("minItems", 1), F("items", J(F("type", "string"))), F("description", "Pawn ThingIDs or load ids."))),
                        F("workTypes", J(F("type", "array"), F("minItems", 1), F("items", J(F("type", "string"))), F("description", "WorkTypeDef defNames, as list_work lists them."))),
                        F("priority", Int("0 off, 1 highest to 4 lowest.", 0, 4)))),
                    F("required", A("pawnIds", "workTypes", "priority")),
                    F("additionalProperties", false))));
            return ObjectSchema(props, "changes");
        }

        private static Dictionary<string, object> PawnsSetupInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["order"] = J(F("type", "array"), F("items", J(F("type", "integer"), F("minimum", 0))), F("maxItems", 50), F("description", "Every slot, once, in the new order, as get_setup's roster numbers them."));
            props["preferences"] = J(
                F("type", "array"),
                F("maxItems", 20),
                F("description", "Generation preferences per slot (Biotech). Changing one rerolls the colonist, except xenotype anyNonArchite."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("slot", Int("Colonist slot, in the order after order.", 0, 50)),
                        F("stage", EnumString("Age stage.", "Adult", "Child", "Baby")),
                        F("xenotype", Str("XenotypeDef name, or anyNonArchite.")))),
                    F("required", A("slot")),
                    F("additionalProperties", false))));
            props["rerolls"] = J(
                F("type", "array"),
                F("maxItems", 20),
                F("description", "Colonists to reroll until they meet the criteria, in order."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("slot", Int("Colonist slot, 0 first, as get_setup's roster shows it.", 0, 50)),
                        F("skills", J(
                            F("type", "array"),
                            F("maxItems", 12),
                            F("description", "Minimum skills."),
                            F("items", J(
                                F("type", "object"),
                                F("properties", J(
                                    F("skill", Str("SkillDef name, such as Shooting, Melee, Construction, Mining, Cooking, Plants, Animals, Crafting, Artistic, Medicine, Social, or Intellectual.")),
                                    F("min", Int("Lowest level.", 0, 20)),
                                    F("passion", EnumString("Least passion. Defaults to none.", "None", "Minor", "Major")))),
                                F("required", A("skill", "min")),
                                F("additionalProperties", false))))),
                        F("traits", StrArray("TraitDef names the colonist must have, such as Industriousness or Tough.")),
                        F("excludeTraits", StrArray("TraitDef names the colonist must not have, such as Pyromaniac.")),
                        F("canDo", StrArray("WorkTypeDef names the colonist must be able to do, such as Doctor, Hunting, or Firefighter.")),
                        F("xenotypes", StrArray("XenotypeDef names the colonist may be (Biotech), such as Baseliner or Hussar.")),
                        F("minAge", Int("Youngest biological age.", 0, 200)),
                        F("maxAge", Int("Oldest biological age.", 0, 200)),
                        F("maxAttempts", Int("Most rerolls for this slot. Defaults to 100.", 1, 500)))),
                    F("required", A("slot")),
                    F("additionalProperties", false))));
            props["names"] = J(
                F("type", "array"),
                F("maxItems", 20),
                F("description", "Names to give colonists, after any rerolls."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("slot", Int("Colonist slot, 0 first.", 0, 50)),
                        F("first", Str("First name.")),
                        F("nick", Str("Nickname, shown in game. Defaults to the first name.")),
                        F("last", Str("Last name.")))),
                    F("required", A("slot", "first", "last")),
                    F("additionalProperties", false))));
            props["expectedRevision"] = ExpectedRevision();
            props["requestId"] = RequestIdProperty();
            props["waitSeconds"] = OperationWaitSeconds();
            return ObjectSchema(props, "expectedRevision");
        }

        private static Dictionary<string, object> AnswerInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["operationId"] = Str("The operation waiting for an answer.");
            props["confirmationId"] = Str("The confirmationId get_operation shows for the question.");
            props["accept"] = Bool("true to go ahead, as the game's confirm button; false to go back.");
            return ObjectSchema(props, "operationId", "confirmationId", "accept");
        }

        // CommandReceipts.MaxReceipts: how many requestIds the loaded game remembers.
        private const int CommandReceiptsKept = 64;

        private static Dictionary<string, object> SafeRetry(string description = "Id for safe retries: a repeat returns the first result.")
        {
            return J(F("type", "string"), F("maxLength", 100), F("description", description));
        }

        private static Dictionary<string, object> TellPlayerInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["text"] = J(F("type", "string"), F("maxLength", 280), F("description", "What to say."));
            props["about"] = StrArray("Ids of things the note is about, on the map shown; the player can jump to them.");
            props["x"] = Int("A cell the note is about, x.", 0, 1000);
            props["z"] = Int("A cell the note is about, z.", 0, 1000);
            props["attention"] = Bool("Send a letter, for something the player should look at.");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "text");
        }

        private static Dictionary<string, object> AnswerLetterInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["letterId"] = J(F("type", "integer"), F("minimum", 0), F("description", "The letter's id from get_events."));
            props["option"] = Str("The option's id from the letter's options in get_events.");
            props["revision"] = Str("The letter's revision from get_events, with option.");
            props["dismiss"] = Bool("Dismiss the letter instead of answering it, as right-clicking it does.");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "letterId");
        }

        private static Dictionary<string, object> RespondToQuestInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["questId"] = J(F("type", "integer"), F("minimum", 0), F("description", "The quest's id from list_quests."));
            props["action"] = EnumString("accept an offer; dismiss a quest to the Historical tab, or restore it.", "accept", "dismiss", "restore");
            props["reward"] = J(F("type", "integer"), F("minimum", 0), F("description", "For accept: the index of one of the quest's rewardChoices."));
            props["accepter"] = Str("For accept: a colonist's id from the quest's accepters.");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "questId", "action");
        }

        private static Dictionary<string, object> AnswerDialogInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["interactionId"] = Str("The dialog's interactionId.");
            props["page"] = J(F("type", "integer"), F("minimum", 1), F("description", "The page the options were read from."));
            props["option"] = Str("The option's id on that page.");
            props["value"] = J(F("type", "integer"), F("description", "For a count dialog: the count, within its valueRange."));
            props["cancel"] = Bool("Close the dialog as Escape does, instead of choosing an option.");
            props["aimId"] = Str("For an answer that asks for a target: a thing's ThingID or load id.");
            props["aimX"] = Int("For an answer that asks for a target: cell x.", 0, 1000);
            props["aimZ"] = Int("For an answer that asks for a target: cell z.", 0, 1000);
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "interactionId", "page");
        }

        private static Dictionary<string, object> AssignOwnerInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["buildingId"] = Str("The bed's or building's ThingID or load id.");
            props["pawnId"] = Str("The pawn's ThingID or load id.");
            props["action"] = EnumString("Defaults to assign.", "assign", "unassign");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "buildingId", "pawnId");
        }

        private static Dictionary<string, object> ChoosePawnActionInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["pawnId"] = Str("Pawn ThingID or load id.");
            props["targetId"] = Str("The thing the menu was read on, as in list_pawn_actions.");
            props["x"] = Int("The cell the menu was read on: x.", 0, 1000);
            props["z"] = Int("The cell the menu was read on: z.", 0, 1000);
            props["revision"] = Str("The menu's revision from list_pawn_actions.");
            props["option"] = Str("The option's id.");
            props["aimId"] = Str("For a mod's option that asks for a target: a thing's ThingID or load id.");
            props["aimX"] = Int("For a mod's option that asks for a target: cell x.", 0, 1000);
            props["aimZ"] = Int("For a mod's option that asks for a target: cell z.", 0, 1000);
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "pawnId", "revision", "option");
        }

        private static Dictionary<string, object> SetBuildingToggleInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["buildingId"] = Str("The building's ThingID or load id.");
            props["gizmo"] = Str("The toggle's id from list_gizmos.");
            props["revision"] = Str("The buttons' revision from list_gizmos.");
            props["on"] = Bool("Whether the toggle should be on.");
            props["targetTempC"] = Num("Instead of gizmo, revision and on: a cooler's or heater's target temperature in °C, as its +/- buttons set it.", -273.15, 1000);
            props["bedFor"] = EnumString("Instead of gizmo, revision and on: set a bed, and the other beds in its room, for colonists, prisoners or slaves (Ideology), as the bed's button does.", "colonist", "prisoner", "slave");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "buildingId");
        }

        private static Dictionary<string, object> UseGizmoInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["thingId"] = Str("The building's or pawn's ThingID or load id.");
            props["gizmo"] = Str("The button's id from list_gizmos.");
            props["revision"] = Str("The buttons' revision from list_gizmos.");
            props["on"] = Bool("For a toggle: whether it should be on.");
            props["targetId"] = Str("For a target button: a thing's or pawn's ThingID or load id.");
            props["x"] = Int("For a target button: cell x.", 0, 1000);
            props["z"] = Int("For a target button: cell z.", 0, 1000);
            props["destinationId"] = Str("For a two-step target (an ability's destination, or where a rocketswarm launcher's operator fires): a thing's or pawn's id.");
            props["destinationX"] = Int("For a two-step target: the destination's x.", 0, 1000);
            props["destinationZ"] = Int("For a two-step target: the destination's z.", 0, 1000);
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "thingId", "gizmo", "revision");
        }

        private static Dictionary<string, object> OperationWaitSeconds()
        {
            return J(F("type", "number"), F("minimum", 0), F("maximum", 30), F("description", "Seconds to wait for it to finish before replying."));
        }

        private static Dictionary<string, object> SaveGameInput()
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            props["name"] = Str("Save name: the file name without .rws, as list_saves shows it.");
            props["overwrite"] = Bool("Replace an existing save with this name.");
            props["requestId"] = SafeRetry();
            props["waitSeconds"] = OperationWaitSeconds();
            return ObjectSchema(props, "name");
        }

        private static Dictionary<string, object> ReplaceInput(bool load)
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            if (load)
            {
                props["name"] = Str("The save to load, as list_saves shows it.");
            }
            props["saveFirst"] = Str("Save the loaded colony under this name first. Give this or discardUnsaved when a colony is loaded.");
            props["discardUnsaved"] = Bool("Drop any unsaved changes to the loaded colony. Give this or saveFirst when a colony is loaded.");
            props["overwrite"] = Bool("Let saveFirst replace an existing save with that name.");
            props["requestId"] = SafeRetry();
            props["waitSeconds"] = OperationWaitSeconds();
            return load ? ObjectSchema(props, "name") : ObjectSchema(props);
        }

        private static ToolSpec RouteOnly(string handlerId, string method, string pathTemplate)
        {
            return new ToolSpec(handlerId, null, null, null, method, pathTemplate, new string[0], new string[0], null, null, false);
        }

        private static ToolSpec Get(string group, string handlerId, string name, string description, string pathTemplate, Dictionary<string, object> inputSchema, params string[] extraQueryKeys)
        {
            return new ToolSpec(handlerId, group, name, description, "GET", pathTemplate, SharedReadKeys.Concat(extraQueryKeys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray(), new string[0], inputSchema, ReadOnly(), true);
        }

        private static ToolSpec Put(string group, string handlerId, string name, string description, string pathTemplate, Dictionary<string, object> inputSchema, Dictionary<string, object> annotations, string[] bodyKeys)
        {
            return new ToolSpec(handlerId, group, name, description, "PUT", pathTemplate, new string[0], WithLoadGuard(inputSchema, bodyKeys), inputSchema, annotations, true);
        }

        private static ToolSpec Post(string group, string handlerId, string name, string description, string pathTemplate, Dictionary<string, object> inputSchema, Dictionary<string, object> annotations, string[] bodyKeys, params string[] queryKeys)
        {
            return new ToolSpec(handlerId, group, name, description, "POST", pathTemplate, queryKeys, WithLoadGuard(inputSchema, bodyKeys), inputSchema, annotations, true);
        }

        // Writes accept the loadId from an earlier response; the bridge refuses them after another load.
        private static string[] WithLoadGuard(Dictionary<string, object> inputSchema, string[] bodyKeys)
        {
            ((Dictionary<string, object>)inputSchema["properties"])["expectedLoadId"] = Str("loadId from a reply; refused after another load.");
            return bodyKeys.Concat(new[] { "expectedLoadId" }).ToArray();
        }

        private static Dictionary<string, object> CellRects(string description)
        {
            return J(
                F("type", "array"),
                F("maxItems", 20),
                F("description", description + " x,z is the south-west corner."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("x", Int("West edge.", 0, 1000)),
                        F("z", Int("South edge.", 0, 1000)),
                        F("width", Int("Columns; defaults to 1.", 1, 60)),
                        F("height", Int("Rows; defaults to 1.", 1, 60)))),
                    F("required", A("x", "z")),
                    F("additionalProperties", false))));
        }

        private static Dictionary<string, object> DesignateInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["kind"] = EnumString("Order to apply.", "forbid", "unforbid", "haul", "cut", "harvest", "chopWood", "mine", "deconstruct", "claim", "strip", "open", "uninstall", "releaseToWild", "paint", "removePaint", "extractTree", "extractSkull", "ejectFuel", "smoothFloor", "smoothWall", "removeFloor", "paintFloor", "removeFloorPaint", "removeFoundation", "cancel");
            props["thingIds"] = J(F("type", "array"), F("items", J(F("type", "string"))), F("maxItems", 300), F("description", "Ids of the things to order, such as items from find_things. Give these or rects."));
            props["rects"] = CellRects("Cells whose items or plants get the order. Give these or thingIds.");
            props["defName"] = Str("With rects, only things of this ThingDef, such as Plant_Berry or Plant_TreeOak; with allMap, the ThingDef to mark everywhere.");
            props["allMap"] = Bool("With defName and no rects: every explored thing of defName on the map, such as all MineableSteel (up to 3600).");
            props["color"] = Str("For paint and paintFloor: a structure ColorDef defName; a wrong one is refused with the list.");
            return ObjectSchema(props, "kind");
        }

        // How long a requestId is remembered: CommandReceipts.MaxReceipts in the loaded game.
        
        private static Dictionary<string, object> SetZoneInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["zoneId"] = Str("Zone id from list_zones. Omit to create a zone.");
            props["kind"] = EnumString("Zone kind. Required when creating; fishing needs Odyssey.", "stockpile", "growing", "fishing");
            props["fishing"] = ObjectSchema(J(
                F("allowed", Bool("Whether colonists fish here.")),
                F("mode", EnumString("As a bill: RepeatCount fishes count times, TargetCount until the colony has count fish, DoForever.", "RepeatCount", "TargetCount", "DoForever")),
                F("count", Int("The repeat count, or the fish to keep with TargetCount.", 0, 100000)),
                F("pauseWhenSatisfied", Bool("With TargetCount, pause at the target until fish fall to unpauseAt.")),
                F("unpauseAt", Int("Fish count at which a paused zone resumes; kept below the target.", 0, 100000)),
                F("targetPopulation", Num("Fish population to leave in the water, 0 to 1.", 0, 1))));
            props["add"] = CellRects("Cells to add.");
            props["remove"] = CellRects("Cells to remove from the zone.");
            props["delete"] = Bool("Delete the whole zone given by zoneId.");
            props["label"] = Str("New name for the zone.");
            props["requestId"] = SafeRetry("Id for safe retries of a create or delete.");
            return ObjectSchema(props);
        }

        private static Dictionary<string, object> SetStorageInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["zoneId"] = Str("Stockpile zone id from list_zones. Give this or buildingId.");
            props["buildingId"] = Str("Storage building id, such as a shelf, from list_buildings. Give this or zoneId.");
            props["priority"] = EnumString("Hauling priority.", "Low", "Normal", "Preferred", "Important", "Critical");
            props["allowAll"] = Bool("Allow everything the storage can hold, before allow and disallow.");
            props["disallowAll"] = Bool("Allow nothing, before allow and disallow.");
            props["allow"] = J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "ThingCategoryDef, ThingDef, or SpecialThingFilterDef names to allow."));
            props["disallow"] = J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "ThingCategoryDef, ThingDef, or SpecialThingFilterDef names to disallow."));
            return ObjectSchema(props);
        }

        private static Dictionary<string, object> SetGrowingZoneInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["zoneId"] = Str("Growing zone id from list_zones.");
            props["plant"] = Str("Plant defName to grow, such as Plant_Rice, Plant_Potato, Plant_Corn, or Plant_Cotton.");
            props["allowSow"] = Bool("Whether colonists sow the crop.");
            props["allowCut"] = Bool("Whether colonists cut other plants in the zone.");
            return ObjectSchema(props, "zoneId");
        }

        private static Dictionary<string, object> PlaceBlueprintInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["placements"] = J(
                F("type", "array"),
                F("minItems", 1),
                F("maxItems", 50),
                F("description", "Buildings to place, in order."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("def", Str("Building or floor defName, such as Campfire, FueledStove, Wall, or WoodPlankFloor.")),
                        F("stuff", Str("Material defName for buildings made from one, such as WoodLog, Steel, or BlocksGranite. Defaults to the game's choice.")),
                        F("x", Int("Position x.", 0, 1000)),
                        F("z", Int("Position z.", 0, 1000)),
                        F("rotation", EnumString("Facing. Defaults to the building's usual facing.", "north", "east", "south", "west")),
                        F("width", Int("For a one-cell building or floor: cells west to east from x, 1 to 50.", 1, 50)),
                        F("height", Int("For a one-cell building or floor: cells south to north from z, 1 to 50.", 1, 50)))),
                    F("required", A("def", "x", "z")),
                    F("additionalProperties", false))));
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "placements");
        }

        private static Dictionary<string, object> PolicyInput()
        {
            string care = "NoCare, NoMeds, HerbalOrWorse, NormalOrWorse, or Best.";
            Dictionary<string, object> props = J(
                F("kind", EnumString("Which kind of policy.", "apparel", "food", "drug", "reading", "medical")),
                F("mode", EnumString("What to do.", "create", "copy", "edit", "rename", "delete", "setDefault")),
                F("policyId", Str("A policy id from list_policies; for copy, the policy to duplicate.")),
                F("label", J(F("type", "string"), F("maxLength", 28), F("description", "New name: up to 28 letters, digits, spaces, apostrophes or hyphens."))),
                F("allowAll", Bool("Allow everything the policy can, before allow and disallow.")),
                F("disallowAll", Bool("Allow nothing, before allow and disallow.")),
                F("allow", J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "ThingCategoryDef, ThingDef, or SpecialThingFilterDef names to allow."))),
                F("disallow", J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "ThingCategoryDef, ThingDef, or SpecialThingFilterDef names to disallow."))),
                F("drugs", J(F("type", "array"), F("maxItems", 200), F("description", "Drug policy rows to change; list_policies with policyId lists them."), F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("drugDefName", Str("The drug.")),
                        F("forAddiction", Bool("Take for an addiction; addictive drugs only.")),
                        F("forJoy", Bool("Take for recreation; pleasure drugs only.")),
                        F("scheduled", Bool("Take on a schedule.")),
                        F("daysFrequency", J(F("type", "number"), F("minimum", 0.1), F("maximum", 25), F("description", "Days between scheduled doses."))),
                        F("onlyIfMoodBelow", J(F("type", "number"), F("minimum", 0.01), F("maximum", 1), F("description", "Scheduled only when mood is below this; 1 means always."))),
                        F("onlyIfJoyBelow", J(F("type", "number"), F("minimum", 0.01), F("maximum", 1), F("description", "Scheduled only when recreation is below this; 1 means always."))),
                        F("takeToInventory", J(F("type", "integer"), F("minimum", 0), F("description", "How many to carry."))))),
                    F("required", A("drugDefName")),
                    F("additionalProperties", false))))),
                F("medical", J(F("type", "object"), F("description", "For kind=medical: default care by group, each " + care + " slave needs Ideology; ghoul and entities need Anomaly."), F("properties", J(
                    F("colonist", Str(care)), F("prisoner", Str(care)), F("slave", Str(care)), F("ghoul", Str(care)), F("tamedAnimal", Str(care)),
                    F("friendlyFaction", Str(care)), F("neutralFaction", Str(care)), F("hostileFaction", Str(care)), F("noFaction", Str(care)),
                    F("wildlife", Str(care)), F("entities", Str(care)))), F("additionalProperties", false))),
                F("requestId", SafeRetry()));
            return ObjectSchema(props, "kind", "mode");
        }

        private static Dictionary<string, object> CaravanInput()
        {
            Dictionary<string, object> props = J(
                F("caravanId", Str("A caravan id from list_caravans.")),
                F("order", EnumString("What to do.", "move", "stop", "button")),
                F("tile", Str("For move: a tile as list_world gives it, such as 1234,0.")),
                F("option", Str("For move: an option list_caravans lists for that tile, by its text.")),
                F("gizmo", Str("For button: a button id from list_caravans with caravanId.")),
                F("revision", Str("For button: the revision from list_caravans with caravanId.")),
                F("on", Bool("For a toggle button: the state to set.")),
                F("pawns", J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "For split: ids of the pawns leaving in the new caravan."))),
                F("items", TransferItems("For split: items the new caravan takes.")),
                F("preview", Bool("For split: show what would happen without splitting.")),
                F("requestId", SafeRetry()));
            return ObjectSchema(props, "caravanId", "order");
        }

        private static Dictionary<string, object> TransferItems(string description)
        {
            return J(F("type", "array"), F("maxItems", 200), F("description", description + " Each by thingId (or defName when there is one row of it) with a count."), F("items", J(
                F("type", "object"),
                F("properties", J(
                    F("thingId", Str("An item id from preview.")),
                    F("defName", Str("The item's def, when preview lists one row of it.")),
                    F("count", J(F("type", "integer"), F("minimum", 0), F("description", "How many; 0 leaves it."))))),
                F("required", A("count")),
                F("additionalProperties", false))));
        }

        private static Dictionary<string, object> FormCaravanInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["pawns"] = J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "Ids of the pawns and animals that go; others stay. Omit to keep the game's choice."));
            props["items"] = TransferItems("Items to take.");
            props["destinationTile"] = Str("Where the caravan heads, as list_world gives tiles, such as 1234,0. Needed to form, optional to reform.");
            props["autoSupplies"] = Bool("Let the game choose food and medicine for the trip, as the window's checkbox does.");
            props["preview"] = Bool("Show the choices and estimate without forming.");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props);
        }

        private static Dictionary<string, object> SurgeryInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["pawnId"] = Str("Pawn ThingID or load id.");
            props["mode"] = EnumString("What to do.", "add", "remove", "move", "suspend", "resume");
            props["recipeDefName"] = Str("For add: an operation's recipeDefName from list_surgeries.");
            props["partIndex"] = Int("For add: the body part's partIndex from list_surgeries.", 0, 10000);
            props["xenogermId"] = Str("For add of a xenogerm implant (Biotech): the xenogerm's id from list_surgeries.");
            props["billId"] = Str("For remove, move, suspend, resume: a queued bill's id from list_surgeries or get_pawn.");
            props["position"] = Int("For move: the new place in the queue, 0 at the top.", 0, 100);
            props["confirm"] = Bool("For add: queue an operation the game asks about first.");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "pawnId", "mode");
        }

        private static Dictionary<string, object> TradeInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["traderId"] = Str("A trader id from get_trade.");
            props["caravanId"] = Str("Trade from this caravan (list_caravans) with a settlement where it stands, instead of on a map.");
            props["gift"] = Bool("Give the items (negative counts) to the trader's faction for goodwill, as the trade window's gift mode and a hostile settlement's Offer gifts do.");
            props["negotiatorId"] = Str("The colonist who negotiates; defaults to the best one who can.");
            props["items"] = J(
                F("type", "array"),
                F("minItems", 1),
                F("maxItems", 100),
                F("description", "What to buy and sell."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("id", Str("An item id from get_trade.")),
                        F("count", J(F("type", "integer"), F("description", "Positive to buy, negative to sell."))))),
                    F("required", A("id", "count")),
                    F("additionalProperties", false))));
            props["preview"] = Bool("Price the deal without trading.");
            props["acceptTraderShortFunds"] = Bool("Trade even when the trader cannot pay everything, as the window's confirmation allows.");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "traderId", "items");
        }

        private static Dictionary<string, object> InstallBuildingInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["thingId"] = Str("The building to move (list_buildings) or the minified item to install (find_things).");
            props["x"] = Int("Position x.", 0, 1000);
            props["z"] = Int("Position z.", 0, 1000);
            props["rotation"] = EnumString("Facing. Defaults to the building's current facing.", "north", "east", "south", "west");
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "thingId", "x", "z");
        }

        private static Dictionary<string, object> SetAreaInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["areaId"] = Str("\"home\", or an area id from list_zones: an allowed area, or the Build roof, No roof or Snow clear area. Omit to create an allowed area.");
            props["label"] = Str("Name for an allowed area.");
            props["add"] = CellRects("Cells to add to the area.");
            props["remove"] = CellRects("Cells to remove from the area.");
            props["delete"] = Bool("Delete the allowed area given by areaId.");
            props["requestId"] = SafeRetry("Id for safe retries of a create or delete.");
            return ObjectSchema(props);
        }

        private static Dictionary<string, object> OrderPawnInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["pawnId"] = Str("Pawn ThingID or load id.");
            props["order"] = EnumString("Order to give.", "equip", "wear", "move", "attack", "rescue", "tend", "clean");
            props["targetId"] = Str("What the order acts on: an item id from find_things for equip and wear, a pawn or building id for attack, a pawn id for rescue and tend; for clean a room id (get_environment, get_room) or a filth id (find_things filth=true). Not used by move.");
            props["x"] = Int("Cell x for move, or for clean the room at this cell (outdoors, filth within " + 5 + " cells).", 0, 1000);
            props["z"] = Int("Cell z for move or clean.", 0, 1000);
            props["queue"] = Bool("For equip, wear and clean: wait behind the pawn's current job and earlier orders instead of replacing them, like shift-click. An idle pawn starts at once.");
            props["requestId"] = SafeRetry("Id for safe retries: a repeat returns the first result, whatever its outcome, and never overrides a later order. The last " + CommandReceiptsKept + " calls are kept.");
            return ObjectSchema(props, "pawnId", "order");
        }

        private static Dictionary<string, object> DropGearInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["pawnId"] = Str("Pawn ThingID or load id.");
            props["thingId"] = Str("The weapon, apparel, or inventory item to drop: its id from get_pawn or list_pawns include=[\"gear\"].");
            props["count"] = Int("For an inventory stack: how many to drop. Defaults to the whole stack.", 1, 100000);
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "pawnId", "thingId");
        }

        private static Dictionary<string, object> AdvanceTimeInput()
        {
            Dictionary<string, object> schema = ObjectSchema(J(
                F("hours", J(F("type", "number"), F("minimum", 0.01), F("maximum", 24), F("description", "In-game hours to run, from 0.01 to 24. One hour is 2,500 ticks, about 42 seconds at Normal speed; 0.01 hours is 25 ticks, for following a fight closely."))),
                F("speed", EnumString("Speed while running. Defaults to Superfast. The game still drops to normal speed during danger, as it does for players. Ultrafast needs development mode.", "Normal", "Fast", "Superfast", "Ultrafast")),
                F("stopOn", J(
                    F("type", "array"),
                    F("items", EnumString("Condition.", "death", "downed", "injured", "mentalBreak", "hostiles", "lowFood", "threatLetter", "letter")),
                    F("description", "Conditions that stop the run early. Defaults to all but letter (any letter). injured: a new injury or bleeding; hostiles: a visible threat; lowFood: below the Low food alert's 4 nutrition per colonist. An empty list runs to the end."))),
                F("requestId", SafeRetry("Id for safe retries: a repeat returns the existing run.")),
                F("waitSeconds", WaitSeconds())),
                "hours");
            return schema;
        }

        private static Dictionary<string, object> WaitSeconds()
        {
            return J(F("type", "number"), F("minimum", 0), F("maximum", 30), F("description", "Seconds to wait for the run to end before replying."));
        }

        private static Dictionary<string, object> GameSettingsInput()
        {
            Dictionary<string, object> schema = ObjectSchema(J(
                F("storytellerDefName", Str("Selectable StorytellerDef defName from get_game_settings. Requires a loaded game.")),
                F("difficultyDefName", Str("Non-custom DifficultyDef defName from get_game_settings. Replaces the current difficulty with that preset; requires a loaded game.")),
                F("runInBackground", Bool("Keep RimWorld running while unfocused.")),
                F("pauseOnLoad", Bool("Pause when loading a game.")),
                F("automaticPauseMode", EnumString("Which events automatically pause the game.", "Never", "MajorThreat", "AnyThreat", "AnyLetter")),
                F("autosaveIntervalDays", J(F("type", "number"), F("enum", new[] { 0.5, 1.0, 3.0, 7.0, 14.0 }), F("description", "Autosave interval in game days, using the normal game options."))),
                F("volumeMaster", J(F("type", "number"), F("minimum", 0), F("maximum", 1), F("description", "Master volume from 0 to 1."))),
                F("volumeMusic", J(F("type", "number"), F("minimum", 0), F("maximum", 1), F("description", "Music volume from 0 to 1."))),
                F("learningHelper", Bool("Show the Learning helper's lessons.")),
                F("dismissLesson", Bool("Close the lesson note showing now (get_events lessons), as its close button does."))));
            schema["minProperties"] = 1;
            return schema;
        }

        private static string[] Body(params string[] keys)
        {
            return keys;
        }

        private static Dictionary<string, object> ReadOnly()
        {
            return J(F("readOnlyHint", true), F("openWorldHint", false));
        }

        private static Dictionary<string, object> IdempotentMutation()
        {
            return Mutation(true, false);
        }

        private static Dictionary<string, object> IdempotentDestructiveMutation()
        {
            return Mutation(true, true);
        }

        private static Dictionary<string, object> AdditiveMutation()
        {
            return Mutation(false, false);
        }

        private static Dictionary<string, object> Mutation(bool idempotent, bool destructive)
        {
            return J(
                F("readOnlyHint", false),
                F("idempotentHint", idempotent),
                F("destructiveHint", destructive),
                F("openWorldHint", false));
        }

        private static Dictionary<string, object> PawnAssignmentInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["pawnId"] = Str("Pawn ThingID or load id.");
            props["assignmentKind"] = EnumString("Assign-style setting to change.", "schedule", "policy", "medicalCare", "selfTend", "hostilityResponse", "allowedArea", "carryMedicine", "prisonerInteraction", "slaveInteraction");
            props["assignments"] = ScheduleAssignments();
            props["policyKind"] = EnumString("Required when assignmentKind is policy. Policy column to set.", "apparel", "food", "drug", "reading");
            props["policyId"] = Str("Required when assignmentKind is policy. Policy id returned by list_pawns include=[\"assignmentOptions\"].");
            props["care"] = EnumString("Required when assignmentKind is medicalCare. Medical care category.", "NoCare", "NoMeds", "HerbalOrWorse", "NormalOrWorse", "Best");
            props["enabled"] = Bool("Required for selfTend, and for a prisoner mode the tab shows as a checkbox (such as hemogen farming): on or off.");
            props["mode"] = EnumString("Required when assignmentKind is hostilityResponse. Hostility response mode.", "Ignore", "Attack", "Flee");
            props["areaId"] = Str("Required when assignmentKind is allowedArea. Area id from assignmentOptions, or unrestricted to clear it.");
            props["count"] = Int("Required when assignmentKind is carryMedicine. Medicine count to carry.", 0, 3);
            props["medicineDefName"] = Str("Optional when assignmentKind is carryMedicine. Medicine ThingDef defName from assignmentOptions; omit to keep the current medicine.");
            props["interactionModeDefName"] = Str("For prisonerInteraction or slaveInteraction: a mode defName from assignmentOptions, such as AttemptRecruit, ReduceResistance, Release or Suppress. Checkbox modes (hemogen farming) also take enabled.");
            props["confirm"] = Bool("For slaveInteraction: execute a slave of a faction not hostile to the colony after reading the game's warning.");
            return ObjectSchema(props, "pawnId", "assignmentKind");
        }

        private static Dictionary<string, object> SetBillInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["id"] = Str("Bill id returned by list_production or get_workshop.");
            props["mode"] = EnumString("Update fields on the bill, delete it, or move it in its workbench's list.", "update", "delete", "move");
            props["position"] = Int("For move: the new place in the list, 0 at the top.", 0, 100);
            AddBillSettingProperties(props);
            props["requestId"] = SafeRetry("Id for safe retries of a delete.");
            return ObjectSchema(props, "id", "mode");
        }

        private static Dictionary<string, object> AddBillToWorkshopInput()
        {
            Dictionary<string, object> props = MapProperty();
            props["workshopId"] = Str("Workshop ThingID or load id from list_workshops.");
            props["recipeDefName"] = Str("RecipeDef defName from list_workshops include=[\"recipes\"] or get_workshop.");
            // The settings mean what set_bill says; their descriptions are given there once.
            AddBillSettingProperties(props);
            StripDescriptions(props, "mapId", "workshopId", "recipeDefName");
            props["requestId"] = SafeRetry("Id for safe retries: a repeat returns the bill it added.");
            return ObjectSchema(props, "workshopId", "recipeDefName");
        }

        private static void StripDescriptions(Dictionary<string, object> props, params string[] keep)
        {
            foreach (KeyValuePair<string, object> prop in props)
            {
                if (!keep.Contains(prop.Key))
                {
                    ((Dictionary<string, object>)prop.Value).Remove("description");
                }
            }
        }

        private static void AddBillSettingProperties(Dictionary<string, object> props)
        {
            props["suspended"] = Bool("Whether the bill should be suspended.");
            props["repeatModeDefName"] = J(F("type", "string"), F("description", "BillRepeatModeDef defName from search_defs kind=billRepeatMode."), F("examples", A("Forever", "RepeatCount", "TargetCount")));
            props["repeatCount"] = Int("Repeat count for RepeatCount mode.", 1, 999999);
            props["targetCount"] = Int("Target count for TargetCount mode.", 1, 999999);
            props["pauseWhenSatisfied"] = Bool("Whether the bill pauses when its target is satisfied.");
            props["unpauseWhenYouHave"] = Int("Inventory count where a paused bill can unpause. Must be less than targetCount.", 0, 999998);
            props["ingredientSearchRadius"] = J(F("type", "number"), F("minimum", 3), F("maximum", 999), F("description", "Ingredient search radius in cells. 100 or more means unlimited and is stored as 999."));
            props["allowedSkillMin"] = Int("Minimum allowed pawn skill.", 0, 20);
            props["allowedSkillMax"] = Int("Maximum allowed pawn skill.", 0, 20);
            props["storeModeDefName"] = J(F("type", "string"), F("description", "BillStoreModeDef defName from search_defs kind=billStoreMode. SpecificStockpile also requires storeZoneId."), F("examples", A("DropOnFloor", "BestStockpile", "SpecificStockpile")));
            props["storeZoneId"] = Str("Stockpile zone id from list_zones. Required only when storeModeDefName is SpecificStockpile.");
            props["ingredientAllowAll"] = Bool("Allow every ingredient the recipe can use, before ingredientAllow and ingredientDisallow.");
            props["ingredientDisallowAll"] = Bool("Allow no ingredients, before ingredientAllow and ingredientDisallow.");
            props["ingredientAllow"] = J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "ThingCategoryDef, ThingDef, or SpecialThingFilterDef names the bill may use, as set_storage takes them."));
            props["ingredientDisallow"] = J(F("type", "array"), F("items", J(F("type", "string"))), F("description", "ThingCategoryDef, ThingDef, or SpecialThingFilterDef names the bill may not use."));
            props["worker"] = Str("Who may do the bill: a colonist id from list_pawns, or anyone, anySlave (Ideology), anyMech or anyNonMech (Biotech). A colonist the bill window greys out is refused.");
            props["countEquipped"] = Bool("TargetCount: count items worn or equipped by colonists.");
            props["countTainted"] = Bool("TargetCount: count tainted apparel.");
            props["countHitPointsMin"] = J(F("type", "number"), F("minimum", 0), F("maximum", 1), F("description", "TargetCount: count only items with at least this fraction of hit points; give with countHitPointsMax."));
            props["countHitPointsMax"] = J(F("type", "number"), F("minimum", 0), F("maximum", 1), F("description", "TargetCount: count only items with at most this fraction of hit points."));
            props["countQualityMin"] = EnumString("TargetCount: lowest quality counted; give with countQualityMax.", "Awful", "Poor", "Normal", "Good", "Excellent", "Masterwork", "Legendary");
            props["countQualityMax"] = EnumString("TargetCount: highest quality counted.", "Awful", "Poor", "Normal", "Good", "Excellent", "Masterwork", "Legendary");
            props["countLimitToAllowedStuff"] = Bool("TargetCount: count only items made of materials the ingredient filter allows.");
            props["countZoneId"] = Str("TargetCount: count only in this stockpile (from list_zones), or everywhere.");
        }

        private static Dictionary<string, object> Input(params ToolProperty[] properties)
        {
            return Input(null, properties);
        }

        private static Dictionary<string, object> Required(ToolProperty requiredProperty, params ToolProperty[] optionalProperties)
        {
            return Input(new[] { requiredProperty.Name }, new[] { requiredProperty }.Concat(optionalProperties).ToArray());
        }

        private static Dictionary<string, object> RequiredWithMap(params ToolProperty[] properties)
        {
            return InputWithOptionalMap(true, properties.Select(property => property.Name).ToArray(), properties);
        }

        private static Dictionary<string, object> RequiredOnly(params ToolProperty[] properties)
        {
            return InputWithOptionalMap(false, properties.Select(property => property.Name).ToArray(), properties);
        }

        private static Dictionary<string, object> InputWithOptionalMap(bool includeMapId, string[] required, params ToolProperty[] properties)
        {
            Dictionary<string, object> props = includeMapId ? MapProperty() : new Dictionary<string, object>();
            foreach (ToolProperty property in properties)
            {
                props[property.Name] = property.Schema;
            }
            return ObjectSchema(props, required);
        }

        private static Dictionary<string, object> Input(string[] required, params ToolProperty[] properties)
        {
            Dictionary<string, object> props = new Dictionary<string, object>();
            foreach (ToolProperty property in properties)
            {
                props[property.Name] = property.Schema;
            }
            return ObjectSchema(props, required ?? new string[0]);
        }

        private static Dictionary<string, object> ObjectSchema(Dictionary<string, object> properties, params string[] required)
        {
            return J(
                F("type", "object"),
                F("properties", properties),
                F("required", required),
                F("additionalProperties", false));
        }

        private static ToolProperty Prop(string name, Dictionary<string, object> schema)
        {
            return new ToolProperty(name, schema);
        }

        // The read controls. Each tool offers only those its handler reads, so none sits unused in
        // the tool list.
        private static ToolProperty MapId()
        {
            return Prop("mapId", Str("Defaults to the current map."));
        }

        private static ToolProperty Detail()
        {
            return Prop("detail", EnumString("Defaults to summary; full adds every include section.", "summary", "normal", "full"));
        }

        // The bridge refuses a section not listed here.
        private static ToolProperty Include(params string[] sections)
        {
            return Prop("include", J(F("type", "array"), F("items", J(F("type", "string"), F("enum", sections))), F("description", "Extra sections to add.")));
        }

        private static ToolProperty Limit()
        {
            return Prop("limit", Int("Page size; defaults to 50.", 1, 200));
        }

        private static ToolProperty Cursor()
        {
            return Prop("cursor", J(F("type", "integer"), F("minimum", 0), F("description", "nextCursor from the previous page.")));
        }

        private static Dictionary<string, object> MapProperty()
        {
            return J(F("mapId", Str("Defaults to the current map.")));
        }

        // A property, so the tool list built in a field initializer above never finds it unset.
        private static string[] PawnSections
        {
            get { return new[] { "needs", "thoughts", "health", "skills", "work", "assignments", "training", "gear", "relations", "royalty" }; }
        }

        // Only the four list tools that can answer with ids alone take idsOnly.
        private static ToolProperty IdsOnly()
        {
            return Prop("idsOnly", Bool("Return only ids."));
        }

        // Tools that page but read no map, detail, or sections.
        private static Dictionary<string, object> PagedInput()
        {
            return Input(Limit(), Cursor());
        }

        private static Dictionary<string, object> Str(string description)
        {
            return J(F("type", "string"), F("description", description));
        }

        private static Dictionary<string, object> Bool(string description)
        {
            return J(F("type", "boolean"), F("description", description));
        }

        private static Dictionary<string, object> Int(string description, int minimum, int maximum)
        {
            return J(F("type", "integer"), F("minimum", minimum), F("maximum", maximum), F("description", description));
        }

        private static Dictionary<string, object> Num(string description, double minimum, double maximum)
        {
            return J(F("type", "number"), F("minimum", minimum), F("maximum", maximum), F("description", description));
        }

        private static Dictionary<string, object> EnumString(string description, params string[] values)
        {
            return J(F("type", "string"), F("enum", values), F("description", description));
        }

        private static Dictionary<string, object> ScheduleAssignments()
        {
            return J(
                F("type", "array"),
                F("minItems", 1),
                F("description", "Required when assignmentKind is schedule. Ranges are half-open, non-overlapping, and use hours 0 through 24."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("startHour", Int("Inclusive start hour from 0 to 23.", 0, 23)),
                        F("endHour", Int("Exclusive end hour from 1 to 24.", 1, 24)),
                        F("assignmentDefName", Str("TimeAssignmentDef defName, such as Anything, Work, Joy, Sleep, or Meditate.")))),
                    F("required", A("startHour", "endHour", "assignmentDefName")),
                    F("additionalProperties", false))));
        }

        private static Dictionary<string, object> AutoSlaughterInput()
        {
            Func<string, Dictionary<string, object>> limit = description => J(F("type", "integer"), F("minimum", -1), F("description", description + " -1 is no limit."));
            Dictionary<string, object> props = MapProperty();
            props["entries"] = J(F("type", "array"), F("minItems", 1), F("maxItems", 200), F("description", "Animal kinds to change."), F("items", J(
                F("type", "object"),
                F("properties", J(
                    F("defName", Str("The animal kind, from get_auto_slaughter.")),
                    F("maxTotal", limit("Most to keep.")),
                    F("maxMales", limit("Most adult males.")),
                    F("maxMalesYoung", limit("Most young males.")),
                    F("maxFemales", limit("Most adult females.")),
                    F("maxFemalesYoung", limit("Most young females.")),
                    F("allowSlaughterPregnant", Bool("Pregnant animals may be slaughtered.")),
                    F("allowSlaughterBonded", Bool("Bonded animals may be slaughtered.")))),
                F("required", A("defName")),
                F("additionalProperties", false))));
            props["requestId"] = SafeRetry();
            return ObjectSchema(props, "entries");
        }

        private static Dictionary<string, object> TrainingAssignments()
        {
            return J(
                F("type", "array"),
                F("minItems", 1),
                F("description", "Training desired-state changes for one colony animal."),
                F("items", J(
                    F("type", "object"),
                    F("properties", J(
                        F("trainableDefName", Str("TrainableDef defName, such as Tameness, Obedience, or Release.")),
                        F("wanted", Bool("Whether this trainable should be wanted.")))),
                    F("required", A("trainableDefName", "wanted")),
                    F("additionalProperties", false))));
        }

        private static Dictionary<string, object> AnimalDesignationAction()
        {
            return EnumString("Animal designation action. none clears hunt, tame, and slaughter designations.", "hunt", "tame", "slaughter", "none");
        }

        private static Dictionary<string, object> DefKind()
        {
            return J(
                F("type", "string"),
                F("description", "Def type without the Def suffix, an alias such as research, or all."),
                F("examples", A("thing", "hediff", "ability", "trainable", "billStoreMode", "billRepeatMode", "timeAssignment", "all")));
        }

        private static Dictionary<string, object> BuildingCategory()
        {
            return J(
                F("type", "string"),
                F("description", "Optional building category or defName substring. Known categories: production, power, bed, storage."),
                F("examples", A("production", "power", "bed", "storage", "Shelf")));
        }

        private static Dictionary<string, object> PawnFilter()
        {
            return EnumString("Pawn filter to list. Defaults to core.", "core", "colonist", "colonists", "slave", "slaves", "prisoner", "prisoners", "guest", "guests", "colonyAnimal", "colonyAnimals", "wildAnimal", "wildAnimals", "hostile", "hostiles", "animals", "wildlife", "threats", "other", "others", "designated", "all");
        }

        private static IEnumerable<string> PathCaptures(string template)
        {
            foreach (string segment in template.Split('/'))
            {
                if (segment.Length > 2 && segment[0] == '{' && segment[segment.Length - 1] == '}')
                {
                    yield return segment.Substring(1, segment.Length - 2);
                }
            }
        }

        private static bool SchemaHasProperty(Dictionary<string, object> schema, string name)
        {
            object properties;
            if (schema == null || !schema.TryGetValue("properties", out properties))
            {
                return false;
            }
            Dictionary<string, object> typed = properties as Dictionary<string, object>;
            return typed != null && typed.ContainsKey(name);
        }

        private static object[] A(params object[] items)
        {
            return items;
        }

        private static KeyValuePair<string, object> F(string name, object value)
        {
            return new KeyValuePair<string, object>(name, value);
        }

        private static Dictionary<string, object> J(params KeyValuePair<string, object>[] fields)
        {
            Dictionary<string, object> json = new Dictionary<string, object>();
            foreach (KeyValuePair<string, object> field in fields)
            {
                json[field.Key] = field.Value;
            }
            return json;
        }
    }
}
