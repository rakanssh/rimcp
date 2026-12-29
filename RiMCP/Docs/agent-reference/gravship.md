# Gravship, shuttles and transport pods

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Everything here is Odyssey DLC except transport pods, which are Core. Tools: `get_gravship`, `launch_gravship`, `land_gravship`, `list_transporters`, `load_transporters`, `launch_transporters`.

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

## What a gravship is

- A gravship is everything standing on **gravship substructure** (a buildable foundation terrain, defName `Substructure`) that is connected to a **grav engine** (`GravEngine`, 3x3). On launch that whole patch of map, with its floors, walls, roofs, furniture, items, zones, areas and the pawns on it, lifts off and is set down on another map.
- The engine is not buildable. It comes from the scenario or a quest and can be carried minified. It must be **inspected** by a colonist once before substructure can be placed; the uninspected state shows in the engine's inspect text.
- Substructure can only be placed inside the engine's footprint: within 18.9 cells of the engine, or within 16.9 cells of a grav field extender. Only substructure connected to the engine counts.
- The engine supports 500 substructure cells. Each grav field extender adds 250. `get_gravship` gives the connected count as `substructureCells`.
- Cost of one substructure cell: 1 gravlite panel + 4 steel, 600 work. It returns all materials when removed.

## Parts

| Part (defName) | Research | Limit per engine | What it does | Cost |
|---|---|---|---|---|
| `GravEngine` | none (found) | 1 | Core of the ship. Base range 0: without thrusters it cannot launch. | not buildable |
| `GravFieldExtender` | BasicGravtech | 6, within 18.9 cells of the engine | +250 substructure cells and its own 16.9-cell footprint | 35 gravlite, 80 steel, 2 components |
| `PilotConsole` (3x2) | BasicGravtech | 1 | The "controls" component. The launch is started here and the pilot stands at its interaction cell, which must be on the ship. | 140 steel, 3 components |
| `ChemfuelTank` (2x2) | BasicGravtech | no limit | Holds 250 chemfuel | 120 steel |
| `LargeChemfuelTank` (3x3) | StandardGravtech | no limit | Holds 750 chemfuel | 200 steel |
| `SmallThruster` (1x2) | BasicGravtech | 4 | +10 range each | 180 steel, 4 components |
| `LargeThruster` (2x2) | StandardGravtech | 6 | +16 range each | 220 steel, 50 vacstone blocks, 6 components |
| `FuelOptimizer` | none (found or bought) | 2 | -30% fuel per tile each | not researched: reward, loot or trader stock |
| `PilotSubpersonaCore` | none (found or bought) | 2 | +0.15 launch quality each when powered (30 W) | reward, loot or trader stock |
| `GravshipShieldGenerator` (3x3) | none (found or bought) | 2 | Projectile shield, radius 24.9, see below | reward, loot or trader stock |
| `SignalJammer` (2x2) | AdvancedGravtech | 1 | Lets the ship reach destinations that need a jammer. Shuttles and pods can never go to such a destination. | 200 steel, 80 gravlite, 4 advanced components |
| `GravcorePowerCell` (1x1) | AdvancedGravtech | - | Power plant, 1,200 W | 50 gravlite, 60 steel, 2 advanced components |
| `GravshipHull` | BasicGravtech | - | Wall for the ship, 420 hit points at base material | by material |
| `GravAnchor` (4x4) | BasicGravtech | - | Built off the substructure. A map with a grav anchor is kept when the ship leaves; see "What happens to the old map". | 300 plasteel, 80 gravlite, 5 advanced components |

Rules for parts:

- A launch needs at least one of each **required component type**: thruster, fuel tank, controls. `missingComponents` in `get_gravship` lists the missing types by label. Signal jammer and power cell are not required.
- With every thruster slot filled (4 small + 6 large) the range stat is 136.
- A thruster only works when it is outdoors and its exhaust strip is clear. The strip runs behind the thruster: 1 wide and 5 long for the small one, 2 wide and 7 long for the large one. Substructure in the strip, or any wind-blocking thing other than a plant, blocks it. A blocked or broken-down thruster gives no range. `thrustersBlocked` lists them.
- Thrusters and the pilot console can break down like other machines; a broken console cannot be used (`consoles[].why`). See power.md for breakdowns.

Research costs: BasicGravtech 300 (needs Electricity), StandardGravtech 1,200 (hi-tech bench, needs BasicGravtech and MicroelectronicsBasics), AdvancedGravtech 2,000 (hi-tech bench with multi-analyzer, needs StandardGravtech and Fabrication). Shuttles 2,500 (multi-analyzer, needs TransportPod).

## Fuel and range

