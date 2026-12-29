# Incidents and game conditions

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

An incident is something the storyteller (or a quest, ritual or building) makes happen. Most raise a letter, which RimMCP writes to the feed with its `letterDef` and `label`; a few raise only an on-screen message or nothing at all. This file lists every `IncidentDef` and every `GameConditionDef` in the six data folders: what happens, how long, and what to do. Letter defs and feed severities are explained in feed-letters.md.

Time: 60 ticks = 1 second at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

Reading the tables:

- "Letter" is the label and def the feed shows. ThreatBig = critical, ThreatSmall = high, NegativeEvent = medium, the rest low.
- "Category" is the incident's own category (ThreatBig, ThreatSmall, Misc, and so on). It decides how the storyteller schedules it and is not always the same as the letter def: several ThreatBig incidents send a ThreatSmall or NeutralEvent letter.
- Limits such as "from day 60" or "at most every 15 days" come from the def (earliest day, minimum refire days).
- Incidents whose base chance is 0 never fire from the storyteller's random draw; a quest, ritual, scenario or other game system fires them.
- Look up any def with `get_def` or `search_defs`. Active conditions on a map are in `get_environment`.

## Game conditions

A game condition is a lasting state on a map or the whole world. Each has a transition time at start and end during which its effect ramps.

### Core conditions

