# Changelog

All notable changes to this project are documented in this file.

## [2.0.0] - Unreleased

**Breaking: RimWorld 1.7 only; 1.6 users stay on 1.x.** RimMCP is built for 1.7's .NET 10 runtime against its own assemblies and no longer loads in 1.6. Seven tools are renamed to the `list_` convention (see Changed).

### Added
- Travel estimates: `list_world include=["travel"]` and quest `lookTargets` give the days from the colony to a world object as the world route planner estimates them, and the path length in tiles.
- Rooms and cleaning: `get_room` gives a room's stats with their stages and what makes its cleanliness (filth, floors by terrain, other things); `find_things filth=true` lists filth with whether it is in the Home area and reachable; `get_map_view` takes a `terrain` layer; `order_pawn order=clean` prioritises cleaning a room's filth as the right-click does, and says what it could not queue and why.
- The agent reference, shipped in the mod at `Docs/agent-reference/`: what each letter, alert, message, incident and game rule means for play, with an index at `README.md`. `get_game_context` gives its path as `agentReference`, and the `rimcp-events` skill links it.
- The `rimcp-events` agent skill, shipped in the mod at `Skills/rimcp-events/SKILL.md`: how to follow the event feed (files, the feed's gate, line types, a line-buffered tail for POSIX shells and PowerShell, catching up between turns, telling an old line from a new one). `list_watches` gives its path as `skillFile`, and the MCP server's instructions point to it.
- Breakdowns: `get_building` and `list_buildings` (detail=normal) give `brokenDown`, why power is off (`offBecause`), and for a broken building what its repair needs: visible unforbidden components, who would repair it, or why nobody will. `get_colony_status` has a `brokenDown` risk, and `set_watch` a thing field `brokenDown`.
- Watches: `set_watch`, `list_watches`, `cancel_watch` and `list_watch_events` tell an agent when a condition on a pawn, thing, resource, room, research, bill, letter or alert holds, as JSON lines in a file it can `tail -F`.
- Notifications: every letter, on-screen message and alert is a line in the watch log with a severity, alerts filtered against flapping; `set_notifications` chooses which.
- Prisoner recruitment on a prisoner's assignments: resistance, will, each warden's reduction per talk with the game's factors, and why no talk happens.
- Surgery: `list_surgeries` and `set_surgery` work the Operations tab, with success chances per surgeon, `queuedStatus` (why a queued operation is not happening), who may do each operation and why not, and why a better medicine is not brought.
- Drug previews: `get_def` with `pawnId` and `list_pawn_actions` on a drug say what one dose would do to that pawn (downed or not, capacities, addiction, overdose, mood, ideoligion).
- `get_pawn` health lists each lowered capacity with its cause, why a downed pawn is down, Needs tab tooltips, and the mood list as the Needs tab shows it.
- Gravship travel (Odyssey): `get_gravship`, `launch_gravship` (a preview unless `confirm=true`) and `land_gravship`, with the game's confirmations sent to `answer_dialog`.
- Turrets: `get_building` gives a turret's gun, fuel and activation and judges a shot with `aimId` or `aimX`/`aimZ`; the rocketswarm launcher fires through `use_gizmo`.
- Wildlife: `list_pawns filter=wildAnimals groupBy=species` sums wild animals by species with hunting risks and taming chances, and `designate_animals` marks them by species.
- Visitors: `list_pawns filter=guests` adds visitor groups with their purpose, goodwill and trade goods.
- Buttons and right-click menus: `list_gizmos`, `use_gizmo`, `set_building_toggle` (including `targetTempC` and `bedFor`), `list_pawn_actions` and `choose_pawn_action`, with targets checked by the game's own targeting and empty menus explained.
- Questions the game asks by itself (comms console calls, casket and bed confirmations) come to `get_events` for `answer_dialog`; `onScreen` lists the messages showing now.
- Temperature control and rot: coolers, vents and heaters report what they do and why not, rooms list the coolers and the food rotting in them, and `get_colony_status` flags a warm storeroom or a failing freezer.
- Placement: `check_placement` and `place_blueprint` take floors, give a cooler's sides, the power net it would join and a wind turbine's clear area, and warn about layouts that block or seal doors.
- Construction: `get_building` reads blueprints and frames, and `list_buildings include=["construction"]` says what blocks each.
- `get_colony_status` flags Patient or Firefighter work set too low and a colony with no doctor.
- `set_work_priorities` sets many work priorities in one checked call; `list_work` is a compact matrix in the Work tab's order.
- Designations: `designate` gives the game's remaining orders (paint, claim, strip, open, uninstall, smoothing, extracting and more) and `cancel` clears mining and smoothing too; designations read back on pawns, things and the map.
- `find_mineables` lists ore by cluster with its yield.
- `find_things` reports what each excluded category removed.
- `get_power include=["conduits"]` lists transmitter cells as compact runs.
- `get_def` says where a thing is made and what a recipe needs.
- Owners read back: buildings show who owns them, and a pawn's assignments list what it owns.
- Bills: `set_bill` and `add_bill_to_workshop` take the rest of the bill window, mech gestation bills included.
- Policies: `list_policies` and `set_policy` manage apparel, food, drug and reading policies and default medical care.
- Storage, policy and ingredient filters show `mostlyAccepted`.
- Zones and areas: fishing zones (Odyssey), and `set_area` paints the roof and snow areas.
- Plans: `list_plans` and `set_plan` work the Plan tools.
- `install_building` moves or installs a building; `drop_gear` drops a weapon, apparel or inventory stack.
- Trading: `get_trade` and `trade` trade with caravans, ships and settlements, with gifts and previews.
- Caravans: `list_caravans`, `order_caravan` and `form_caravan`.
- Transport pods and shuttles: `list_transporters`, `load_transporters` and `launch_transporters`.
- Animals: `set_animal_settings` sets masters and following, and `get_auto_slaughter` with `set_auto_slaughter` the auto-slaughter limits.
- Rituals and roles (Ideology): `get_ideoligion` shows roles and rituals; `start_ritual` starts rituals, ritual abilities, bestowing and anima linking with the expected quality and outcomes; `reform_ideoligion` reforms a fluid ideoligion.
- Styling (Ideology): `style_pawn` restyles a colonist at a styling station.
- Royalty: `get_pawn include=["royalty"]` shows titles, permits and what the titles require, and `use_permit` calls royal aid.
- Biotech: `list_mech_groups` and `set_mech_group` for mechanitors, `create_xenogerm` at a gene assembler, and `choose_growth_moment` for a child's growth moment.
- Anomaly: `list_entities` and `set_entity` for entity containment, and the void monolith through `use_gizmo`.
- Vacuum (Odyssey): rooms give their vacuum and airtightness, and pawns whether vacuum harms them.
- Pawns: `rename_pawn` and `banish_pawn` (the game's warning first).
- Learning helper: `get_events` shows the lesson note, and `set_game_settings` turns the helper off.
- `get_game_context` gives the game, RimMCP and build versions, with a note when they differ.
- `scripts/headless-smoke.sh` boots the game headless in a capped container and tests the bridge on a real map; `tests/HeadlessFixture` places what the cases need.

### Changed
- Seven list tools are renamed: `get_caravans`, `get_transporters`, `get_entities`, `get_plans`, `get_policies`, `get_mech_groups` and `get_watch_events` are now `list_caravans`, `list_transporters`, `list_entities`, `list_plans`, `list_policies`, `list_mech_groups` and `list_watch_events`.
- Tool descriptions are about 300 characters at most and shared inputs are described once: the tool list is 155 KB instead of 195 KB.
- List replies are compact and every `list_` tool pages with `limit` and `cursor`; catalogs and row detail come with `detail=normal` or an include.
- An unknown `detail`, or a `limit` or `cursor` that is not a whole number, is refused.
- The watch log's notification lines, status file and watch checks run only while agents are on and a watch is set or an agent asked anything in the last 10 minutes.
- `set_watch`, `cancel_watch` and `set_notifications` move from Decisions to Observe, so Read only includes watches.
- The watch log keeps and retries lines it could not write, and replaces its files in one step.
- An operation with no success roll, such as administering a drug, says `cannotFail`.
- A drug preview leaves the save as it was and is not run during a Multiplayer session.
- Prisoner and slave modes follow their tabs more closely (hemogen farming, enslaving, executing a slave).
- `designate` by rects says why it passes over a thing instead of dropping it silently.
- `check_placement` rejects a spot where the same building is already planned or built.
- The pilot console's own buttons are refused with a pointer to the gravship tools.
- Building needs the .NET 10 SDK and RimWorld 1.7 references; the regression checks run on .NET 10 on any platform.

### Fixed
- A colonist being carried (a rescue) or inside a casket or transporter vanished from `get_pawn`, `list_pawns` and the colony status. They are found again, as the colonist bar shows them, with `held` naming who carries them or what holds them and where.
- `form_caravan` never reached its handler: `order_caravan`'s `/v1/caravans/{caravanId}` took `/v1/caravans/form` first. Routes are now tried literal paths first, and the harness fails on any route another one shadows.
- `list_quests` detail=normal listed every quest part by class name, which was noise and could name an outcome the game hides (a refugee betrayal). It now gives what the Quests tab's panel shows: `descriptionParts`, `timeLimits` with `ticksLeft`, `lookTargets`, `selectTargets`, factions and hyperlinks.
- `start_ritual` without `roles` assigned no one, so a festival preview said it needed a participant: the tool's window was never opened, and opening is where the game fills its default roles and spectators. It now fills them as the window does, and `roles` changes those defaults.
- `list_production` gave a one-kind ingredient's `available` as the most of one kind, so nine corpses of different species read as 1. `available` is now every usable item, with `mostOfOneKind` beside it.
- `get_colony_status` food adds `outsideStorageNutrition` and `daysLeftWithOutsideStorage`, and `lowFood` names unhauled food with where it lies and whether the storage that takes it has room (`haul`, `noRoom`, `noStorage`).
- `advance_time` stopped on `mentalBreak` for any mental state (a social fight, confusion, an animal roaming) and missed catatonic breakdowns and colonists running wild; it now stops on the game's mental breaks only. Watches and advance events give a mental state's defName, as `get_pawn` does (watches add `mentalStateLabel`). `list_threats` counts every animal whose mental state makes it hostile, warcall berserkers and disturbed insects included.
- A letter that expires (joiners, visitors, quest offers, growth moments) passes any `minSeverity` and carries `expiresAtTick`, and the game-over letter is critical. The `rimcp-events` skill no longer says a major threat pauses the game: that is the player's automatic pause setting.
- `list_production` gives an `ingredientsReserved` blocker when there are enough ingredients only counting items another job holds; a TargetCount bill says when it counts only stored and carried items, as the game does for stackables.
- `list_work` `urgentFirst` follows the game's rule: emergency work comes first only in work types whose priority is at least as good as the pawn's best for ordinary work.
- `launch_transporters` refuses a destination the game refuses (one that needs a signal jammer, or no launch target) before trying, `list_transporters` with `tile` gives it as `refused`, and distances count across layers as the game's do. `launch_gravship` says crew adds quality only up to 5; `get_gravship` says its range is per layer.
- `get_ideoligion` gives each ritual's attached `reward` and on which outcomes it comes.
- `get_ideoligion` gave a ritual no hint where to hold it when nothing on the map could: each ritual now gives `hostedBy` (the game's own target text), `buildingDefs` and `requirements` such as the festival's 25 unroofed cells within 12 cells, so an indoor spot is ruled out before it is built. A `start_ritual` preview lists colonists taking no part with the window's reason (`excluded`) and participants asleep.
- A broken-down cooler or heater was reported as "not working: no power". Temperature control now names the game's cause (broken down, switched off, off by schedule, not connected, grid short of power, out of fuel), and `get_colony_status`'s freezer risk carries it.
- `list_surgeries` said a better medicine was "all forbidden" when its only stacks lay under fog; it now counts only the stacks the player can see, and gives the count.
- `set_building_toggle` with `bedFor` always failed: the game's guard it needs is static in 1.7.
- `get_gravship` with `tile` now names the confirmation the game will ask about nearby settlements.
- `get_gravship` offered a child as pilot with Biotech, and the launch was then refused.
- An anima tree named for `start_ritual` was found under fog; every lookup by id now follows one fog rule.
- `get_pawn` says its detail defaults to normal, as it does.

## [1.2.0] - 2026-11-21

### Added

- An agent log: every change an agent makes, in plain words, with whether it was done, partly done, refused and why, or is still in progress, when it happened, and which client made it. It opens from the RimMCP button on the bottom bar, whose tooltip shows the latest lines, and clicking an entry jumps to what it acted on.
- Agent changes in game: a cursor named for the agent glides over the map to where it acts, and a short pulse marks the spot. What agents say and decide shows in speech bubbles above the RimMCP button; click one to jump to what it is about, or open the agent log from it. A setting chooses which changes show: off, decisions and notes (the default), or every change, with bursts folded into one bubble that counts up. Only decisions and agent letters are kept in the History tab.
- `tell_player`: an agent can tell you what it is doing or flag something, in a bubble labelled as its own words, or as an "Agent message" letter when it needs your attention. One note every 10 seconds and 3 letters per in-game day; in the Decisions group.

### Changed

- Smaller tool list and replies. Each read tool offers only the controls it uses and lists its own `include` sections; an unknown section is refused with the ones it has, instead of being ignored. `get_pawn` reads at normal detail by default (needs, mood, health, skills and traits), with thoughts, work, assignments, training, gear and relations by `include` or `detail=full`. `get_game_context` names the expansions and counts the other mods; `include=["mods"]` lists them all.
- Decisions in game name the client that made them, such as "Codex: Accepted the quest...". In `get_events`, letters and History entries RimMCP posted carry `postedBy`.
- A confirmation that `order_pawn` raises, such as bonding a persona weapon, can be answered with `answer_dialog`.
- The helper answers with the MCP protocol version the client asks for, and gives clients short instructions on how to start.

### Fixed
- A growing zone's `harvestable` counted plants past the minimum harvest growth, which growers leave until fully grown. The new `harvest` section splits them: `ripe` (growers harvest these, Growing work) and `harvestableEarly` (only a Harvest designation takes them, PlantCutting work, at a lower yield). It gives the expected yield of each, the yield if left to ripen, and when the zone will be fully grown at today's rate. Plants resting at night is marked as normal.
- `list_surgeries` is compact by default. Each operation gives the best surgeon and chance. Each surgeon's factors are listed once, and the bed's factor is broken down into its parts (base, room cleanliness, light, outdoors, quality) with the cheapest fixes. `detail=full` gives every factor. Success chances now include the medicine factor. The game's medicine comp reads `Bill_Medical.consumedMedicine`, which is empty until the doctor uses the medicine, so the factor was left out before; it is now applied from the potency of the medicine the doctor would bring.
- `get_zone` on a stockpile returns what it holds (stacks, items, free cells; by def the items, stacks, forbidden stacks and days until rot) instead of only its cells. The cell list is now opt-in with `include=["cells"]`.
- `get_colony_status` risks name their culprits instead of only a count. blockedBills gives each bench, bill and blocker, and no longer counts a Forever bill with nothing to work on, which is idle. storageWarm and freezerNotCold say what rots (def, items, stacks, days until rot at that temperature), count items in stacks that rot within 15 days there, so a stack of herbal medicine no longer raises them, and say "food" only for food. Downed, low-mood, hungry and hostile pawns are named, with the reason. `get_environment` rooms list what is rotting the same way.
- `list_work` and `get_pawn` listed work types in ascending naturalPriority, the reverse of the Work tab, so the order read as the game's was wrong. Work types now follow the Work tab's columns (highest naturalPriority first). `list_work` gives each pawn's `workOrder`: by priority number, then by the game's order within a priority, as Pawn_WorkSettings sorts its work givers. It also gives `urgentFirst`, the emergency work that pawn takes before anything else.
- Medicine and meal counts no longer appear to contradict the game's alerts. `get_colony_status` and `list_resources` give `stored` (in stockpiles and shelves, which is what the Low food and Low medicine alerts count), `outsideStorage` and `total`. Each resource also lists how much of it is stored.
- `get_colony_status` no longer fails with KeyNotFoundException 'problems' when a working cooler cools a storage room (a cooler without problems has no problems key). A section that fails to read is now listed in `failedSections`, and the rest of the status still comes back.
- A blueprint or frame short of materials says so. `whyNoOptions` and `list_buildings` include=["construction"] give, for example, "missing 14 steel (76 of 90 available)", or say that the materials exist but are forbidden or out of reach.
- `launch_transporters`: a launch the game asks about first (a pod gift with a trade request's items aboard) returns outcome `waiting` with the question, not a failed launch. The caravan's Offer gifts button points at `trade` with `gift`.
- A button's menu (such as a bed's "For colonists / prisoners") no longer closes on its own once RimMCP restores the selection. When a newer menu replaces an older one, the older one says so and the new reply lists it in `replacedDialogs`.
- `list_pawn_actions` `whyNoOptions` covers pawn targets: arrest, attack and capture need the pawn drafted. It also reports an unreachable target and menu providers that failed.

- `answer_letter` and `respond_to_quest` refused letter and quest ids sent as numbers, as their schemas ask, with "Missing required argument".
- Slaves were listed as colonists, so `list_pawns` with `filter=slave` found none.
- A long call, such as a save with `waitSeconds`, could reply with an error after its work ran, if RimWorld lost focus during the wait.
- A call that timed out after the game had started it could be done twice by a retry without `requestId`. A timeout now only happens before the work starts, and says so.
- `advance_time` missed colonists who were carried, in a container or on a caravan, so their downing or death went unreported.
- Retrying a delete of a zone, an allowed area or a bill with the same `requestId` said it was not found; it now returns the first result. `set_bill` takes a `requestId` for this.
- After another game was loaded, the old one stayed in memory until later calls cleared it.
- Days of food left now count what prisoners eat, and only predators hunting the colony's people or animals count as threats.
- A wrong `mapId` said no map was loaded; it now lists the maps.
- The connected count counted every caller since startup; it now counts the agents active in the last minute.
- The RimMCP button's status tooltip flickered while it updated.
- Reading a pawn's medicine to carry no longer adds a setting to the pawn.
- A request that fails with an error is written to the game's log once, with its stack trace, for bug reports.

## [1.1.0] - 2026-10-18

### Added

- Sessions: `save_game`, `load_game` and `leave_game` run as operations you can follow with `get_operation` and stop with `cancel_operation`, and `list_saves` shows each save's game version, whether its mods match, and commitment mode. A save counts only once verified, replacing a loaded colony always needs a save first or an explicit discard, and saving first holds the game unchanged until it is replaced, so nothing done after the save is lost. Commitment mode keeps the game's own save rules.
- New games, set up through the game's own screens while you watch:
  - `start_setup` opens them for a scenario from `list_scenarios`, with `get_setup`, `setup_back` and `cancel_setup`.
  - Storyteller and difficulty, preset or custom (`set_setup_storyteller`), the world (`generate_world`), and the starting site: `find_starting_sites` searches by biome, terrain, water, climate, growing period and distance to other factions, and `choose_starting_site` picks one.
  - Ideoligion: classic, a preset, a saved one, or a custom fixed or fluid one (`set_setup_ideoligion`), with its memes, culture, styles and precepts edited under the screen's own rules (`edit_setup_ideoligion`).
  - Colonists (`set_starting_pawns`): arranged, given an age and xenotype, rerolled until they meet skill, passion, trait, work, xenotype and age criteria, and named.
  - A change you make stops the agent's next step, and `start_game` asks you to approve the colony. The Unattended game setup setting, off by default, lets agents start it without you, answering the game's questions with `answer_confirmation`.
- `get_events` shows what the game is telling you: alerts and who or what they concern, letters waiting and their options, and the History tab, read from where the agent left off, with nothing repeated and entries the game dropped first flagged.
- Decisions, which count as ordinary play, need no approval and show in game: `answer_letter` answers a letter in its own dialog or dismisses it, `respond_to_quest` accepts a quest for a chosen reward and colonist or dismisses or restores it, and `answer_dialog` answers what an answer leads to, such as a letter's next page, an "are you sure?" box, or how many to pick up. Dialogs stay on screen so you can answer first, and a waiting dialog stops `advance_time` until it is answered.
- `assign_owner` sets the owners of beds, thrones and other buildings, with the Assign dialog's checks.
- Right-click menus and buttons:
  - `list_pawn_actions` and `choose_pawn_action` use the menu a pawn gets on a thing or cell, so any order it offers works, such as capture, arrest, strip, or prioritize.
  - `list_gizmos` lists the buttons a building or pawn shows, `set_building_toggle` sets building toggles (power switches, doors held open, medical beds, hold fire), and `use_gizmo` presses the rest, checking targets with the button's own rules, such as a mortar's attack or a psycast.
  - Mods' options and buttons work too, marked with their mod. A Safety setting, Mods' menu options and buttons (on by default), turns them off.
- Guardrails for all of these: what agents cannot finish yet, such as trading, rituals, the comms console, the world map, or a child's growth moment, is refused before anything runs or left to you; choices read before something changed, or before another game was loaded, are refused; and agents wait while you are aiming and never touch your selection, camera or map.
- New access groups: Decisions (on under Full control and Control) and Game setup (Full control only).

### Changed

- `list_quests` follows the Quests tab: by tab, without hidden quests, with what an offer needs (requirements, expiry, reward choices, who can accept it) and, once accepted, the accepter and the reward chosen.
- Settings are in tabs (Connection, Access, Activity, Safety) under an Agents on master switch. Access browses and searches every tool by group and turns single tools on or off on top of the access level, and Activity counts calls per tool.
- Agents see only the tools that are on, and are told when that changes.
- A RimMCP button on the bottom bar shows whether agents are on and working, and pauses them or changes the access level in a click.
- Tool descriptions are about a fifth shorter, so agents load less.
- While RimWorld loads, saves or changes games, agents get a 503 instead of reading a half-built game.

## [1.0.0] - 2026-10-17

### Added

- Colony control, through the game's own designators, right-click menus, and placement rules, so every in-game check applies and refusals give the game's reason:
  - Storage and zones: `set_zone` (stockpiles and growing zones), `set_storage` (priority, categories, things, and special filters such as AllowRotten), `set_area` (Home and allowed areas), and `set_growing_zone`.
  - Work orders: `designate` (forbid, haul, cut, harvest, chop, mine, deconstruct, cancel), and `check_placement` and `place_blueprint` for building.
  - Pawn orders: `order_pawn` to equip, wear, move, attack, rescue, or tend, replacing the current job or queued like a shift-click.
- Time control: `set_game_speed`, and `advance_time`/`get_advance` to run the game for 0.01 to 24 in-game hours, then pause, stopping early when a colonist dies, goes down, is hurt, or has a mental break, or on hostiles, low food, or a threat letter.
- Finding things: `find_things`, and `get_map_view`, a text map with colonists by letter, other pawns, terrain, and roof and designation layers.
- Blockers that say why something will not happen: bills (ingredients, workers, fuel, power), growing zones (season, sowable cells, growers, and why sown plants are not growing), blueprints (materials, skill), and research (no bench or researcher).
- The dashboard tracks food: stored meals and raw nutrition, daily use, days left, what rots soon, and the trend, with risks for hungry pawns, blocked bills, and rotting food.
- Safe retries: commands that create or order something take `requestId`, and a retry returns the first result without acting again, so it never undoes what a player did in between.

### Changed

- Access presets (Full control, Control, Administration, Read only) and per-group switches replace Allow changes, which carries over. Turning RimMCP or a group off applies at once, also to requests still waiting and a running advance, and writes and time control are refused during Multiplayer sessions.
- Stockpiles report what they accept, by category and including special filters, building limits, and quality and hit point ranges, instead of an ingredient summary.
- Power is reported in watts (`netPowerW`), and stored food uses the game's Low food count (`storedHumanNutrition`).
- The proxy runs tool calls concurrently, honours cancellation, and fails at once when RimWorld is in the background with Run in background off.
- Def search and large reads cost far less main-thread time, bursts of requests are spread across frames, and the settings log shows each request's main-thread time.

### Fixed

- Commands follow the game's own checks for drafting, prisoner modes (Convert now works), work priorities, animal designations, and bills.
- Reads no longer log errors, modify the save, or reveal anything under fog, such as an unopened ancient shrine's sleepers and loot.
- `get_environment` lists real rooms only, without doorways or the outdoors.
- `search_defs` finds modded def subclasses, and `list_work` lists every active work type.

## [0.5.6] - 2026-10-13

### Changed

- Declare RimWorld 1.7 support while retaining the shared .NET Framework 4.7.2 build for RimWorld 1.6 and 1.7.

### Fixed

- Read research definitions, quests, ideologies, and world context at the main menu without dereferencing a missing game or world. Research progress and completion are omitted when no colony is loaded.
- Return a controlled error when setting research without a loaded colony.
- Include the remaining repeat count in production bill reads.
- Return numeric pagination cursors matching the MCP tool input schema.
- Respond to MCP `ping` requests without contacting the game bridge.

## [0.5.5] - 2026-10-11

### Changed

- switched proxy to rust, package size down to 8mb 🦀

## [0.5.4] - 2026-10-11

### Changed

- reduced mod size by trimming dependencies

## [0.5.3] - 2026-10-10

### Added

- Mod inspection with loaded and installed inventories, load order, loader warnings, dependencies, assemblies, and settings panel discovery.
- Recent in-game log reads with severity/search filters and optional stack traces.
- Game settings tools for storyteller/difficulty presets, background running, pause options, autosave interval, and master/music volume.
- Defining mod information in definition search and detail results.
- Paused state and selected game speed in game context.
- A manual GitHub Actions workflow to sign and notarize both macOS helpers using a Developer ID Application certificate.

### Changed

- Rename the mod to **RimMCP** across the artwork, descriptions, settings, and messages.
- Rename the access toggle to **Allow changes** to cover colony commands and global game settings.

### Fixed

- Return game context at the main menu without requiring a loaded world.

## [0.5.2] - 2026-09-28

### Changed

- Rename the public mod to **Rim-MCP**, including its artwork, descriptions, settings, and messages. Existing package IDs, MCP configuration, and internal paths stay unchanged.

## [0.5.1] - 2026-09-28

### Changed

- Use the full Workshop description in the in-game mod page, with plain headings and lists that render in RimWorld.

## [0.5.0] - 2026-09-28

### Fixed

- Simplify the pawn-assignment tool schema so MCP clients can discover all arguments.
- Bundle native .NET runtime libraries and their license notices with the connection helpers.
- Restore the Unix helper's executable permission when it is missing after installation.

### Added

- An **Allow colony changes** setting, enabled by default, that can block commands while keeping reads available. Existing configurations without this setting also default to enabled; a saved off setting stays off.
- Workshop description and final 1280 × 720 preview artwork with editable SVG source.
- Clean release packaging with a Workshop folder, ZIP archive, and SHA-256 checksum.

### Changed

- Settings labels and bridge health responses now distinguish read-only access from enabled colony commands.

## [0.4.0] - 2026-09-27

### Fixed

- Reject target-count bills for recipes whose product counter cannot support them.
- Contain HTTP client disconnect and listener shutdown errors within the bridge request handler.
- Calculate calendar fields from absolute game ticks while preserving elapsed `ticksGame` values.
- Return protocol errors for malformed MCP request envelopes without terminating the proxy.

### Added

- Production command tools and endpoints: `set_bill` (update/delete) and `add_bill_to_workshop` (add).
- Request queue limits and rate limiting (HTTP 429) to the main thread dispatcher under heavy load.
- Multi-platform packaging and launcher scripts to support native proxy execution on Windows, Linux, and macOS (arm64/x64).

### Changed

- Paginate threats before constructing response objects and count threat categories in a single pass.
- Increased the main thread dispatch wait timeout to 10 seconds.
- Downgraded the MCP proxy target framework from .NET 10.0 to .NET 8.0.
- Updated the mod's configuration generator to delegate execution to the platform-specific launcher scripts.
- Replaced duplicated bridge route and MCP tool catalogs with a shared manifest and `/v1/tools` introspection endpoint.
- Made def search mod-aware by discovering loaded def subclasses and accepting arbitrary def kind names.
- Made production bill repeat/store mode settings def-driven, including stockpile targets for `SpecificStockpile`.
- Consolidated repeated summary DTO construction for pawn, thing, building, workshop, bill, and faction responses.
- Hardened JSON serialization so non-finite numeric values emit `null` and unsupported DTO values fail explicitly instead of falling back to `ToString()`.

## [0.3.0] - 2026-05-26

### Added

- Typed MCP command tools and PUT endpoints for pawn drafting, work priorities, Assign-style pawn settings, animal designations, animal training, and current research selection.
- Ideoligion read tools for listing and inspecting Ideology beliefs when the expansion is active.
- MCP tool annotations for read-only reads, idempotent commands, destructive commands, and closed-world bridge behavior.
- Pawn assignment, ideoligion identity, and animal training details in pawn reads when requested with full detail or targeted `include` sections.
- Request body size limit for command payloads.
- MIT license, contributor licensing note, and RimWorld/Ludeon EULA notice.

### Changed

- Refactored bridge dispatch to a unified method-aware route table shared by read and command endpoints.
- Simplified MCP proxy endpoint definitions with method-aware metadata and templated paths.
- Moved map, pawn, and def resolution into shared command helpers where appropriate.
- Removed `sinceTick`/`notModified` read controls so reads always return current game state.
- Reduced allocation work in zone and resource reads by avoiding unnecessary cell/resource rescans.
- Removed the hard-coded local RimWorld managed DLL path from the mod project.

## [0.2.0] - 2026-05-25

### Added

- HTTP read endpoints for production workshops and available bills
- MCP tools for production workshops and available bills

## [0.1.0] - 2026-05-25

### Added

- Initial RimWorld mod bridge exposing a token-protected local HTTP endpoint.
- Bundled MCP stdio proxy for MCP-compatible clients.
- Shared read response envelope with schema version, tick, map id, truncation metadata, and structured data payloads.
- Core colony inspection tools: game context, colony status, pawns, resources, work, production, bills, zones, environment, power, research, quests, world, threats, buildings, and defs.
- Detail, include, pagination, map selection, and ids-only controls for supported read tools.
- RimWorld mod settings flow for copying MCP client configuration.

[1.2.0]: https://github.com/rakanssh/rimcp/releases/tag/v1.2.0
[1.1.0]: https://github.com/rakanssh/rimcp/releases/tag/v1.1.0
[1.0.0]: https://github.com/rakanssh/rimcp/releases/tag/v1.0.0
[0.5.4]: https://github.com/rakanssh/rimcp/releases/tag/v0.5.4
[0.5.3]: https://github.com/rakanssh/rimcp/releases/tag/v0.5.3
[0.5.2]: https://github.com/rakanssh/rimcp/releases/tag/v0.5.2
[0.5.1]: https://github.com/rakanssh/rimcp/releases/tag/v0.5.1
[0.5.0]: https://github.com/rakanssh/rimcp/releases/tag/v0.5.0
[0.4.0]: https://github.com/rakanssh/rimcp/releases/tag/v0.4.0
[0.3.0]: https://github.com/rakanssh/rimcp/releases/tag/v0.3.0
[0.2.0]: https://github.com/rakanssh/rimcp/releases/tag/v0.2.0
[0.1.0]: https://github.com/rakanssh/rimcp/releases/tag/v0.1.0
