# Odyssey: biomes, space, vacuum, fishing and the rest

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Everything in this file is Odyssey DLC. The gravship itself, shuttles and pods are in gravship.md. Use `get_def` and `search_defs` for anything listed here only by name.

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

## 1. New biomes

| Biome (defName) | Animals | Plants | Disease interval | Movement | Notes for play |
|---|---|---|---|---|---|
| `Grasslands` | 3.7 | 1.0 | 50 days | 1 | Open, fertile, easy. Wild crops grow here. |
| `Glowforest` | 4.8 | 0.75 | 50 days | 2 | Dense, dark forest with glowing plants; slow world travel. Boomshroom and spore events belong here. |
| `GlacialPlain` | 2.0 | 0.4 | 90 days | 1.5 | Marked as an extreme biome. Cold; little grows. |
| `LavaField` | 2.2 | 0.45 | 65 days | 1.5 | Lava terrain and volcanic events (ash, debris, lava emergence and flow). |
| `Scarlands` | 1.0 | 0.4 | 50 days | 1 | War-ruined land: few animals, ruins and pollution features. |
| `Space` / `Orbit` | 0 | 0 | - | - | Vacuum. Outdoor temperature is a constant -75 C. See section 3. |

The animal and plant columns are the biome's density values (relative, not counts). "Disease interval" is the mean time between disease events at the biome's base rate.

Hazard terrain an agent should not path or build through: deep and shallow lava, thin ice, toxic water of every depth, floodwater during seasonal flooding. `check_placement` and `check_reachable` give the game's answer for a cell.

## 2. Landmarks and map features (tile mutators)

A world tile can carry features that change the map generated there. `find_starting_sites` and `list_world` name them. There are 82 in the data; the ones that change decisions:

| Group | Features | Effect in outline |
|---|---|---|
| Water and coast | headwater, river confluence, river island, delta, lake, lake with island, pond, oasis, wetland, lakeshore, archipelago, coastal island, peninsula, bay, coastal atoll, fjord, harbor | More water: fishing, defensible chokepoints, less buildable land. |
| Hazard water | toxic lake, hot springs, dry lake | Toxic water harms; hot spring water gives a good mood thought when used. |
| Terrain shape | valley, cavern, chasm, crevasse, plateau, cliffs, hollow, basin, dunes, ice dunes, iceberg, terraforming scar | Changes hills, mountain cover and chokepoints. Caverns and caves mean overhead mountain (infestations: combat-threats.md). |
| Caves | lava caves, ice caves, cave pools | Underground areas with their own temperature and hazards. |
| Lava | lava flow | Lava on the map at start; lava events more relevant. |
| Soil | marshy, sandy, fertile, muddy, dry ground | Shifts fertility and where heavy buildings can stand. |
| Climate | foggy, sunny, wet climate, windy | Weather mix; windy helps wind turbines, sunny helps solar. |
| Life | increased or decreased animal life, animal habitat, increased or decreased plant life, plant grove, archean trees, increased or decreased fish | Food supply and wood. |
| Resources | mineral rich, obsidian deposits, junkyard, high geothermal activity, stockpile, ancient quarry | More ore, steam geysers or salvage. |
| Pollution | increased pollution | Starts polluted (Biotech rules in biotech.md). |
| Ancient vents | ancient smoke vent, ancient toxic vent, ancient heat vent | A structure that keeps emitting smoke, tox gas or heat until dealt with (the heat vent drives the `HeatVentHeat` condition). |
| Ruins | ruins, frozen ruins, ancient uplink | Lootable structures, sometimes defended. |
| Ancient structures | ancient garrison, ancient warehouse, ancient chemfuel refinery, ancient launch site, infested settlement | Large defended sites with loot; also offered as quest sites. |
| Special | insect megahive, mixed biome | A very large hive on the map; or two biomes on one tile. |

Exact generation rules for each feature are not listed; read the map after arrival.

## 3. Orbit, space maps and vacuum

- The world has a second layer, **Orbit**, reached by gravship or shuttle. Distances there cost 20 times the fuel per tile (gravship.md).
- Space maps (asteroids, platforms, wrecks, satellites, the mechhive) are in vacuum with an outdoor temperature of -75 C.
- Only incidents, map conditions and raid arrival modes that are whitelisted for space happen there, and raid points are multiplied by 0.85. Caravans cannot be formed in orbit.

### Vacuum exposure

| Rule | Value |
|---|---|
| When it applies | Once per second, to a pawn standing in a cell whose vacuum level is 0.5 or more, on a vacuum biome map. |
| Gain | 0.02 severity per second x the cell's vacuum level x (1 - the pawn's vacuum resistance). |
| Unprotected pawn in full vacuum | Lethal (severity 1.0) in about 50 seconds = 3,000 ticks. |
| Recovery | -0.1 severity per second once out of vacuum (or fully resistant). |
| Vacuum resistance 100% or more | No exposure at all. |

