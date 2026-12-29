# Power

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day. Power is in watts (W); stored energy is in watt-days (Wd): 1 W surplus for one day stores 1 Wd before battery losses.

RimMCP tools: `get_power` (grids, `netPowerW`, `storedEnergy`, `poweredOff` consumers, fuel), `get_building` and `check_placement` (power wiring, a turbine's wind path), `set_building_toggle` / `use_gizmo` (the power switch a building shows), `get_environment` (active conditions such as a solar flare or eclipse).

Related files: letters and conditions (solar flare, eclipse, short circuit letters) are in feed-incidents.md; fire fighting in combat-threats.md; `temperature-and-growing.md` for heaters, coolers and sun lamps.

## Power nets

- A net is every transmitter that touches another: conduits, and any building whose power comp carries power (all generators, batteries, switches, ship parts). `get_power` reports each as a grid.
- A consumer does not need to stand on a conduit. It links by an invisible wire to a transmitter up to 6 cells away; `check_placement` and `get_building` say which transmitter it uses, or that none is in reach.
- Each tick the net compares generation plus stored energy with demand.
  - Enough: surplus charges batteries; consumers that are off and want to be on are switched back on a few at a time (5% of them, at least one, every 30 to 200 ticks). A net with batteries holding at least 0.1 Wd only starts restoring consumers once it keeps 5 Wd in reserve.
  - Not enough (generation plus storage below demand): every 20 ticks the net turns off a random 5% of its running consumers (at least one) until the rest can be fed. There is no priority order: which consumers lose power is random, and it is not all-or-nothing. To protect a freezer or turrets, put less important consumers behind a power switch and open it, or toggle them off.
- A consumer that is switched off, broken down or out of fuel draws nothing.

### Conduits and switches

| Building | defName | Cost | Notes |
|---|---|---|---|
| Power conduit | `PowerConduit` | 1 steel | 80 HP, flammable, the only kind the short-circuit event can strike. Research: Electricity. |
| Hidden conduit | `HiddenConduit` | 2 steel | Not flammable, cannot be attacked or targeted, no beauty penalty, 8 times the build work. Never the origin of a short circuit event. |
| Waterproof conduit | `WaterproofConduit` | 10 steel | The kind that can be laid on water terrain a normal conduit cannot use. Never the origin of a short circuit event. |
| Power switch | `PowerSwitch` | 15 steel, 1 component | Joins or splits two nets. Changing it is a flick job: a colonist must walk to it (see Flicking). |

## Generators

Output is the maximum; "Breaks down" means it is subject to random breakdowns (below).

| Generator | defName | DLC | Output | Conditions | Breaks down |
|---|---|---|---|---|---|
| Wood-fired generator | `WoodFiredGenerator` | Core | 1,000 W | Burns 22 wood/day, holds 75 (about 3.4 days). Can be switched off. Pushes heat. | yes |
| Chemfuel generator | `ChemfuelPoweredGenerator` | Core | 1,000 W | Burns 4.5 chemfuel/day, holds 30 (about 6.7 days). Pushes heat. | yes |
| Solar generator | `SolarGenerator` | Core | 1,700 W | Output scales with sky light, 0 at night and during an eclipse, lower under dark weather. Multiplied by the unroofed fraction of its 4x4 footprint. | yes |
| Wind turbine | `WindTurbine` | Core | 2,300 W at wind 1.0, up to 3,450 W | Output = 2,300 x wind speed, with wind capped at 1.5. Each blocked cell of its wind path removes 20%, so 5 blocked cells give zero. Produces nothing in orbit (vacuum). | yes |
| Geothermal generator | `GeothermalGenerator` | Core | 3,600 W | Must be built on a steam geyser. Constant. | yes |
| Watermill generator | `WatermillGenerator` | Core | 1,100 W | Its wheel cells must be on moving water (a river). Two mills sharing the same stretch of water each drop to 30%. | yes |
| Vanometric power cell | `VanometricPowerCell` | Core | 1,000 W | Constant, no fuel, no breakdowns. Not buildable; quest reward or loot. | no |
| Ship reactor | `Ship_Reactor` | Core | 1,000 W | Part of the ship to the stars. | no |
| Unstable power cell | `UnstablePowerCell` | Royalty | 400 W | Constant. Explodes (radius about 10) when destroyed or damaged below half health. Comes from mech clusters. | no |
| Toxifier generator | `ToxifierGenerator` | Biotech | 1,400 W | No fuel. Pollutes 6 ground cells every 3 days within radius about 27, and stops when it has nothing left to pollute. | no |
| Bioferrite generator | `BioferriteGenerator` | Anomaly | 4,000 W | Burns 6 bioferrite/day, holds 60. Can be switched off. | yes |
| Electroharvester | `Electroharvester` | Anomaly | up to 2,000 W | Draws from entities held on platforms within about 5 cells and lowers their containment strength by 25. Idle without a held entity nearby (exact scaling per entity: unverified). | yes |
| Gravcore power cell | `GravcorePowerCell` | Odyssey | 1,200 W | Gravship component, must stand on substructure. Research: Advanced gravtech. | no |
| Ancient reactors, life support unit | `AncientGravReactor`, `AncientTerraformer`, `LifeSupportUnit` | Odyssey | 4,000 / 4,000 / 3,200 W | Found on ancient sites and orbital platforms; not buildable. | no |

A generator stunned by EMP outputs nothing until the stun ends (wind, solar, geothermal, watermill, toxifier, electroharvester and batteries can all be stunned by EMP damage).

### Wind path

- The turbine is 7x2. Its wind path is a 7-wide strip: 10 cells deep on one long side and 6 cells deep on the other (112 cells in all). `get_building` and `check_placement` return it as the wind path, with `blockedCells`, `roofedCells` and `reductionPerBlockedCell`.
- A cell is blocked if it is roofed or holds anything flagged as blocking wind. Flagged: trees, walls, doors, natural rock, other wind turbines, wood/chemfuel/geothermal/watermill generators, batteries, sun lamps, heaters, coolers, vents, comms consoles, nutrient paste dispensers, ship parts, gravship components (Odyssey). Not flagged: solar generators, crops and bushes, conduits, and most furniture and workbenches, so the wind path is the usual place for solar panels and low crops.
- Colonists cut trees growing in the path by themselves when the turbine's auto-cut is on.

### Wind speed

- Base wind is noise between 0.04 and 2.0 that drifts over hours, multiplied by the weather's wind factor. The turbine re-reads it every 250 ticks.
- Plan on an average well under the 2,300 W rating in calm weather; pair with batteries.

## Batteries

| Property | Value |
|---|---|
| defName | `Battery` (Core, research Batteries) |
| Capacity | 600 Wd |
| Charge efficiency | 50%: 2 Wd of surplus stores 1 Wd. Discharge is lossless. |
| Self-discharge | 5 W while it holds any charge (5 Wd per day per battery) |
| Rain | Unroofed and holding more than 100 Wd, it can short out in rain: a small fire explosion (radius about 2) and a letter |
| Other | Flammability 100%, can break down, can be stunned by EMP |

- Batteries make a net keep running at night or in calm wind, and they are what makes a short circuit dangerous (below).
- `get_power` gives `storedEnergy` per grid. Hours of reserve = storedEnergy x 24 / deficit in W.

## Breakdowns ("broken down")

- A building with the breakdown comp fails at random with a mean time of 13,680,000 ticks (228 days) each, checked only while it is running (powered and on). So a base with 20 such buildings sees one about every 11 days.
- A broken-down building does nothing and draws or makes no power. The fix is not electrical: a colonist with Construction work enabled carries 1 component (`ComponentIndustrial`) to it and repairs it. Without a spare component it stays broken; the alert for it names the building.
- The feed shows this as the broken-down alert (see feed-alerts.md) and `get_building` shows the state in the inspect lines.
- Subject to breakdowns: all fuelled, wind, solar, geothermal and watermill generators, batteries, heaters, coolers, autodoors and security doors, the electric tailoring bench, machining table, electric stove, electric smelter, biofuel refinery and fabrication bench, comms console, orbital trade beacon, nutrient paste dispenser, ground-penetrating and long-range scanners, all turrets, psychic emanator, infinite chemreactor, ship landing beacon (Royalty), bioferrite generator, harvester and shaper, serum centrifuge, electroharvester, electric inhibitor and proximity detector (Anomaly), oxygen pump, vac barrier and orbital scanner (Odyssey).
- Not subject: conduits, switches, lamps, sun lamps, hydroponics basins, electric smithy, hi-tech research bench, multi-analyzer, deep drill, moisture pump, electric crematorium, televisions, vitals monitor, vanometric and unstable power cells, toxifier generator, and the Ideology and Biotech machines (biosculpter pod, neural supercharger, gene and mech buildings, rechargers).
- Odyssey: a bad gravship landing can break down 2 to 4 components at once (see `gravship.md`).

## Short circuits ("Zzztt")

Two different things carry the label "Short circuit" in a `NegativeEvent` letter.

### The storyteller event

- Can fire only if some plain `PowerConduit` belongs to a net with an active power source (a running generator or a charged battery). A net built only from hidden or waterproof conduits, or with consumers wired straight to generators, cannot be picked.
- It picks one such conduit at random.
- If any battery on that net holds more than 20 Wd: every battery on the net is emptied and a fire explosion happens at the conduit. Radius = 0.05 x sqrt(total Wd drained), kept between 1.5 and 14.9 cells. Above radius 3.5 a second, bomb-damage blast adds at 30% of that radius.

| Stored on the net | Blast radius |
|---|---|
| 600 Wd (1 full battery) | 1.5 (minimum) |
| 2,400 Wd (4 batteries) | 2.4 |
| 6,000 Wd (10 batteries) | 3.9, plus bomb blast |
| 10,000 Wd | 5.0 (letter calls it large above 5) |
| 25,600 Wd | 8.0 (letter calls it huge above 8) |

- If no battery holds more than 20 Wd: no explosion, only a fire started within 3 cells of the conduit, if anything there can burn.
- Minimum 8 days between events.
- Response: send firefighters (home area must cover the spot), expect all batteries empty, check `get_power` for consumers that dropped out. Prevention: keep batteries on a separate net behind a switch that is opened once they are full, or replace plain conduits with hidden ones.

### Rain on unroofed electrics

- Only buildings flagged for it: televisions, comms console, multi-analyzer, vitals monitor, electric crematorium, heater, sun lamp, light ball and loudspeaker and autobong (Ideology), and batteries holding more than 100 Wd.
- While it rains, roughly every 97 ticks there is a 2% roll; the chance then is 0.2 x (number of such colony buildings) x rain rate. One such building is picked and, if its own cell is unroofed and it is powered on, it shorts: a fire explosion of radius about 2 at the building and a letter.
- Fix: roof them. Generators, turrets, coolers, conduits and ordinary lamps are not affected by rain.

## Solar flare

- Game condition `SolarFlare`, letter "Solar flare" (`NegativeEvent`). Lasts 0.15 to 0.5 days (3.6 to 12 hours); at least 15 days between flares.
- All electricity on the map stops: nets deliver nothing, consumers shut off within a few seconds, batteries neither charge nor discharge (they keep their charge), the comms console is unusable, and shuttles cannot launch.
- Not affected: fuelled non-electric devices (campfires, passive coolers, torches), pawns, mechanoids.
- Maps underground are exempt.
- What to do: freezers warm up (see `temperature-and-growing.md`), plants in hydroponics basins take 1 damage every 250 ticks while the basin is unpowered and die if it lasts for hours, turrets are off. Nothing restores power early; consumers come back by themselves a few at a time when it ends.

## Eclipse

- Game condition `Eclipse`, letter "Eclipse" (`NegativeEvent`). Lasts 0.75 to 1.25 days; at least 15 days between.
- Sky light drops to zero outdoors: solar generators make nothing, outdoor crops do not grow (they need light, see `temperature-and-growing.md`), outdoors counts as dark for mood and work speed.
- Sun lamps and indoor lighting work normally. Wind, fuel, geothermal and water power are unaffected.

## Flicking

- Turning a building on or off with its power toggle (and opening or closing a power switch) only queues the change. A colonist with the Basic work type (`BasicWorker`, "flick" job) must walk there and do it. Until then the building keeps its old state; the designation shows on the building.
- `set_building_toggle` / `use_gizmo` press the button; the reply says the change is pending when a colonist is needed.

## Idle and low-power draw

| Building | Full draw | Reduced draw |
|---|---|---|
| Heater, cooler | 175 W / 200 W | 10% while the room is already at target |
| Biosculpter pod (Ideology) | 200 W | 50 W idle |
| Gene extractor (Biotech) | 200 W | 50 W idle |
| Growth vat (Biotech) | 200 W | 80 W idle |
| Oxygen pump (Odyssey) | 150 W | 10% when not in vacuum |
| Sun lamp | 2,900 W | Off outside 06:00 to 19:12 (plant resting hours) |
| Turrets, lamps | Constant | No idle mode: a turret draws its 80 to 150 W at all times (bench idle draw: unverified) |

Common draws: mini-turret 80 W, autodoor 50 W, hydroponics basin 70 W, comms console 200 W, orbital trade beacon 40 W, nutrient paste dispenser 200 W, hi-tech research bench 250 W, multi-analyzer 200 W, deep drill 200 W, scanners 700 W. For anything else use `get_def` on the building and read its power comp.

## EMP

- EMP damage stuns mechanoids, turrets and the generators and batteries listed above; a stunned generator's output reads as zero for the stun's length.
- It breaks shields (personal shield belts and projectile-intercepting shield bubbles) at once.
- It does nothing to flesh pawns. Mechanoids adapt for a while after one stun, so repeated EMP hits in quick succession do not chain.

## Not covered here

- Per-building wattage for every consumer (several hundred defs): read it with `get_def`.
- Mechanoid recharging and mech power cells (Biotech): see biotech.md.
- Ship-to-the-stars reactor startup: see feed-incidents.md.
