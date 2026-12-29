# RimMCP

<a href="https://steamcommunity.com/sharedfiles/filedetails/?id=3809698070"><img src="RiMCP/About/Preview.png" alt="RimMCP: agentic intelligence for the Rim" width="640"></a>

**[RimMCP - AI Agents for RimWorld (MCP)](https://steamcommunity.com/sharedfiles/filedetails/?id=3809698070)** on the Steam Workshop

RimMCP is a RimWorld mod that connects MCP-compatible clients to a live colony. The mod runs inside RimWorld and hosts a token-protected HTTP endpoint on `127.0.0.1`. MCP clients can then use the bundled stdio proxy.

RimMCP 2.0 supports RimWorld 1.7 only: it is built for 1.7's .NET 10 runtime against 1.7's own assemblies and does not load in RimWorld 1.6. For 1.6, stay on RimMCP 1.x (1.2.0).

Current MCP tools:

| Area | Tools | Use these for |
| --- | --- | --- |
| Colony overview | `get_game_context`, `get_colony_status` | Current map, time, paused state, selected game speed, storyteller/difficulty, loaded mods, colony dashboard, top risks, and food in nutrition with days left, what will rot soon, and its recent trend. |
| Mods and logs | `list_mods`, `get_mod`, `get_game_log` | Inspect loaded/installed mods, load order, loader warnings, settings panel names, and retained game logs with optional stack traces. |
| Game settings | `get_game_settings`, `set_game_settings` | Read or change storyteller/difficulty presets, background running, pause options, autosave interval, master/music volume, and the Learning helper (turn it off, or close its lesson note, which `get_events` shows). |
| Pawns and work | `list_pawns`, `get_pawn`, `list_work`, `set_pawn_drafted`, `set_pawn_work_priority`, `set_work_priorities`, `set_pawn_assignment`, `rename_pawn`, `banish_pawn`, `use_permit` | Inspect colonists, prisoners, animals, threats, work priorities, schedules, policies, medical care, allowed areas, and other Assign-tab settings; set prisoner and slave modes (wardens carry them out over time; a prisoner's assignments show resistance, each warden's reduction per talk and why no talk happens), rename colonists and animals, and banish after reading the game's warning. With Royalty, `get_pawn` shows titles, honor and permits, and `use_permit` calls royal aid, with its target. A pawn's health lists each lowered capacity with what lowers it, and a downed pawn says why by the game's own rule. |
| Production | `list_production`, `get_bill`, `set_bill`, `list_workshops`, `get_workshop`, `add_bill_to_workshop` | Inspect bills and workbenches, see whether each bill will run and what stops it, add new bills, update bill settings, suspend bills, or delete bills. Set a bill's ingredient filter, who may do it, and what a target-count bill counts, and reorder bills. |
| Map state | `list_resources`, `list_zones`, `get_zone`, `list_buildings`, `get_building`, `get_environment`, `get_room`, `get_power`, `list_threats` | Inspect stockpiles, growing zones, buildings, storage contents, weather, rooms, power grids, hazards, fires, and hostile activity. A building that is off says why, and a broken-down one what its repair needs and who would do it. |
| Items, map view and placement | `find_things`, `get_map_view`, `check_placement`, `check_reachable`, `find_mineables` | Find items with positions, stack sizes, forbidden state and storage; see part of the map as a character grid with colonists, pawns, blueprints, and optional roof and order layers; check where a building or floor fits, with warnings for doors it blocks or rooms it shuts off, the sides a cooler, vent or heater would have, and whether a powered building would be wired to a power net; check whether colonists can reach a thing or cell, and a room's doors; find ore by kind, in clusters with yield and distance. Unexplored areas stay hidden. |
| Zones, storage, areas and owners | `set_zone`, `set_storage`, `set_growing_zone`, `set_area`, `assign_owner` | Create and edit stockpiles and growing zones, set what storage accepts and its priority, choose a zone's crop, paint the Home, allowed, Build roof, No roof and Snow clear areas, and assign beds, thrones and other buildings to their owners. Each rejected cell is listed with its reason, and growing zones report what stops them, such as the season. (`list_buildings` and a pawn's assignments show owners). Create fishing zones (Odyssey) and set their Fishing tab. |
| Orders | `designate`, `place_blueprint`, `install_building`, `order_pawn`, `drop_gear`, `style_pawn`, `list_plans`, `set_plan` | Forbid, unforbid, haul, cut, harvest, chop wood, mine, deconstruct, claim, strip, open, uninstall, release to the wild, smooth floors and walls, remove floors or foundations, paint buildings and floors or remove paint, extract trees and skulls, eject fuel, or cancel; place blueprints and floors for colonists to build, one by one or over an area; move a building or install a minified one, as the Reinstall and Install buttons do; order a pawn to equip a weapon or wear apparel (at once or queued like shift-click), or, drafted, to move, attack, rescue, or tend; and have a pawn drop its weapon, a worn apparel item, or some or all of an inventory stack, as the Gear tab's drop button does. All with the game's own checks. Restyle a colonist at a styling station. Plan cells in a color, and rename, hide or delete plans. |
| Right-click menu and buttons | `list_pawn_actions`, `choose_pawn_action`, `list_gizmos`, `set_building_toggle`, `use_gizmo` | Give the orders a pawn's right-click menu offers, such as capturing, arresting, stripping, or prioritizing a job, and press the buttons a selected building or pawn shows: power switches, holding a door open, a turret's hold fire, a mortar's attack, firing the rocketswarm launcher (the operating colonist, then where to fire; `get_building` judges a shot first), or an ability on a target. Options and buttons come from the game's own lists and are chosen as a click does, a target is checked with the button's own rules before it is given, and flows agents cannot finish are listed as unsupported with why and refused before anything runs (the pilot console's own buttons point at the gravship tools). Others point at their own tools: trading, caravans, transport pods, rituals and the bestowing ceremony, styling, royal aid, entity capture and the comms console. Mods' options and buttons work too, marked with their mod. |
| Policies | `list_policies`, `set_policy` | See apparel, food, drug and reading policies and the default medical care. Create, duplicate, rename, delete and set the default policy as the Manage windows do, edit what a policy allows (as `set_storage` edits storage) or a drug policy's rows, and set the default medical care per group. |
| Surgery | `list_surgeries`, `set_surgery` | See a pawn's Operations tab: queued surgery and the operations offered now, per body part, with why any is greyed out. Queue an operation, with the game's questions and warnings, and remove, reorder, suspend or resume queued ones. `get_pawn` shows queued operations under health. Each surgeon is marked whether it may do the operation and why not (ideoligion, doctoring, restrictions, skill), and an operation nobody may do is called out. |
| Genes and mechs (Biotech) | `create_xenogerm`, `list_mech_groups`, `set_mech_group` | Create a xenogerm at a gene assembler from the connected genepacks, with a name, as the Recombine window does; implant one with `set_surgery`. See and set mechanitors' control groups: work mode, recharge thresholds, and which mechs are in each. |
| Entities (Anomaly) | `list_entities`, `set_entity` | Read the entity codex, held entities with their containment, escape interval and study progress, and capturable ones. Set a held entity's containment mode and bioferrite extraction, or capture or transfer an entity to a holding platform. The void monolith is activated with `use_gizmo` or the right-click menu, and its confirmation is answered with `answer_dialog`. |
| Trading | `get_trade`, `trade` | See the traders a colonist can reach now, caravans on the map and ships in orbit, and a trader's list as the trade window shows it: stock, the colony's goods, and buy and sell prices for the negotiator. Buy, sell or give gifts for goodwill without the window, priced first if wanted, with the game's own acceptance check, so prices, silver and faction rules apply. With `caravanId`, trade or give gifts from a caravan at a settlement. |
| Animals | `designate_animal`, `designate_animals`, `set_animal_training`, `set_animal_settings`, `get_auto_slaughter`, `set_auto_slaughter`, `set_pen` | Choose masters and following, auto-slaughter limits, and which animals each pen takes. Set hunt/tame/slaughter designations (`list_pawns` shows them, and `filter=designated` lists the marked pawns) and colony animal training flags. `list_pawns filter=wildAnimals groupBy=species` sums the wild animals up by species: groups and where they are, meat and leather, the chance to turn on a hunter, and the tame chance. `designate_animals` marks the nearest few of a species to hunt or tame. |
| Research and ideology | `get_research`, `set_research_project`, `list_ideoligions`, `get_ideoligion`, `start_ritual`, `reform_ideoligion` | Inspect or choose research, see what stops it progressing, and inspect Ideology data when the expansion is active: roles with holders and eligible members, rituals and where they can be held. Start a ritual with chosen roles, and give or take ideoligion roles by the role change ritual. Hold a Royalty bestowing ceremony, a speech or other ritual ability, or anima tree linking. Reform a fluid ideoligion once it has the development points. |
| Time | `set_game_speed`, `advance_time`, `get_advance` | Pause or set the speed, or run the game for a set time, from 25 ticks to 24 in-game hours, and pause again. A run stops early on deaths, downed or injured colonists, mental breaks, hostiles, low food, or threat letters, and reports what happened. |
| Watches | `set_watch`, `list_watches`, `cancel_watch`, `list_watch_events`, `set_notifications` | Be told when something happens instead of polling: a pawn's mood, needs, job, downing or death; a blueprint finished; stored resources; a room's temperature; research; a bill or an operation done; a letter or alert. A watch is a condition, held for some game hours if wanted, firing once or repeating. Fired watches, and every letter, on-screen message and alert with a severity, are JSON lines in one file under the game's save-data folder: follow it with `tail -F` (a filter after it must be line-buffered, such as `grep --line-buffered`) or read it with `list_watch_events`. Flapping alerts are filtered; `set_notifications` or the Activity tab chooses what is written, and `list_watches` says what is held back and whether the feed runs now (only while agents are on and a watch is set or an agent asked anything in the last 10 minutes). Agents: the agent reference (`Docs/agent-reference/README.md` in the mod; `get_game_context` gives its path as `agentReference`) explains what each letter, alert, message and game rule means for play, and the `rimcp-events` skill (`Skills/rimcp-events/SKILL.md` in the mod; `list_watches` gives its path as `skillFile`) says how to follow and catch up on the feed. |
| Events and decisions | `get_events`, `list_quests`, `answer_letter`, `respond_to_quest`, `answer_dialog`, `choose_growth_moment`, `tell_player` | See what the game is telling the player: alerts with the pawns, things, or places they concern, letters waiting with a choice letter's options, and the History tab's letters and messages, page by page from where the agent last read. Quests are listed as the Quests tab shows them, with whether each offer can be accepted, its rewards, and who can accept it. Answer letters and accept, dismiss, or restore quests through the game's own dialogs and checks; a question that follows, such as an "are you sure?", is answered page by page, and stays on screen so the player can answer it instead. Conversations the game opens by itself, such as a comms console call to a faction, are answered the same way, and a child's growth moment with `choose_growth_moment`. Decisions show in game, and an agent can tell the player what it is doing, or send a letter when something needs a look. |
| Caravans | `list_caravans`, `form_caravan`, `order_caravan` | Form a caravan from a map (or reform one on a map being left) with chosen pawns, items and destination, previewing mass, food and travel days; see the colony's caravans on the world map (members, items, food, mass, destination, buttons) and what a tile offers them; send them to a tile or a world object's option (visit, trade, attack on arrival), stop them, split them, or press their buttons such as settle or camp. |
| Transport pods | `list_transporters`, `load_transporters`, `launch_transporters` | Load pods or a shuttle with chosen pawns and items, and launch them to a tile within fuel range to land, visit, give gifts, form a caravan or attack. |
| Gravship (Odyssey) | `get_gravship`, `launch_gravship`, `land_gravship` | Read a gravship as its pilot console shows it: whether it can launch and why not, fuel and range, cooldown, blocked thrusters, who can pilot, and what a launch would leave behind. Preview a destination and get suggested ones the game's tile picker accepts. Launch it: a preview changes nothing; `confirm=true` starts the launch ritual (pilot, copilot, who boards) and gives the tile picker the destination. The game's own confirmations come to `answer_dialog`. Place the landing area with the Move button's checks, then land or abort. |
| World and defs | `list_world`, `search_defs`, `get_def` | Inspect factions, world objects, and loaded definitions with their defining mod when known. `get_def` on a drug with `pawnId`, or the drug in `list_pawn_actions`, previews one dose for that pawn: hediffs, capacities against the downed thresholds, mood, addiction, tolerance and overdose. |
| Sessions | `list_saves`, `save_game`, `load_game`, `leave_game`, `get_operation`, `cancel_operation` | List saves, and save, load, or return to the main menu. Each runs as an operation that keeps reporting through loads. A save counts only once verified, and replacing a loaded colony always asks for a save first or an explicit discard. |
| New games | `list_scenarios`, `get_setup`, `start_setup`, `set_setup_storyteller`, `generate_world`, `find_starting_sites`, `choose_starting_site`, `set_setup_ideoligion`, `edit_setup_ideoligion`, `set_starting_pawns`, `start_game`, `setup_back`, `cancel_setup`, `answer_confirmation` | Set up a new colony through the game's own screens, in view: scenario, storyteller and difficulty (a preset or custom), world, starting site (searched by biome, terrain, water, climate, growing period and distance to other factions), ideoligion (classic, a preset, a saved one, or a custom fixed or fluid one, with its memes, precepts, rituals, roles, buildings and the rest edited under the screen's rules), and colonists arranged, given age and xenotype preferences, and rerolled until they meet skill, trait, work, xenotype and age criteria. Each change takes the setup revision the agent last read, a change by the player stops the agent's next step, and the player approves the start. Screens RimMCP does not drive are left to the player. |