Stages of `VacuumExposure`: hidden below 0.15; initial 0.15 (consciousness -5%, pain +5%); mild 0.3 (-10%, +8%); moderate 0.5 (-20%, +10%); extreme 0.85 (pain +20%; other effects of this stage unverified); death at 1.0.

Uncovered skin also takes **vacuum burns** (`VacuumBurn` injuries) on body parts not covered by protective apparel; a piece counts as protective when it gives at least 10% vacuum resistance.

### Vacuum resistance sources

| Source | Vacuum resistance |
|---|---|
| Vacsuit (`Apparel_Vacsuit`), kid vacsuit | 32% |
| Vacsuit helmet (`Apparel_VacsuitHelmet`) | 69% (suit + helmet = 101%: full protection) |
| Two Core power-armour body pieces | 67% and 65% (which armours: read the stat on the item) |
| Their helmets | 30% each (so a full set is 95-97%: slow exposure, not immunity) |
| Gene `VacuumResistance_Partial` (starjack) | 45% |
| Gene `VacuumResistance_Total` | 100% |
| `VacskinGland` implant | adds resistance (value: `get_def`) |

Vacsuits need the OrbitalTech research (1,000, hi-tech bench).

### Keeping a room breathable

- A room is safe when it is sealed and has had oxygen pumped in. A breach (a missing wall, an open airlock to space) vents it.
- **Oxygen pump** (`OxygenPump`): wall-mounted, 150 W, 100 steel + 2 components. It fills its room at a rate that falls with room size: 0.01 air per second per hundred cells, so a large room fills slowly and needs several pumps.
- **Vac barrier** (`VacBarrier`): 50 W, 40 steel + 2 components. Holds air in an opening while letting pawns pass (unverified: exact pass rules).
- Heat: space is -75 C, so sealed rooms need heaters. The gravship warns when it has fewer than one heat source per 250 substructure cells or one oxygen pump per 400 (gravship.md).
- The game raises a low-oxygen alert for colonists in thin air (see feed-alerts-dlc.md), and pawns without protection look for air by themselves.

## 4. Fishing

- Designate a **fishing zone** on water (`set_zone`; zone type fishing). Work type `Fishing` (skill used: **Animals**). Research: Fishing (600, Neolithic; tribal starts have it).
- Each water body has its own fish population. Size sets the maximum population and which fish appear: bodies under 75 cells have no fish; common fish are certain from 200 cells; uncommon fish need 400 cells or more.
- One catch takes 7,500 ticks (3 hours) of work before the pawn's fishing speed. Fishing speed is 75% at Animals 0 and rises with skill.
- Yield per catch scales with the population: 1 fish item at population 25, 3 at 100, 6 at 300, times the pawn's fishing yield stat (which also scales with difficulty).
- Fishing is blocked when the population is below 10. The population regrows by a factor of 2.5% per day, and a water body's minimum stock is 20 (unverified: whether fishing itself can push it under 20). A small pond is fished out quickly: keep several zones or large bodies.
- A fishing zone on frozen water cannot be used (unverified; the zone checks for ice once a second).
- Special results per catch: 5% chance of an uncommon fish, 1% chance of a rare catch (what it yields is unverified; at most once per 300,000 ticks = 5 days), 2% chance of a bad outcome (at most once per 120,000 ticks = 2 days). Bad outcomes are fish that escape, or bite or spike the fisher for a minor injury.
- Polluted water yields toxfish: chance 0 at 5% pollution rising to 60% at 80%.
- Fish are raw food that rots like meat (storage-and-rot.md). 14 fish kinds exist, by water type and biome.
- The `GillRot` condition is a fish disease event that cuts fishing for its duration; the `increased fish` / `decreased fish` features shift populations.
- Ideoligion precepts on fishing: prohibited, disapproved, sacred (ideology.md for how precepts block or reward work).
- Some animals fish for themselves (1,500 ticks per attempt).

## 5. Incidents and conditions

Listed with their letters and durations in feed-incidents.md. By name: volcanic ash, volcanic debris, lava emergence, lava flow, seasonal flooding, drought (preceded by a silent "initial drought conditions"), boomshroom sprout, bioluminescent spores, gill rot, orbital debris, mechanoid signal (gives a quest). Conditions without an incident of their own: darkened skies, windy, heat vent emissions, deep freeze.

New weather: windy, tox rain, sandstorm, blind fog, overcast, blizzard, torrential rain, and the fixed "orbit" weather on space maps.

## 6. Quests and sites