| defName | Label | Effect | Duration when fired by its incident | What to do |
|---|---|---|---|---|
| Eclipse | eclipse | Sunlight is removed: the sky's light goes to zero (ramp 200 ticks). Outdoors is dark, so solar generators give nothing and plants that need light stop growing. World-wide | 45,000 to 75,000 ticks (0.75 to 1.25 days) | Check stored power and other generators. See power.md. Not a breakdown: nothing needs repair |
| SolarFlare | solar flare | Electricity is disabled on every map: power nets deliver nothing and the comms console cannot be used. World-wide | 9,000 to 30,000 ticks (0.15 to 0.5 days) | Wait. Watch freezer and room temperatures, turrets are off, keep food cold doors shut. See power.md for batteries |
| PsychicDrone | psychic drone: <level> (<gender>) | A mood penalty for one gender only (the gender of a random colonist when it starts). Level by the colony's threat points: under 800 low (mood -12), under 2,000 medium (-22), otherwise high (-30). Scaling by psychic sensitivity (unverified) | 45,000 to 105,000 ticks (0.75 to 1.75 days). At most every 15 days | Raise mood of the affected gender (good food, recreation, drugs if policy allows) and watch break risk. See needs-mood.md |
| PsychicSoothe | psychic soothe: <gender> | A mood bonus (+16) for one gender | 90,000 to 180,000 ticks (1.5 to 3 days) | Nothing |
| ToxicFallout | toxic fallout | Every 3,451 ticks each pawn standing under open sky gains toxic buildup: about 0.023 severity, cut by toxic resistance and toxic environment resistance, roughly 0.40 per day unprotected. Unroofed plants die off over time, unroofed perishable items rot faster, no wild animals or wild plants appear, and outdoor recreation is not allowed. Roofed cells are safe. Ramp 5,000 ticks | 150,000 to 630,000 ticks (2.5 to 10.5 days). Not before day 60, at most every 90 days | Keep everyone, including animals, under a roof (`set_area` and `set_pawn_assignment`). Harvest what you can early, rely on stored food and indoor growing. Roofed walkways let pawns move between buildings |
| VolcanicWinter | volcanic winter | Outdoor temperature drops by up to 7 C, the sky dims, wild animal numbers fall by up to half, outdoor recreation is not allowed. Ramps in and out over 50,000 ticks | 450,000 to 2,400,000 ticks (7.5 to 40 days). Not before day 60, at most every 140 days | Expect slower crops and a shorter growing season. Stock food, check heating |
| HeatWave | heat wave | Outdoor temperature rises by up to 17 C (ramp 12,000 ticks). Fires only when the seasonal temperature is 20 C or more | 90,000 to 210,000 ticks (1.5 to 3.5 days). At most every 30 days | Cool bedrooms and the freezer, watch for heatstroke, keep pawns indoors at midday. See temperature-and-growing.md |
| ColdSnap | cold snap | Outdoor temperature falls by up to 20 C (ramp 12,000 ticks). Fires only when the seasonal temperature is above 0 C and below 15 C | 90,000 to 210,000 ticks (1.5 to 3.5 days). At most every 30 days | Crops may die: harvest. Heat rooms, dress pawns warmly, watch for hypothermia |
| Flashstorm | flashstorm | Lightning strikes a random unroofed, standable cell every 320 to 800 ticks inside a circle of radius 45 to 60 cells around a centre (the letter's target). Strikes start fires. Rain is suppressed for 30,000 ticks after it ends | 4,500 to 6,000 ticks (about 2 hours). At most every 15 days | Keep pawns away from the area, then fight fires near anything you own. Fires far from the colony can be left |
| Aurora | aurora | Night sky lights up; pawns skygaze far more often and gain more recreation from it. Ends early once the sun is up. Its mood effect was not read (unverified) | 7,500 to 21,000 ticks (3 to 8.4 hours) | Nothing |
| ClimateCycle | climate cycle | A scenario condition that swings temperature over the years | Permanent (scenario) | |
| Planetkiller | planetkiller | A scenario condition that ends the game at a set time | Scenario | |
| PsychicDroner | psychic droner | The psychic-drone condition when it comes from a building (the psychic ship part or a Royalty droner) instead of the incident | Until the source is destroyed | Destroy the source |

Conditions that exclude each other: psychic drone and psychic soothe; heat wave and cold snap; heat wave and volcanic winter. The psychic drone and soothe incidents also do not fire while a psychic ship part is on the map.

### Royalty conditions (from condition-causer buildings)

These come from a hostile building on a nearby world site, offered as the "problem causer" quest. They last until the building is destroyed (unverified: read from the def layout, not from the quest code).

| defName | Label | Effect |
|---|---|---|
| SunBlocker | sun blocked | Same as an eclipse, for as long as it stands |
| GiantSmokeCloud | giant smoke cloud | Dims the sky (ramp 5,000 ticks) |
| ToxicSpewer | toxic spewer | Same rules as toxic fallout |
| WeatherController | forced weather | Holds one weather in place (the def's default is fog) |
| ClimateAdjustment | climate adjustment | Shifts outdoor temperature by a set offset |
| PsychicSuppression | psychic suppression | Gives every humanlike of one gender a psychic-suppression condition |
| EMIField | EMI field | Same as a solar flare: electricity disabled |

### Biotech, Anomaly, Odyssey conditions

| defName | DLC | Label | Effect | Duration |
|---|---|---|---|---|
| NoxiousHaze | Biotech | acidic smog | Happens on maps near polluted world tiles (nearby pollution score of 0.05 or more; more pollution, more often). Dims the sky, plants grow at half speed, no wild animals or wild plants appear, outdoor recreation is not allowed, penned animals seek shelter. Hidden while toxic fallout is active | 60,000 to 120,000 ticks (1 to 2 days) |
| DeathPall | Anomaly | death pall | A fog that raises the dead: every 600 to 1,800 ticks one corpse that has been dead at least 15,000 ticks (6 hours) gets up as a shambler, which then lasts 60,000 ticks (1 day). A "Death pall clearing" letter marks the end | 60,000 to 180,000 ticks (1 to 3 days) |
| BloodRain | Anomaly | blood rain | Humanlikes and animals standing in it build up blood rage, which ends in berserk violence. Also halves shooting accuracy and stops neutral visitors. Penned animals seek shelter | 19,800 to 90,000 ticks (0.33 to 1.5 days) |
| GrayPall | Anomaly | gray pall | A weather-like fog with a mood thought; lowers accuracy slightly | (unverified) |
| HateChantDrone | Anomaly | hate chanting: <level> | A mood drone with levels, made permanent when created; it is tied to hate chanters (unverified: how the level changes and what ends it) | Until removed by its source |
| UnnaturalDarkness | Anomaly | unnatural darkness | Total darkness in stages, part of a quest. Blocks other incidents and neutral visitors while active. Silences eclipse, solar flare and aurora. See anomaly.md | Quest-driven |
| UnnaturalHeat | Anomaly | unnatural heat | Raises temperature gradually while its source lasts | Source-driven |
| VolcanicAsh | Odyssey | volcanic ash | Lava field biome. Every 3,251 ticks each unroofed pawn that breathes gets or renews an ash condition; leaves ash filth | 120,000 to 240,000 ticks (2 to 4 days) |
| VolcanicDebris | Odyssey | volcanic debris | Lava field biome. 8 to 12 lava rocks fall, one every 60 to 180 ticks | Ends when the last rock has fallen (under a minute) |
| LavaFlow | Odyssey | lava flow | Lava field biome. Lava spreads from 3 to 6 start points, then cools over 60,000 ticks. Trader caravans leave and neutral visitors stay away | Flow plus 1 day of cooling |
| DarkenedSkies | Odyssey | darkened skies | No sunlight, applied at once | (unverified) |
| BioluminescentSpores | Odyssey | bioluminescent spores | Glowforest biome. A light show like an aurora with more skygazing | 19,800 to 45,000 ticks (0.33 to 0.75 days) |
| WindyGameCondition | Odyssey | windy | Shifts which weathers occur | (unverified) |
| DroughtInitial | Odyssey | (not shown) | Grasslands biome. Hidden lead-in: no rain; a 240,000-tick (4-day) countdown to the full drought (unverified: hand-over) | 4 days |
| Drought | Odyssey | drought | Plants grow at 30% speed, no rain. Ends at once if it does rain | 360,000 to 600,000 ticks (6 to 10 days) |
| HeatVentHeat | Odyssey | heat vent emissions | Raises temperature by up to 15 C; tied to heat vents (unverified: trigger) | Source-driven |
| DeepFreeze | Odyssey | deep freeze | The cold-snap effect under another name, not a natural event (unverified: source) | Source-driven |
| GillRot | Odyssey | gill rot | Fish populations in the map's water shrink (offset -0.15 per day). Needs a water body with fish | 180,000 to 360,000 ticks (3 to 6 days) |

## Core incidents

### Major threats (category ThreatBig)

| defName | Letter (def) | What happens | What to do |
|---|---|---|---|
| RaidEnemy | "Raid: <faction>" or "Siege: <faction>" (ThreatBig) | An enemy faction attacks. The label's first word is the strategy; the text says how they arrive and what they intend. A leader's presence is mentioned | See combat-threats.md for arrival modes, sappers, breachers and sieges |
| Infestation | "Infestation" (ThreatBig) | Insect hives tunnel up at a spot the game picks (placement rules are in combat-threats.md). Hive count is the raid points (scaled by 0.7 falling to 0.45 at high points) divided by 220, at least one. At least 20 days apart, needs 400 threat points | See combat-threats.md. The letter's target is the tunnel they will come out of |
| DeepDrillInfestation | "Too deep: Infestation" (ThreatBig) | Insects (no hive) tunnel up beside an active deep drill. Size is 30 to 60% of threat points, kept between 200 and 1,000 | Pull the driller back, fight at a doorway. No hive means no reinforcements |
| ManhunterPack | "Manhunter pack" (ThreatBig) | A pack of one animal kind walks in from the edge, diseased with scaria and in the permanent manhunter state. They leave the map by themselves 60,000 to 120,000 ticks (1 to 2 days) after arriving | Stay behind closed doors and wait, or shoot from cover. See combat-threats.md for what manhunters will and will not attack |
| AnimalInsanityMass | "Mad <animals>" (ThreatBig; ThreatSmall when only one turned) | Wild animals of one kind already on the map turn manhunter (the ordinary kind, which ends by itself). How many depends on threat points | As above |
| DefoliatorShipPartCrash | "Defoliator ship" (ThreatSmall) | A mechanoid ship part lands away from the colony with dormant mechanoid defenders (0.9 of threat points, at least 300). The part kills plants around it over time (unverified: radius and rate). Defenders guard it within 28 cells and do not assault the colony. Needs 400 threat points; only one of each part at a time; rarer with Royalty | Attack when ready; what wakes the defenders was not read (unverified). Do not leave it for long if crops are in reach |
| PsychicEmanatorShipPartCrash | "Psychic ship" (ThreatSmall) | Same, but the part projects a psychic drone on the map that worsens over time ("Drone intensifies" letters) (unverified: timing) | Same; the mood cost grows, so do not wait long |
| Ambush | "Caravan ambushed" (ThreatBig) | A caravan is attacked by an enemy faction on a temporary map. They do not time out or flee | Fight or run to the map edge |
| ManhunterAmbush | "Caravan ambushed (manhunters)" (ThreatBig) | A caravan is attacked by manhunter animals (0.75 of threat points) | Same |

### Lesser threats and bad events

| defName | Category | Letter (def) | What happens | What to do |
|---|---|---|---|---|
| AnimalInsanitySingle | ThreatSmall | "Mad <animal>" (ThreatSmall) | One wild animal turns manhunter. It is limited to combat power 150 (40 during the first 7 days) | Shoot it or wait indoors; the state ends by itself |
| CaravanDemand | ThreatSmall | A dialog, not a letter | A hostile group stops a caravan and demands goods, animals or a person worth 5 to 20% of the caravan (300 to 3,500 market value). Options: give, or fight | Answer with `answer_dialog` |
| Alphabeavers | Misc | "Beavers!" (ThreatSmall) | 1 to 1.5 alphabeavers per colonist (1 to 10) walk in. Tundra and arid shrubland only. They eat trees (unverified) | Hunt them if wood matters |
| CropBlight | Misc | "Blight: <plants>" (NegativeEvent) | Blight starts on one crop and hits the same crop kind in the same room or field within 11 cells (radius scaled 0.6 to 2 by threat points): certain within 8 cells, falling to 30% at the edge. At most every 30 days | Cut blighted plants at once (`designate` cut); blight spreading to neighbours afterwards (unverified) |
| ShortCircuit | Misc | "Zzztt..." (NegativeEvent) | A conduit on a powered net faults. If any battery on that net holds more than 20 Wd, all its batteries are drained and the energy becomes an explosion; otherwise a fire starts beside the conduit. At most every 8 days | Fight the fire, repair. See power.md |
| Eclipse | Misc | "Eclipse" (NegativeEvent) | Starts the eclipse condition | See conditions |
| SolarFlare | Misc | "Solar flare" (NegativeEvent) | Starts the solar flare condition | See conditions |
| PsychicDrone | Misc | "Psychic drone: <level> (<gender>)" (NegativeEvent) | Starts the drone condition | See conditions |
| ToxicFallout | Misc | "Toxic fallout" (ThreatSmall) | Starts toxic fallout. Off when extreme weather incidents are disabled | See conditions |
| VolcanicWinter | Misc | "Volcanic winter" (ThreatSmall) | Starts volcanic winter. Off when extreme weather is disabled | See conditions |
| HeatWave | Misc | "Heat wave" (ThreatSmall) | Starts a heat wave | See conditions |
| ColdSnap | Misc | "Cold snap" (ThreatSmall) | Starts a cold snap | See conditions |
| Flashstorm | Misc | "Flashstorm" (ThreatSmall) | Starts a flashstorm; the letter's target is its centre. Off when extreme weather is disabled | See conditions |
| RansomDemand | Misc | "Ransom demand" (RansomDemand) | A faction offers a kidnapped colonist back for silver. Needs a powered comms console. 60,000 ticks (1 day) to answer | See feed-letters.md |

### Diseases

Category DiseaseHuman or DiseaseAnimal; letter def NegativeEvent.

| defName | Letter | Who |
|---|---|---|
| Disease_Flu, Disease_Plague, Disease_Malaria, Disease_SleepingSickness, Disease_FibrousMechanites, Disease_SensoryMechanites, Disease_MuscleParasites | "Disease: <name>" | 20 to 50% of free colonists and prisoners on the map or caravan, at least one |
| Disease_GutWorms | "Disease: Gut worms" | Same; affects the stomach, so a pawn without a natural stomach cannot get it |
| Disease_OrganDecay | "Organ decay: <pawn>" | One pawn; a heart, lung or kidney. The text gives the days until the organ fails |
| Disease_AnimalFlu, Disease_AnimalPlague | "Animal disease: <name>" | 30 to 70% of the colony's animals of one species, at least one |

- Each chosen pawn can still resist through existing immunity; the letter lists who was protected and by what.
- Pawns in cryptosleep or a biosculpter pod, dryads, and non-flesh pawns are never chosen. Babies are skipped when the "babies are healthy" difficulty option is on.
- What to do: bed rest and regular tending. Immunity races the disease's severity. See health.md. Organ decay ends in the organ failing; replacing the organ as the fix (unverified).

### Good and neutral events (category Misc)

| defName | Letter (def) | What happens | What to do |
|---|---|---|---|
| ResourcePodCrash | "Cargo pods" (PositiveEvent) | Pods of resources land at a random spot | Haul them in; unforbid if needed |
| PsychicSoothe | "Psychic soothe: <gender>" (PositiveEvent) | Starts the soothe condition | |
| Aurora | "Aurora" (PositiveEvent) | Starts an aurora. Fires at night only | |
| SelfTame | "<kind> self-tamed" (PositiveEvent) | A wild animal on the map joins the colony | Assign an area or pen; check it can be fed |
| FarmAnimalsWanderIn | "<animals> join" (PositiveEvent) | 2 to 10 farm animals (wildness under 0.35) walk in already tame, at least one male and one female | Pen and feed them, or slaughter |
| ThrumboPasses | "Rare thrumbos" (PositiveEvent) | 2 to 6 thrumbos wander near the middle of the map and leave after 90,000 to 150,000 ticks (1.5 to 2.5 days). Not during toxic fallout or acidic smog. At most every 13 days | Leave them alone unless the colony can take one |
| HerdMigration | "Animal migration: <kind>" (NeutralEvent) | A herd (3 to 5 or more, by body size) crosses the map and leaves. Cold and desert biomes only | A hunting chance |
| WildManWandersIn | "<kind> wanders in" (NeutralEvent) | A factionless wild person (or feral child) walks onto the map | Not hostile on arrival. Taming or capturing them (unverified) |
| AmbrosiaSprout | "Ambrosia sprout" (PositiveEvent) | 10 to 20 ambrosia bushes sprout in one spot. Forest, swamp and shrubland biomes | Harvest when ripe |
| MeteoriteImpact | "Meteorite: <rock>" (PositiveEvent for an ore, NeutralEvent otherwise) | A meteorite lands; the letter arrives on impact | Mine it |
| ShipChunkDrop | No letter: a neutral on-screen message | 1 to 4 ship chunks fall | Deconstruct for steel and components |
| WandererJoin | Join offer (AcceptJoiner) | A wanderer asks to join; a quest behind the letter | Accept or reject with `answer_letter` |
| RefugeePodCrash | "Transport pod crash" (def varies) | A stranger crash-lands; their state on landing was not read (unverified) | Rescue to treat and maybe keep, capture, or leave |
| StrangerInBlackJoin | "Man in black" (PositiveEvent) | A capable fighter arrives to help a colony in collapse. Fired by the game, not by chance (unverified: exact trigger) | |
| GameEndedWanderersJoin | "Wanderers join" (PositiveEvent) | New starting pawns arrive after a game over, when the player chose that option | |

### Traders, visitors, allies and quests

| defName | Category | Letter (def) | What happens |
|---|---|---|---|
| OrbitalTraderArrival | OrbitalVisitor | "<trader kind>" (PositiveEvent), only when the colony has a powered comms console; otherwise the ship arrives unannounced | A trade ship is in range. At most 5 at once. Trade through the comms console and orbital trade beacons. See research-trade-goodwill.md |
| TraderCaravanArrival | FactionArrival | "<trader kind> from <faction>" (PositiveEvent) | A caravan walks in and waits near the colony. Never from a hostile faction. Slavers come only from factions that accept slavery |
| VisitorGroup | FactionArrival | "Visitor" or "Visitors" (NeutralEvent) | Visitors stay a while. 75% of the time one of them carries trade goods. The text mentions a faction leader if present |
| TravelerGroup | FactionArrival | No letter: a neutral message | Travelers cross the map and leave |
| RaidFriendly | AllyAssistance | "Friendlies: <faction>" (PositiveEvent) | Allies arrive to fight. Only when an active hostile threat is on the map, only from allied factions |
| CaravanMeeting | Misc | A dialog | Another caravan is met on the road: trade, attack or move on |
| GiveQuest_Random | GiveQuest | "Quest available: <name>" (NewQuest) | A quest offer. Not before day 2 |
| GiveQuest_EndGame_ShipEscape | GiveQuest | "Journey offer" (NewQuest) | The ship-escape ending quest |

## Royalty incidents

| defName | Category | Letter (def) | What happens |
|---|---|---|---|
| MechCluster | ThreatBig | "Mechanoid cluster" (ThreatBig) | A fortified group of mechanoid buildings and dormant mechanoids drops in. Needs 400 threat points. See combat-threats.md |
| ProblemCauser | ThreatBig | Quest letter (NewQuest_ThreatBig, critical) | A quest: a hostile condition-causer building near the colony is making one of the Royalty conditions above (unverified: quest steps not read). Not before day 20, needs 4 colonists and 400 threat points, at most every 30 days. Destroy the building to end it |
| CaravanArrivalTributeCollector | FactionArrival | "Royal tribute collector" (PositiveEvent) | An Empire trader caravan of the tribute-collector kind; what it accepts for honor was not read (unverified) |
| AnimaTreeSpawn | Special | "Anima tree" (PositiveEvent) | A new anima tree grows. The letter is sent only if a colonist has a psylink and can use natural meditation focus |
| WandererJoinAbasia | Misc | "Transport pod crash: <name>" (AcceptJoiner) | A stranger with paralytic abasia asks to join; recovery rules are in health.md (unverified here) |
| Disease_Abasia | DiseaseHuman | "Disease: Paralytic abasia" (NegativeEvent) | Up to 25% of colonists. Needs 4 colonists and 300 threat points |
| Disease_BloodRot | DiseaseHuman | "Disease: Blood rot" (NegativeEvent) | Up to 20% of colonists. Needs 4 colonists and 700 threat points |
| GiveQuest_EndGame_RoyalAscent, GiveQuest_Intro_Wimp, GiveQuest_Intro_Deserter | GiveQuest | Quest letters (NewQuest) | Story quests, fired by the game |

## Ideology incidents

All have base chance 0: rituals, quests or the ideoligion fire them. The one-line quest summaries below come from the def names and labels, not from reading the quest scripts (unverified).

| defName | Category | Letter (def) | What happens |
|---|---|---|---|
| GiveQuest_Beggars | GiveQuest | Quest letter | Beggars arrive and ask for items; a charity test |
| GiveQuest_ReliquaryPilgrims | GiveQuest | Quest letter | Pilgrims ask to visit a relic |
| GiveQuest_WorkSite | GiveQuest | "Work site" (NewQuest) | An enemy work camp can be raided |
| GiveQuest_EndGame_ArchonexusVictory | GiveQuest | Quest letter | The archonexus ending quest |
| GauranlenPodSpawn | Special | "Gauranlen pod sprout" (PositiveEvent) | A Gauranlen pod appears; not on ice biomes |
| Infestation_Jelly | Special | "Insect jelly" (PositiveEvent) | 2 to 3 tunnels bring up insect jelly instead of insects (unverified: what triggers it) |
| WanderersSkylantern | Special | "Friendly visitors" (PositiveEvent) | Visitors arrive carrying gifts (unverified: what triggers it) |

## Biotech incidents

| defName | Category | Letter (def) | What happens |
|---|---|---|---|
| WastepackInfestation | Special | "Wastepack infestation" (ThreatBig) | Insect cocoons appear and hatch hostile insects; tied to toxic wastepacks (unverified: placement). Chance scales with a difficulty setting. At most every 15 days |
| NoxiousHaze | Misc | No letter from the incident | Starts acidic smog (see conditions). Fired by nearby world pollution, not before day 15, off when extreme weather is disabled |
| PoluxTreeSpawn | Special | "Polux tree sprout" (PositiveEvent) | A polux tree sprouts, on polluted ground when there is any |
| RefugeePodCrash_Baby | Misc | "Transport pod crash" | As the Core pod crash, with a baby |
| GiveQuest_AncientComplex_Mechanitor | GiveQuest | Quest letter | A mechanitor complex site quest |

The boss-group letter (Bossgroup def, critical) comes from a quest the player starts by calling the boss, not from an incident def.

## Odyssey incidents

| defName | Category | Letter (def) | What happens | What to do |
|---|---|---|---|---|
| OrbitalDebris | Misc | "Orbital debris" (ThreatBig) | After a 3 to 12 second delay, 12 to 16 pieces of debris strike the map over about 5 seconds | Move pawns off open ground at once; whether a roof stops debris was not read (unverified) |
| SeasonalFlooding | Misc | "Seasonal flooding" (ThreatSmall) | On a river map in spring (or permanent summer) and above -7 C, the river floods its banks and stays up for 240,000 to 360,000 ticks (4 to 6 days). At most every 40 days. Messages mark freezing and subsiding | Move items and pawns off the banks |
| LavaEmergence | Misc | "Lava emergence" (ThreatSmall) | Lava field biome. Lava wells up at 2 to 4 points into a pool of 450 to 600 cells, then starts cooling after 300,000 to 360,000 ticks (5 to 6 days) | Keep clear; lava burns and blocks paths |
| LavaFlow | Misc | "Lava flow" (ThreatSmall, sent by the condition) | Lava field biome. Starts the lava flow condition. At most every 12 days | Same |
| VolcanicAsh | Misc | "Volcanic ash" (ThreatSmall) | Lava field biome. Starts volcanic ash. Not before day 15, at most every 30 days | Keep pawns roofed |
| VolcanicDebris | Misc | "Volcanic debris" (ThreatSmall) | Lava field biome. Starts the debris shower | Take cover |
| DroughtInitial | Misc | None (hidden) | Grasslands biome. Starts the hidden lead-in to a drought | |
| Drought | Misc | "drought" (ThreatSmall) | Starts a drought | Expect a poor harvest: plants at 30% speed |
| GillRot | Misc | "gill rot" (ThreatSmall) | Starts gill rot. Not before day 45, at most every 45 days | Fish less until it passes |
| BoomshroomSprout | Misc | "Boomshroom sprout" (PositiveEvent) | Glowforest biome. 6 to 10 boomshrooms sprout; they explode when damaged (unverified) | |
| BioluminescentSpores | Misc | "Bioluminescent spores" (PositiveEvent) | Glowforest biome. Starts the spores condition | |
| GiveQuest_MechanoidSignal | GiveQuest | Quest letter | The mechhive storyline quest | |

## Anomaly incidents

Each needs the stated minimum anomaly threat level; how that level is raised (monolith activation) was not read (unverified). Entity behaviour and responses are in anomaly.md; this table says only what arrives.

### Attacks

| defName | Min level | Category | Letter (def) | What arrives |
|---|---|---|---|---|
| ShamblerSwarm | 0 | ThreatBig | "Shamblers approach" or "Shambler approaches" (ThreatBig) | A crowd of shamblers that wanders across the map. Each collapses by itself after 150,000 to 210,000 ticks (2.5 to 3.5 days) |
| ShamblerSwarmAnimals | 1 | ThreatBig | "<animal> shamblers" (ThreatBig) | The same with dead animals; rarely a chimera among them |
| SmallShamblerSwarm | 0 | ThreatSmall | "Shamblers approach" (ThreatSmall) | 2 to 4 shamblers that last 25,000 to 45,000 ticks (10 to 18 hours) |
| ShamblerAssault | 0 | ThreatBig | "Shambler assault" (ThreatBig) | Shamblers that attack the colony directly; they last only 10,000 to 25,000 ticks (4 to 10 hours). Not before day 20, at most every 10 days |
| PsychicRitualSiege | 0 | ThreatBig | "Raid: Horax cultists" (ThreatBig) | Cultists camp and perform a hostile psychic ritual, which they may repeat. Kill or interrupt the ritual |
| HateChanters | 1 | ThreatBig | Hate chanters letter (ThreatBig) | Cultists walk in and chant, starting the hate-chant drone. At most every 10 days |
| SightstealerSwarm | 1 | ThreatBig | "Distant shriek" (ThreatBig) | Invisible sightstealers approach from several directions (half of threat points) |
| SightstealerArrival | 1 | ThreatBig | None at first (a hidden quest) | Sightstealers arrive unannounced |
| FleshbeastAttack | 1 | ThreatBig | "fleshbeast attack" (ThreatBig) | Pit burrows open outdoors and fleshbeasts climb out after a few seconds (0.6 of threat points, up to 500 per burrow). Not before day 15 |
| GorehulkAssault | 1 | ThreatBig | "Gorehulk assault" (ThreatBig) | Gorehulks walk in from the edge. Not before day 15 |
| DevourerAssault | 1 | ThreatBig | "Devourer attack" (ThreatBig) | Devourers walk in. Needs 350 threat points |
| DevourerWaterAssault | 1 | ThreatBig | "Devourer attack" (ThreatBig) | Devourers emerge from water (0.7 of points). Needs 500 threat points |
| ChimeraAssault | 1 | ThreatBig | Chimera letter (ThreatSmall, so feed severity is high, not critical) | Chimeras walk in from the edge. Needs 300 threat points |
| GhoulAttack | 1 | ThreatSmall | "Ghoul attacking" (ThreatSmall) | One hostile ghoul. Not before day 15 |
| Revenant | 1 | ThreatBig | None (hidden) | A revenant enters at the map edge with no announcement (behaviour in anomaly.md). Needs 5 colonists, not before day 30, at most every 90 days |
| FrenziedAnimals | 1 | ThreatBig | "Frenzied animals" (ThreatBig) | A manhunter pack under another label; fired by a ritual, not by chance |
| Nociosphere | 2 | ThreatBig | "Nociosphere" (ThreatBig) | A nociosphere appears just outside the colony. Not before day 45. One per map |
| PitGate | 2 | ThreatBig | "Pit gate opening" (ThreatBig) | A pit gate opens (what comes out of it is in anomaly.md). Needs 500 threat points, one at a time |
| FleshmassHeart | 2 | ThreatBig | "Something from below" (ThreatBig) | A fleshmass heart surfaces at least 20 cells from colony buildings, preferring far away. Not before day 60 |
| BloodRain | 2 | ThreatBig | "Blood rain" (ThreatBig) | Starts the blood rain condition. Not before day 14 |
| DeathPall | 1 | ThreatBig | "Death pall" (ThreatBig) | Starts the death pall. Not before day 15. Off when extreme weather is disabled |
| UnnaturalDarkness | 2 | ThreatBig | Quest letters ("Darkness soon" and later) | The darkness quest. Not before day 45, at most every 75 days |

### Obelisks, joiners and oddities

What each obelisk, joiner and tree does is summarised from def names and letter labels (unverified); anomaly.md is the place for behaviour.

| defName | Min level | Category | Letter (def) | What arrives |
|---|---|---|---|---|
| WarpedObelisk_Mutator | 1 | ThreatBig | "Twisted obelisk" (NeutralEvent, on impact) | An obelisk that mutates flesh when triggered. Not before day 50; more obelisks make another less likely |
| WarpedObelisk_Duplicator | 1 | ThreatBig | "Corrupted obelisk" (NeutralEvent) | An obelisk that duplicates a person, sometimes hostile |
| WarpedObelisk_Abductor | 1 | ThreatBig | "Warped obelisk" (NeutralEvent) | An obelisk that abducts colonists into a labyrinth |
| MetalhorrorImplantation | 1 | Misc | None | A colonist or prisoner is silently infected with a metalhorror through some recent contact. Needs 4 colonists and 300 threat points, not before day 30 |
| CreepJoinerJoin | 0 | Misc | Join offer (AcceptCreepJoiner) | A strange joiner with a hidden benefit and a hidden downside. Not before day 10, at most every 60 days |
| CreepJoinerJoin_Metalhorror | 2 | Misc | Same | A creep joiner carrying a metalhorror |
| MysteriousCargoUnnaturalCorpse, MysteriousCargoCube, MysteriousCargoRevenantSpine | 1 | Misc | Quest letters | A quest delivers a strange object. At most every 240 days each |
| UnnaturalCorpseArrival | 2 | Misc | Unnatural corpse letter (ThreatSmall) | A copy of a colonist's corpse appears outside the colony |
| GoldenCubeArrival | 2 | Misc | Golden cube letter (ThreatSmall, on impact) | A golden cube lands and one colonist becomes obsessed with it |
| RevenantEmergence | none | Misc | "Revenant spine humming" (NegativeEvent) | A stored revenant spine will turn back into a revenant in 7,500 to 12,500 ticks (3 to 5 hours). Destroy or use the spine first |
| GiveQuest_DistressCall | 0 | GiveQuest | "Distress signal" (NewQuest) | A site quest. Not before day 15 |
| HarbingerTreeSpawn, HarbingerTreeProvoked | none | Special / Misc | "Harbinger tree sprout" (NeutralEvent) | Harbinger trees sprout (up to 2) |
| MonolithMigration | none | Special | "Strange signal" (NeutralEvent) | A quest that brings the void monolith to a new map |
| VoidCuriosity | none | Special | "Void curiosity" (NeutralEvent) | One colonist gains a thought urging study of the void; only before the first void provocation |
| RefugeePodCrash_Ghoul | none | Misc | Quest letter | A pod crash carrying a ghoul |

Shard drops: in most Anomaly attacks one attacker may carry a shard that drops when it dies; the chance depends on threat points.

## Incidents that write no letter

An agent watching only letters will miss these. Watch messages or the map instead.

| Incident | What you see |
|---|---|
| ShipChunkDrop | A neutral on-screen message |
| TravelerGroup | A neutral on-screen message |
| OrbitalTraderArrival without a powered comms console | Nothing |
| NoxiousHaze | The condition in `get_environment` |
| Revenant, SightstealerArrival, MetalhorrorImplantation | Nothing until the entity acts |
| DroughtInitial | Nothing; the drought letter follows 4 days later |
| CaravanDemand, CaravanMeeting | A dialog for `answer_dialog` |

## What was left out

- Storyteller scheduling (how threat points are computed, how often each category is drawn, population and wealth scaling) is not covered.
- Quest scripts: incidents that only hand out a quest are listed with their letter, not with the quest's steps. Read the quest with `list_quests`.
- Raid composition, arrival modes, sieges, breachers, mech cluster layout and infestation spawning rules are in combat-threats.md; entity behaviour is in anomaly.md; disease progression is in health.md.
- Weather defs (rain, fog, snow and the like) are not incidents and are not listed here.