Most tools accept the same optional read controls:

- `mapId`: select a specific loaded map; defaults to the current map.
- `detail`: `summary`, `normal`, or `full`; defaults to compact `summary` (`get_pawn` to `normal`). An unknown value is refused.
- `include`: request specific heavier sections without switching to full detail, such as animal `training`.
- `limit` and `cursor`: page large lists deterministically; every `list_` tool pages, and `nextCursor` says where the next page starts. List rows give an id, a label and what you need to choose one; catalogs and each row's detail come with `detail=normal` or an `include`.
- `idsOnly`: return identifiers only when supported by the list tool.

Tool responses use a shared envelope:

```json
{
  "schemaVersion": "1",
  "tick": 12345,
  "mapId": "1",
  "truncated": false,
  "data": {}
}
```

The MCP proxy mirrors the structuredContent JSON in text content for clients that do not read structured tool results yet (**cough, cough** opencode).

## Using The Mod

1. Open the RimMCP mod settings page.
2. On the **Connection** tab, click **Copy MCP config** to copy the MCP configuration including the URL and token.
3. Configure your preferred Agentic client with MCP support. (Most agents can configure themselves given the MCP config info)
4. Choose what agents may do on the **Access** tab. New installs start with **Full control**. Pick **Control** (everything but game settings and game setup), **Administration** (reads, colony settings and time control), or **Read only**. To go further, turn whole groups on or off (Observe, Diagnostics, Time, Administration, Orders, Pawn control, Decisions, Game settings and Game setup), or open a group and switch single tools; search finds a tool by name or description. Agents see only the tools that are on, and their tool list updates when you change it. Settings from earlier versions carry over: Allow changes on becomes Full control, and off becomes Read only.