| Kind | What it is |
|---|---|
| Grav engine quest (`GravEngine`) | Gives a colony without one its first grav engine. |
| Gravship wreckage | A site with gravship parts to salvage. |
| Gravcore quests | A chain of sites, each holding a gravcore: mechanoid relay, cave system (insect lair), ancient reactor, orbital mechanoid platform, ancient stockpile, crashed mechanoid platform, abandoned orbital platform, frozen terraformer, and finally the mechhive. |
| Opportunity sites (surface) | Ancient launch site, garrison, chemfuel refinery, warehouse, infested settlement, ancient mercenaries camp, bandit camp, item stash, ancient complex, alpha thrumbo sighting, abandoned settlement, survey site. |
| Opportunity sites (orbit) | Asteroid (mining), orbital item stash, abandoned platform, orbital wreck, mechanoid platform, satellite. |
| Orbital fugitive | A person in orbit asking for pickup. |
| Mechanoid signal | Quest handed out by the incident of the same name. |

Gravcores (`Gravcore`) are the item these quests pay; they are spent on gravship growth and advanced parts (unverified: the exact uses and counts). Gravship upgrade parts (fuel optimizer, pilot subpersona core, shield generator) come as quest rewards, from sealed containers on platforms and ruins, and from some orbital traders.

### The mechhive ending

The last gravcore quest leads to the orbital mechhive, a destination that needs a signal jammer on the gravship. It is a large defended mechanoid map built around a cerebrex core with stabilizers; destroying the core is the Odyssey ending and gives colony-wide mood thoughts (`DestroyedMechhive`). The fight details are not documented here (unverified beyond the buildings named in the data).

### The Gravship scenario

`TheGravship` starts the colony with BasicGravtech and biofuel refining researched and with 400 gravlite panels, 850 steel, 100 chemfuel, 40 components, 40 medicine, 60 packaged survival meals. Mechanoids pursue the colony: on each map a warning letter (`ThreatSmall`) arrives first and a mechanoid raid follows, and both repeat for as long as the colony stays.

| Timer | Value |
|---|---|
| First warning after arriving at the first map | 2,700 ticks |
| First raid there | 30,000 ticks (12 hours) |
| Later maps: warning | 840,000-960,000 ticks (14-16 days) after arrival |
| Later maps: raid | 1,080,000-2,100,000 ticks (18-35 days) after arrival |
| Follow-up raid | 30,000 ticks after the previous one |

The practical rule: in this scenario, leave each map before its raid timer runs out.

## 7. People, animals and gear

- **Xenotype `Starjack`** (needs Biotech genes to matter): partial vacuum resistance (45%), moves faster in low gravity, tolerates deep cold, excellent Construction; weak melee, terrible Melee, Mining and Animals skills, prefers enclosed dark places.
- **Meme `Shipborn`** and precepts `Nomadic_Preferred`, `SpaceHabitat_Preferred`: an ideoligion that wants to keep moving or live in space (ideology.md).
- **New animals** (44): land animals from prairie dog to mastodon and alpha thrumbo; birds; coastal animals (walrus, seal, sea lion, otter, crabs, sea turtle); insects (larva, hive queen, locust). Stats: `get_def`.
- **Animal abilities** unlocked by training: forage, dig, comfort, attack target, and species abilities such as terror roar, war trumpet, thrumbo roar, egg spew, sludge spew.
- **Sentience catalyst**: an item used on an animal; it lets the animal learn training its species normally cannot.
- **Drones**: hunter drone, wasp, sentry drone. Hostile ones guard sites; the colony can build hunter and wasp drone traps and a hunter drone pack (research HunterDrones, 1,600).
- **Mechanoid**: cyclops (medium class). Combat detail: combat-threats.md.
- **Unique weapons**: 13 "unique" variants of ordinary guns and the greatbow, each carrying weapon traits. 42 traits exist: ammunition types (tox, incendiary, EMP, piercing, hollow-point, high-power, heavy rounds), sights and barrels (range and accuracy up or down), handling (quick reload, rapid fire, extended magazine, lightweight, cumbersome), looks (ornamental, ugly, inlays: beauty and value), and under-barrel launchers that add an ability (frag, EMP, smoke, incendiary). Read a weapon's traits with `find_things` detail or `get_def` on the trait.
- **Beam weapons**: research BeamWeapons (4,000, multi-analyzer).
- **Other research**: HeavyBridges (800) for bridges that carry heavy buildings.
- **New materials**: gravlite panels, vacstone (blocks used by large thrusters), obsidian, shuttle engine (shuttle ingredient, unverified), gravcore.
- **Implants**: blood warmer, pilot assistant (piloting), vacskin gland.
- **Drug**: psilocap, from the psilocap plant (drugs.md).
- **Plants**: wild versions of crops (cotton, psychoid, smokeleaf, strawberry, fibercorn, tinctoria, cocoa), water plants, archean trees (grown from archean seeds), fireweed, magma cactus, boomshroom (explodes when damaged).

## Left out

- Per-animal stats, per-fish nutrition and biome fish tables: `get_def`.
- Map generation rules of each landmark and site, and site defender strength.
- Quest reward tables and the full gravcore chain order: `list_quests` shows each quest's text and rewards.
- Orbital trader stock and orbital settlement behaviour.
- Exact effects of each weapon trait: `get_def` with kind `WeaponTraitDef`.
