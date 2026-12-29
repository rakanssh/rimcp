# Temperature control and growing

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day. Temperatures are in degrees Celsius.

RimMCP tools: `get_environment` (weather, season, conditions, rooms with temperature, unroofed cells, the coolers that cool them, stored food rotting), `get_building` / `check_placement` (a cooler's `coldSide` and `hotSide`, `problems`), `set_building_toggle` (`targetTempC`), `get_zone` / `list_zones` (growing zone summary: `notGrowingReasons`, `resting`, `tooDark`, `temperature`, `fullyGrownInDays`, `minSkill`), `set_growing_zone`, `find_starting_sites` (`growingDays`).

Related files: what heat and cold do to a pawn (heatstroke, hypothermia, comfortable range, vacuum) is in health.md; food rot and freezer rules are in storage-and-rot.md; eclipse, cold snap, heat wave, volcanic winter and toxic fallout as events are in feed-incidents.md; `power.md` for what a solar flare does to heaters and coolers.

## Part 1: Temperature

### Rooms

- A room is any enclosed space; each room has one temperature. A door cell is its own tiny room.
- A room uses the outdoor temperature directly ("outdoors" for temperature) if it touches the map edge or if at least 25% of its cells are unroofed (rounded up). Heaters and coolers do nothing useful in such a room: their effect is discarded.
- Other "outdoors" tests are different and stricter or looser. For mood (the outdoors need, cabin fever) a room counts as outdoors with 300 or more unroofed cells, or if it touches the map edge and is at least half unroofed. For work-speed penalties it counts with more than 100 unroofed cells or more than 25% unroofed.
- An enclosed room drifts toward its surroundings by four paths:
  - Walls: toward the temperature on the far side of each wall cell (toward halfway to outdoor temperature where the far side is solid rock). The effect is spread over the room's cell count, so small rooms change fastest and big rooms hold temperature best.
  - Thin roof: slowly toward outdoor temperature, in proportion to the thin-roofed share of the room.
  - Unroofed cells: toward outdoor temperature about 14 times faster than through thin roof, per share of the room.
  - Thick (overhead mountain) roof: pulls only rooms warmer than 15 toward 15. It never warms a cold room. Under deep rock a room hotter than 15 cools by itself; a room colder than 15 is only affected through its walls.
- Double walls help because the gap between them is not a room cell: the inner room's wall neighbours are then wall, not outdoor air (effect size: unverified).

### Doors and vents

| Opening | Behaviour |
|---|---|
| Closed door | Equalizes the rooms on both sides a little every 375 ticks. |
| Open door (held open or in use) | Equalizes every 34 ticks: about 11 times the leak of a closed door. A freezer door propped open, or one in constant use, warms the freezer noticeably. |
| Vent (`Vent`) | Equalizes strongly between the two rooms it joins every 250 ticks, 14 times a door's rate per exchange. Can be closed with its toggle (a flick job). No power. |
| Airlock | Two doors with a small room between them: each door only exchanges with the airlock, so the leak is much smaller. |

### Heaters, coolers and passive devices

| Device | defName | Power | Effect |
|---|---|---|---|
| Heater | `Heater` | 175 W (10% at target) | Heats its own room toward the target. Full strength while the room is below 20; strength falls linearly to zero at 120. Default target 21. |
| Cooler | `Cooler` | 200 W (10% at target) | Cools the room on its cold side toward the target and pushes 1.25 times that heat out of its hot side. Default target 21. |
| Campfire | `Campfire` | 10 wood/day, holds 20 | Heats its room, same strength as a heater, but only while the room is below 28. Burns extra fuel in rain when unroofed; does not work in vacuum. |
| Passive cooler | `PassiveCooler` | 10 wood/day, holds 50 | Cools its room at about half a cooler's strength, only while the room is above 17. Cannot freeze food. |
| Sun lamp, generators, crematorium | | | Push a little heat into their room (sun lamp 3, fuelled generators 6, crematorium and bioferrite generator 12, against a heater's 21 per second). |
| Atmospheric heater (Anomaly) | `AtmosphericHeater` | 1,500 W plus 8 chemfuel/day | Raises the map's outdoor temperature toward its target (mechanism: unverified). |

- Target temperature range for heaters and coolers: -50 to 50. Heating or cooling power is divided by the room's cell count, so one device changes a 20-cell room five times faster than a 100-cell room.
- Rule of thumb only (unverified): one cooler holds a freezer of about 30 to 50 cells below zero in temperate summer; add a second cooler or double walls in hot biomes.

### Cooler orientation

- A cooler is a 1x1 building that must sit in a wall line between two spaces. Its cold side is the cell behind it and its hot side is the cell in front of it, relative to its rotation.

| Rotation (as RimMCP reports it) | Cold side (room being cooled) | Hot side (heat exhaust) |
|---|---|---|
| North (0) | south, z - 1 | north, z + 1 |
| East (1) | west, x - 1 | east, x + 1 |
| South (2) | north, z + 1 | south, z - 1 |
| West (3) | east, x + 1 | west, x - 1 |

- RimMCP gives `coldSide` and `hotSide` with each cooler in `get_building`, `list_buildings detail=normal` and `check_placement`, plus `problems` such as: a side is blocked by a wall, both sides are in the same room or both outdoors, or the cold side is outdoors (it is facing the wrong way).
- A cooler does nothing if either side cell is impassable.
- Efficiency drops as the gap grows. Take gap = hot-side temperature minus cold-side temperature, or hot-side temperature minus 40 if that is larger; efficiency = 1 - gap / 130. So a cooler stops entirely when the cold side is 130 degrees below the hot side, and one exhausting into a room hotter than 40 is weakened even if the cold room is warm.
- The exhaust must go somewhere that can lose heat: outdoors, or a room open to the sky. Exhausting into a closed room heats that room without limit and then the cooler loses efficiency. A cooler fitted backwards cools the outdoors and heats the room.
- A cooler can serve as a heater for the room on its hot side.

### Outdoor temperature

- Outdoor temperature = the tile's average for the time of year (latitude, elevation and season) + a day/night swing of up to plus or minus 7 (coldest before dawn, warmest in the afternoon) + a small random daily offset + offsets from active conditions (heat wave, cold snap, volcanic winter and similar).
- A year is 60 days in four 15-day quadrums: Aprimay, Jugust, Septober, Decembary. Which season a quadrum is depends on latitude and hemisphere; near the equator there are no real seasons. `get_environment` reports the local season.
- `get_environment` gives the current outdoor temperature and each room's temperature. Trust those over estimates.

## Part 2: Growing

### When a plant grows

Growth rate = fertility factor x temperature factor x light factor x condition factors. Growth only happens while the plant is not resting.

| Factor | Rule |
|---|---|
| Resting | Plants rest (zero growth) before 06:00 and after 19:12 local time: they grow during 55% of the day. A crop with "3 grow days" therefore needs about 5.5 real days at 100% rate. `fullyGrownInDays` from RimMCP already accounts for this. |
| Temperature | By the cell's temperature (room temperature indoors). No growth at or below the minimum (0 for almost every plant) or at or above 58. Rises linearly from 0 to 100% between 0 and 6, full between 6 and 42, falls linearly to 0 between 42 and 58. Desert plants (agave, cacti, drago, palm and a few grasses) tolerate up to 75. |
| Light | Most crops need more than 51% light and reach full rate only at 100%: rate rises linearly between. Daylight is 100%; an ordinary lamp is not enough (lamp light level about 50%: unverified). Decorative flowers, dye plants, bonsai and fibercorn start at 30%. Cave fungi (glowstool, agarilux, bryolux, nutrifungus, timbershroom) need darkness and are damaged by light. |
| Fertility | Factor = fertility x sensitivity + (1 - sensitivity). A plant with sensitivity 1.0 on rich soil (1.4) grows at 140%; with sensitivity 0.4 at 116%. Each plant also has a minimum fertility below which it cannot be planted at all. |
| Blight | A blighted plant does not grow. |
| Noxious haze (Biotech) | Exposed plants grow at 50%. |
| Drought (Odyssey) | A condition that reduces growth while active (factor: unverified). |
| Vacuum (Odyssey) | No growth at 50% vacuum or more, and plants take damage in vacuum unless vacuum resistant. |

### Soil and growers

| Terrain / grower | Fertility |
|---|---|
| Rich soil, riverbank | 1.4 |
| Soil, marshy soil, mossy terrain, glowforest and grassland soil (Odyssey) | 1.0 |
| Gravel (stony soil), fungal gravel (Ideology) | 0.7 |
| Sand | 0.1 |
| Hydroponics basin | 2.8 |
| Ice, broken asphalt, packed dirt | 0 |

- Hydroponics basin (`HydroponicsBasin`): 1x4, 70 W, research Hydroponics. Only crops tagged for it (table below). If the basin loses power, each plant in it takes 1 damage every 250 ticks until power returns: a long outage or solar flare kills the crop. Needs light like any other grower: use a sun lamp.
- Sun lamp (`SunLamp`): 2,900 W, lights a radius of about 5.8 cells to full growing light, on from 06:00 to 19:12 and off by itself during the resting hours. It blocks wind for turbines, pushes a little heat, and shorts out in rain if unroofed. One lamp covers 100 growable cells in the usual disc layout (count: unverified).
- Indoor growing needs: a roofed, enclosed room kept between 6 and 42 (heater in winter), a sun lamp, and soil or basins. An eclipse does not affect it; a solar flare turns off the lamp and heater.

### Sowing rules

- A colonist sows a cell only if: the cell's temperature is inside the plant's growth range right now, snow or sand depth on it is under 0.2, the plant's minimum fertility is met, the pawn's Plants skill is at least the crop's minimum, and any research the crop needs is done. Cave fungi can only be sown under a roof and in the dark; trees cannot be sown under a roof.
- A growing zone shows why nothing is being sown through `notGrowingReasons` and `blockers` in RimMCP's zone summary (too cold, resting, too dark, no skilled grower).
- `allowSow` and `allowCut` on a zone are the zone's two toggles. Turn sowing off before winter so seeds and labour are not wasted on crops that cannot ripen.
- Sowing never fails. Harvesting can: see below.

### Harvest

- A crop can be harvested from 65% growth, but yield is scaled: 50% of the listed yield at the minimum growth, rising linearly to 100% at full growth. A damaged plant yields less (down to half at zero health). Difficulty multiplies crop yield: 120% on the two easiest settings, 95% on the second hardest, 80% on the hardest.
- Harvest failure: each harvest by a human is wasted with chance (1 - the pawn's plant harvest yield stat). That stat by Plants skill: 0: 60%, 1: 70%, 2: 75%, 3: 80%, 4: 85%, 5: 90%, 6: 95%, 7: 97.5%, 8: 100%, then about +1% per level. So a skill-0 grower loses 40% of harvests; from skill 8 none are lost and above it yields rise slightly. Blighted plants being cut never count as a failure.
- A ripe crop left standing dies when its lifespan runs out (8 times its grow days unless stated) with a "left unharvested" message.
- Most crops are destroyed by harvesting and must be sown again. Berry bushes, agave and ambrosia regrow from 30% after picking.

### Cold, dark and other deaths

- Below the growth minimum a plant only stops growing. It is harmed by cold only when it stands in a room that uses outdoor temperature and the air falls below its growth minimum minus 10 to 18 (a fixed random threshold per plant, so -10 to -18 for most crops). It then becomes leafless; plants flagged to die when leafless (all the food and fibre crops in the table except healroot) die at that moment. Trees and wild bushes survive leafless and recover after at least a day of warmth.
- Result: a first frost a little below zero costs growth time but not the crop; a hard freeze around -10 or lower kills fields. Harvest early (at 65% or more) if a cold snap is forecast by a letter.
- Light-needing plants kept in the dark for 450,000 ticks (7.5 days) start to die, if the plant is flagged for it (which plants: unverified).
- Toxic fallout and pollution (Biotech): crops that need clean ground die on polluted terrain; toxipotato needs polluted ground; devilstrand grows on either.
- Fire, trampling by large animals and grazing also destroy crops; animals eat any crop with nutrition once it is past 10% growth.

### Blight

- Crop blight event (a `NegativeEvent` letter): picks one blightable crop plant and infects plants of the same kind within radius 11, each with a chance that falls with distance.
- A blighted plant stops growing, loses 5 health per day, and its blight severity starts at 20% and rises 100% per day. From 28% severity it spreads to blightable plants within 4 cells, on average every 16.8 hours at first and every 2.1 hours at full severity.
- Fix: cut every blighted plant at once (the game offers a "cut blighted" designation; with RimMCP use `designate` cut on them). Cutting one blighted plant also marks the blighted plants touching it. Firebreak gaps of more than 4 cells between fields stop the spread.
- Never blightable: devilstrand and the cave fungi. Trees are not crops for this purpose (unverified).

### Crop table

Grow days are days of active growth at 100% rate; multiply by about 1.82 for calendar days because of resting hours, and more on poor soil. Yield is per plant at full growth with skill 8 or more. "Hydro" = may be planted in hydroponics. All need research only where stated.

| Crop | defName | DLC | Grow days | Yield per plant | Fertility sensitivity | Min fertility | Min Plants skill | Hydro | Notes |
|---|---|---|---|---|---|---|---|---|---|
| Rice | `Plant_Rice` | Core | 3 | 6 rice | 1.0 | 0.7 | 0 | yes | Fastest food; best on rich soil and hydroponics |
| Potato | `Plant_Potato` | Core | 5.8 | 11 potatoes | 0.4 | 0.7 | 0 | yes | Best choice on gravel or poor soil |
| Corn | `Plant_Corn` | Core | 11.3 | 22 corn | 1.0 | 0.7 | 0 | no | Least labour per food; long, so risky in short seasons |
| Strawberry | `Plant_Strawberry` | Core | 4.6 | 8 berries | 1.0 | 0.7 | 5 | yes | |
| Haygrass | `Plant_Haygrass` | Core | 7 | 18 hay | 0.6 | 0.7 | 0 | no | Animal feed, not for people |
| Cotton | `Plant_Cotton` | Core | 8 | 10 cloth | 1.0 | 0.7 | 0 | yes | |
| Healroot | `Plant_Healroot` | Core | 7 | 1 herbal medicine | 1.0 | 0.7 | 8 | yes | Slow to sow and harvest; survives leafless |
| Hops | `Plant_Hops` | Core | 5 | 8 hops | 0.7 | 0.7 | 3 | yes | For beer |
| Smokeleaf | `Plant_Smokeleaf` | Core | 7.5 | 9 leaves | 1.0 | 0.7 | 4 | yes | Drug crop |
| Psychoid | `Plant_Psychoid` | Core | 9 | 8 leaves | 0.4 | 0.5 | 6 | yes | Drug crop |
| Devilstrand | `Plant_Devilstrand` | Core | 22.5 | 6 devilstrand | 1.0 | 0.5 | 10 | no | Research Devilstrand; not blightable; tolerates pollution |
| Cocoa tree | `Plant_TreeCocoa` | Core | 16 | 20 chocolate | 0.5 | 0.7 | 8 | no | Research Cocoa; a tree, not sowable under a roof |
| Rose, daylily | `Plant_Rose`, `Plant_Daylily` | Core | 1.5 | none | 1.0 | 0.7 | 0 | no | Decorative (beauty); need 30% light; short-lived |
| Tinctoria | `Plant_Tinctoria` | Core | 2 | 1 dye | 1.0 | 0.7 | 0 | yes | Needs 30% light |
| Trees for wood | `Plant_TreePoplar`, `Plant_TreeOak`, ... | Core | 12 to 35 | 10 to 60 wood | 0.5 | 0.7 | 6 | no | Research Tree sowing; poplar 15 days for 27 wood is the usual pick; teak and cypress 60 wood in 32 to 35 days |
| Saguaro cactus | `Plant_SaguaroCactus` | Core | 5 | 15 wood | 0 | 0.05 | 6 | no | Research Tree sowing; grows on sand; heat tolerant |
| Timbershroom | `Plant_Timbershroom` | Core | 20 | 25 wood | 0.5 | 0.01 | 6 | no | Cave fungus: needs roof and darkness; research Tree sowing |
| Nutrifungus | `Plant_Nutrifungus` | Ideology | 6 | 11 fungus | 0.15 | 0.3 | 0 | yes | Needs roof and darkness, dies in light; for tunneller-style colonies |
| Fibercorn | `Plant_Fibercorn` | Ideology | 6 | 2 wood | 0.1 | 0.2 | 0 | yes | Wood without trees; needs 30% light (availability may depend on ideoligion: unverified) |
| Bonsai tree | `Plant_TreeBonsai` | Ideology | 1.5 | 2 wood | 0.5 | 0.7 | 6 | no | Decorative; planted in pots (unverified) |
| Toxipotato | `Plant_Toxipotato` | Biotech | 4.9 | 7 toxipotatoes | 0 | 0.5 | 0 | yes (unverified) | Only on polluted ground |
| Gray pine, witchwood, rat palm, pebble cactus | | Biotech | 28 | 6 to 8 wood | 0 | 0.5 | 6 | no | Polluted-biome trees |
| Snagroot | `Plant_TreeSnagroot` | Odyssey | 52 | 8 wood | 0 | 0.5 | 6 | no | |

Not sowable but harvestable when found wild: berry bush (10 berries, regrows), wild healroot (1 herbal medicine), agave (10 agave, regrows), ambrosia (4 ambrosia, appears by event), glowstool / agarilux / bryolux (cave fungi; 20 and 35 raw fungus for the first two), and Odyssey's boomshroom (8 chemfuel) and psilocap. The anima tree (Royalty), gauranlen tree (Ideology), polux tree (Biotech), harbinger tree (Anomaly) and archean tree (Odyssey) are special single plants that cannot be sown as crops; see ideology.md, biotech.md and anomaly.md.

For any plant not listed, `get_def` on its defName returns grow days, yield, sow tags, light and fertility values.

### Growing period ("growing days")

- The game's "growing period" for a world tile is the set of twelfths of the year (5-day blocks, 12 per year) whose average outdoor temperature lies between 6 and 42. It is a property of the tile's climate, not of the weather on a given day.
- RimMCP's `find_starting_sites` reports `growingDays` = number of such twelfths x 5, on the 60-day year: 60 means year-round, 30 means half the year, 0 means never (ice sheet, sea ice).
- Inside the growing period outdoor crops can still be stopped by a cold snap, an eclipse, volcanic winter or toxic fallout; outside it, the odd warm day does not make a season. Plan the last outdoor sowing so the crop's calendar days fit before the period ends, and keep enough stored food for the rest of the year (daily food need is in health.md).

### Trees, wild plants and grazing

- Wild plants regrow by themselves at a rate set by the biome (regrow time about 13 days in tropical swamp, 20 in temperate forest, 25 to 28 in boreal forest and tundra, 35 in desert); nothing grows wild on ice sheet or sea ice.
- Trees: harvest (chop) from full growth for full wood; an immature tree gives less. Sown trees need Plants 6 and the Tree sowing research.
- Grazing animals eat grass and other wild plants past 10% growth, and hay or kibble from storage when nothing grows. In winter (plants leafless or under snow) pen animals need stored feed; the game raises an alert when pen animals have nothing to eat (see feed-alerts.md).
- Odyssey adds biome-specific wild plants (reeds, lily pads, lotus, nightgrass, fireweed, magma cactus and others) that are scenery or forage, not crops.

## Not covered here

- Exact temperature drift numbers for a given room: the model above gives direction and relative speed only; read actual temperatures from `get_environment`.
- Fishing (Odyssey) and animal husbandry yields.
- Every wild plant and tree species: use `search_defs` with the plant category and `get_def`.