**Agents on** at the top of the settings is the master switch: off stops the bridge, and your access choices are kept for when you turn it back on. In game, the RimMCP button on the bottom bar shows whether agents are on and working, and its tooltip the latest things they did; click it to open the **Agent log**, pause agents, change the access level, or open the settings. The agent log lists every change agents made this session, in plain words, with whether it was done, partly done, refused and why, or is still in progress, and which client made it; click an entry to jump to what it acted on. A cursor named for the agent glides over the map to where it acts, and what agents say and decide shows in bubbles above the RimMCP button: click one to jump to what it is about, or right-click to dismiss it. The **Activity** tab chooses which agent changes show (off, decisions and notes, or every change), turns the cursor off, counts each tool's calls, and lists recent requests. On the **Safety** tab, **Unattended game setup** lets agents answer the game's questions during setup and start the colony without asking you; it is off by default. **Mods' menu options and buttons**, on by default, lets agents use what mods add to right-click menus and buttons; RimMCP cannot check those before they run, so they run as your click would, with a target checked against the mod's own rules.

If you want MCP to work while RimWorld is alt-tabbed or minimized, enable RimWorld's **Run in background** setting. Otherwise requests will timeout when the game is not in focus.

Current command HTTP endpoints:

- `PUT /v1/pawns/{pawnId}/drafted`
- `PUT /v1/pawns/{pawnId}/work/{workTypeDefName}`
- `PUT /v1/pawns/{pawnId}/assignments/{assignmentKind}`
- `PUT /v1/bills/{id}`
- `POST /v1/workshops/{workshopId}/bills`
- `PUT /v1/animals/{pawnId}/designation`
- `PUT /v1/animals/{pawnId}/training`
- `PUT /v1/research/current`
- `PUT /v1/time/speed`
- `POST /v1/time/advance`
- `PUT /v1/designations`
- `PUT /v1/zones`
- `PUT /v1/storage`
- `PUT /v1/areas`
- `POST /v1/pawns/{pawnId}/orders`
- `POST /v1/pawns/{pawnId}/drop`
- `POST /v1/install`
- `POST /v1/trade`
- `POST /v1/pawns/{pawnId}/surgeries`
- `PUT /v1/policies`