| Quantity | Rule |
|---|---|
| Fuel per tile | 10 chemfuel, times (1 - fuel optimizer savings). One optimizer: 7. Two: 4. Reported as `fuel.perTile`. |
| Trip cost | distance in tiles x the destination layer's distance factor x fuel per tile, never less than 50 chemfuel. |
| Layer distance factor | Surface 1, Orbit 20. A trip to or within orbit therefore costs 20 times more fuel per tile of that layer, and the range in tiles is divided by 20 there. |
| Crossing between surface and orbit | The stock scenarios define the link with no extra fuel charge of its own; the cost is the distance on the destination layer from the closest tile under or above the ship. |
| Thruster range | The sum of the working thrusters' range, divided by the layer factor. A destination farther than this is refused even with fuel to spare. |
| Fuel range | How far the stored fuel reaches. `rangeTiles` in `get_gravship` is the limit that applies, `fuelRangeTiles` the fuel-only figure. |

`get_gravship` with `tile` previews one destination: `distanceTiles`, `fuelCost`, `fuelAfter`, `refused` and `gameWillAsk`.

## Launch requirements and refusals

The engine refuses a launch for these reasons, in this order of checking (`canLaunch` false, text in `whyNot`):

| Reason | Fix |
|---|---|
| No substructure | Place substructure connected to the engine. |
| A required part is not connected (console, tank or thruster missing or outside the ship) | Build it on connected substructure. |
| Not enough fuel (below the 50 minimum) | Haul chemfuel to the tanks. |
| No thrusters giving range | Build one, unblock it, repair it, put it outdoors. |
| On cooldown | Wait; `cooldownHours` gives the time left. |

The console adds: no engine linked, console broken down, or its interaction cell not on the ship.

The destination picker refuses a tile when: no route between layers exists, the tile holds an object that needs a signal jammer and the ship has none (orbital settlements and the mechhive are flagged this way), the trip costs more fuel than is stored, the distance exceeds the thruster range, the tile is the ship's own tile and the map has no grav anchor, or the tile cannot take a new settlement (the usual settle rules, relaxed for gravships). A tile that already has a map (your other colony, an open site) is accepted.

## The launch itself

- A launch is a ritual at the pilot console with two roles: **pilot** (required) and **copilot** (optional). Neither may be a child. Both use Intellectual. Other colonists who take part are the crew ("spectators"); they walk onto the substructure. The ritual ends, and the ship lifts, when the role holders have reached the console and the crew stand on substructure. If it is interrupted before that, nothing launches and a negative message says so.
- `get_gravship` `crew` marks each colonist `canPilot` with a `why`: downed or cannot move, incapable of Intellectual, cannot reach the console, or refused by the role.
- Options carried by `launch_gravship`: colony animals board, colony mechs board (Biotech), visitors are made to leave.
- After the ritual, if the map has no grav anchor, the game asks one confirmation that lists what stays behind. Then the world map opens to choose the destination. `launch_gravship` drives these steps; confirmations come to `answer_dialog`. Once the ship has taken off it cannot be recalled.

### Launch quality

Quality is the sum of the factors below (it starts at 0) and sets the cooldown and the landing risk.

| Factor | Contribution |
|---|---|
| Pilot's piloting ability | 0 at 10%, 0.20 at 100%, 0.30 at 250% |
| Copilot's piloting ability | 0 at 10%, 0.10 at 100%, 0.15 at 250% |
| Crew count (pilot and copilot do not count) | rises to 0.10 at 5 people |
| Each working small thruster | +0.01 |
| Each working large thruster | +0.03 |
| Each powered pilot subpersona core | +0.15 |

Piloting ability is a pawn stat: 20% at Intellectual 0 plus 7.5% per level (95% at level 10, 170% at level 20), before the usual capacity effects on a work stat (which capacities apply is unverified).

| Quality | Cooldown before the next launch | Chance of a bad landing |
|---|---|---|
| 0 | 600,000 ticks (10 days) | 100% |
| 0.25 | 300,000 ticks (5 days) | about 62% |
| 0.5 | 120,000 ticks (2 days) | 25% |
| 0.8 | 30,000 ticks (12 hours) | about 11% |
| 1.0 | 20,000 ticks (8 hours) | 2% |

Values between rows are interpolated in a straight line. The bad-landing roll is made at launch, not at landing.

### Bad landings

One of four, equal weight, each announced by a `NegativeEvent` letter:

| Label | Effect |
|---|---|
| Minor gravship crash | Crush damage of 25-30 to every building within 5.9-11.9 cells of one random thruster. |
| Thruster breakdown | 2 to 4 thrusters break down (fewer if the ship has fewer); each needs a component and repair. |
| Overheated grav engine | 120,000-240,000 ticks (2-4 days) added to the cooldown. |
| Grav nausea | Every flesh pawn aboard gets the `GravNausea` hediff: consciousness and moving x0.9, frequent vomiting, gone after 5,000-12,000 ticks (2-4.8 hours). |

## What travels and what stays