## Building From Source

Requirements:

- RimWorld 1.7 reference DLLs: a RimWorld 1.7 install, or the `Krafs.Rimworld.Ref` 1.7 package
- .NET 10 SDK, or Docker (see below)
- Rust (the toolchain is pinned in `rust-toolchain.toml`)
- Python 3
- A native C/C++ toolchain.
- Linux requires `musl-tools`

On macOS with Homebrew:

```sh
brew install --cask dotnet-sdk
```

Build the RimWorld mod DLL against **RimWorld 1.7**. RimWorld 1.7 runs on .NET 10, keeps its assemblies in the game's install folder, and uses `UnityStubs.dll` in place of the Unity modules. Set `RimWorldManagedPath` to the folder holding `Assembly-CSharp.dll` and `UnityStubs.dll`: the game's install folder (for Steam on Linux, `~/.local/share/Steam/steamapps/common/RimWorld`), or the `ref/net10.0` folder of the [`Krafs.Rimworld.Ref`](https://www.nuget.org/packages/Krafs.Rimworld.Ref) 1.7 package, which CI uses:

```sh
dotnet build RiMCP/Source/RiMCP.csproj -c Release \
  -p:RimWorldManagedPath="/path/to/RimWorld"
```

For PowerShell, pass the property as one quoted argument:

```powershell
dotnet build RiMCP/Source/RiMCP.csproj -c Release "-p:RimWorldManagedPath=D:\SteamLibrary\steamapps\common\RimWorld"
```

The output is `RiMCP/Assemblies/RiMCP.dll`, targeting .NET 10 for RimWorld 1.7. The DLL version is read from `RiMCP/About/About.xml`.

Without a local .NET SDK, `scripts/dotnet-docker.sh` runs any command in the .NET 10 SDK container, with the repository at `/src` and your RimWorld install mounted read-only at `/rimworld`:

```sh
export RIMWORLD_DIR=~/.local/share/Steam/steamapps/common/RimWorld
scripts/dotnet-docker.sh dotnet build RiMCP/Source/RiMCP.csproj -c Release -p:RimWorldManagedPath=/rimworld
```

The regression checks in `tests/CompatibilityRegression` run the same way; see its README.

One more container helper (Linux, RimWorld 1.7 from Steam):

- `scripts/headless-smoke.sh` boots the game headless (`-Headless -quicktest`) in a container. It uses a copy of the built mod, its own save-data folder and settings, and a port of its own (39599). The game folder is mounted read-only. It then runs `scripts/headless_smoke.py` against the bridge on a real map. The script checks lifecycle and notification lines, a watch firing, a cooler's sides, surgery chances, wildlife and firing a rocketswarm launcher. A test-only fixture mod (`tests/HeadlessFixture`, built separately and loaded only there) places the launcher. It never touches your saves, config or Mods folder. `RIMCP_SMOKE_DLCS=1` loads the DLCs.

It caps its container at 2 CPUs and 4 GB. Cleanup: `docker image rm rimcp-gamehost:1; rm -rf ~/.cache/rimcp`.


Build and publish the MCP proxy for the current platform:

```sh
python scripts/publish-mcp-proxy.py
```

## License

RimMCP's original code and assets are licensed under the MIT License. See [LICENSE](LICENSE).

RimWorld, Ludeon Studios, and related names and assets are owned by Ludeon Studios. RimMCP is an unofficial community mod and is not endorsed by Ludeon Studios. Distribution and use as a RimWorld mod remains subject to the RimWorld EULA and any platform terms that apply, such as Steam Workshop terms.