- Travels: all connected substructure cells with their terrain, roofs, buildings, items, gases, zones, areas and designations, and every pawn standing on it.
- Left behind (listed by `get_gravship` under `leftBehind`, and by the game's confirmation):
  - `people` and `animals`: colony pawns not standing on valid substructure, or sitting in a loaded transporter.
  - `buildings`: buildings larger than one cell that are not wholly on valid substructure.
  - `substructure`: substructure that is outside every footprint, not connected to the engine, or under a thick (mountain) roof.
- `kidnapped`: pawns aboard who are not yours to take (the game's test for people carried off against their will, such as guests); taking them has the usual faction consequences (unverified in detail).
- Large ships: a destination map is made big enough for the ship where the destination type allows resizing.

## What happens to the old map

- **No grav anchor on the map:** the map is abandoned when the ship leaves. Every pawn still on it is lost, with the "lost" mood effects for those who knew them, and the settlement is removed. The same tile cannot be chosen as the destination.
- **A grav anchor on the map:** the map and everything on it stay, the confirmation is skipped, and the ship may also relaunch to the same tile. This is how a ground base is kept while the ship travels.

## Flight and landing

`get_gravship` `flight.phase` is one of: `choosingDestination` (world tile picker open), `cutscene` (take-off or landing animation), `travelling` (the ship is a world object moving to `destination`), `placingLanding` (the landing area must be placed).

- Travel takes game time, longer for longer trips. The exact speed in tiles per hour is unverified.
- On arrival at a tile with no map, a new map is generated. If the tile is a faction settlement or an attack-type site, arriving counts as an attack on that faction and a letter says so.
- The game then waits for the landing area to be placed and confirmed: `flight.landing` gives `root`, `rotation`, `size`, `valid`, `why`, a few `validSpots`, and `canAbort`. `land_gravship` moves the area (x, z of the root cell, and rotation), lands with `confirm=true`, or asks to abort.
- A landing position is refused when any ship cell is: out of bounds, in the map's no-build edge strip (not applied in space), in a blocked area, under a roof, in fog, on a pawn or a blocking thing, or on terrain that cannot take the ship. The ship must also stay in one connected piece.
- The cooldown starts at landing and depends on the launch quality (table above). A message announces when the engine is ready again.

## In orbit

The engine warns before going to space when the ship is not sealed or lacks life support. The thresholds it uses:

- At least one heat source per 250 substructure cells, otherwise "few heat sources"; none at all is its own warning.
- At least one oxygen pump per 400 substructure cells, otherwise "few oxygen pumps"; none at all is its own warning.
- Any ship room open to vacuum is a warning.

Vacuum, vacuum resistance and space apparel: see odyssey.md and health.md. Orbit maps only allow incidents, conditions and raid arrival modes that are whitelisted for space, and raid points there are multiplied by 0.85.

## Shield generator

`GravshipShieldGenerator` blocks ground and air projectiles in a 24.9-cell radius. It is switched on by a colonist (about 2 s of interaction) and needs at least 100 shield hit points to activate. Maximum 500 shield hit points. Active for 6,000 ticks (100 s), then 10,000 ticks (4 hours) of charging. Shield hit points regain 2 per 75 ticks while powered and lose 1 per 75 ticks unpowered. EMP disables it for 1,500 ticks. Draws 200 W.

## Shuttles and transport pods

| Vehicle | DLC | Fuel per tile | Tank | Range (surface) | Mass capacity | Notes |
|---|---|---|---|---|---|---|
| Transport pod + pod launcher | Core | 2.25 chemfuel | 150 (launcher) | 66 tiles on a full launcher | 150 kg per pod (unverified) | One use; the pod is consumed. Pods are grouped and launched together; range is set by the least-fuelled launcher of the group. Must not be under a roof. |
| Passenger shuttle (`PassengerShuttle`, 3x5) | Odyssey | 3 chemfuel, minimum 50 per flight | 400 | capped at 62 tiles | 500 kg | Reusable, lands and can fly back. 3,750 ticks (1.5 hours) cooldown between launches. Research: Shuttles. Cost 250 steel, 150 plasteel, 6 components. |
| Ancient and mechanoid pods found on maps | Odyssey | - | no fueling port needed | fixed 53 and 67 tiles | - | One-off finds. |

- The same layer factor applies: in orbit each tile costs 20 times the fuel and range in tiles is divided by 20.
- Launch refusals reported by `list_transporters`: not loaded, under a roof, no fuel, over mass capacity, on cooldown, something still left to load (override with `launchUnfinished`).
- Destination refusals: beyond range, not enough fuel, no route to that layer, a destination that needs a signal jammer (always refused for pods and shuttles), invalid target. For a shuttle the game asks for confirmation when the fuel left would not cover the return flight (it compares against twice the one-way cost).
- What can be done at the destination (form a caravan, land at a site edge or centre, give as a gift, attack, visit) comes from the game per tile: `list_transporters` with `podId` and `tile` lists `options`, and `launch_transporters` takes one by its text. Dropping into an empty tile with no caravan option loses the contents.
- Loading: colonists carry the cargo; chosen pawns walk in. `load_transporters` with `preview` shows mass against capacity.

## Left out

- The story quests that give the engine, gravcores and upgrades, and the mechhive ending: see odyssey.md.
- Exact travel speed, and the wording of each refusal: read `whyNot`, `refused` and `why` from `get_gravship`.
- Royalty shuttles sent by the Empire (permits and quests): see royalty.md.
