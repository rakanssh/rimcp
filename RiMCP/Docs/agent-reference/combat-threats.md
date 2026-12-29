# Combat and threats

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 second at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

Related files: the letters and incidents that announce these threats are in feed-incidents.md; mental states (including a short entry for `Manhunter`) are in mental-states.md; wounds, downing and bleeding are in health.md; Anomaly entities are in `anomaly.md`. See the index.

Contents: [Manhunters](#manhunter-animals) - [Predators](#predators-hunting-colonists-and-pets) - [Raid points](#how-big-a-threat-is) - [Raid strategies](#raid-strategies) - [Arrival modes](#arrival-modes) - [When raiders leave](#when-raiders-leave) - [Sieges](#sieges) - [Mech clusters](#mech-clusters-royalty) - [Ship parts](#crashed-ship-parts-core) - [Infestations](#infestations) - [Mechanoids](#mechanoid-kinds) - [Turrets and traps](#turrets-and-traps) - [Shooting](#shooting) - [Friendly fire](#friendly-fire) - [Melee and armor](#melee-and-armor) - [Fleeing](#fleeing-and-the-threat-response-setting) - [Fire](#fire) - [Downed enemies](#downed-enemies) - [DLC notes](#dlc-specific-threats)

## Manhunter animals

Core. Mental states `Manhunter` (ordinary) and `ManhunterPermanent`.

| Question | Rule |
|---|---|
| Who it attacks | Every humanlike, whatever the faction (colonists, visitors, raiders, prisoners), and mechanoids. With Anomaly, entities too. Wild animals and tame animals of any faction are not attacked. Player roaming (pen) animals are never targets. |
| Downed pawns | Ignored. A downed pawn is not a valid threat for the manhunter's target search, so the animal walks past it. A downed pawn that can attack while crawling is the exception. |
| Target kind | Only pawns with at least tool-user intelligence (humanlikes, mechanoids) are picked as pawn targets. If none is reachable it goes for a turret within 70 cells that it can see and reach. |
| Doors | It never opens doors and does not attack a door to get at someone who was indoors from the start: if the only path to its target passes a closed door, it walks to the last cell before that door and loiters within a few regions of it. Exception: if it was already chasing a target in the open and loses the path (the target shut a door behind them), it may hit the blocking door or wall when that is within 6 cells, for 2 to 5 blows over about 2,000 to 4,000 ticks. A pawn who goes indoors before being chased is safe behind any closed door. |
| Fences | A fence-blocked animal can attack through or break fences when it has a target. |
| Each attack | One melee hit per job, chasing for 420 to 900 ticks before picking again. |
| Hunger | A starving manhunter stops to eat. |
| How the ordinary state ends | After at least 500 ticks it ends at random, on average after 1 day (60,000 ticks). It also ends when the animal is downed. A message of the "situation resolved" type appears. |
| The permanent state | Does not end with time, sleep, downing or exhaustion. The animal must be killed or leave the map. |
| Arrest, capture | Not applicable to animals. Kill it, wait it out indoors, or let turrets handle it. |

Where each kind comes from:

| Source | State | Notes |
|---|---|---|
| Manhunter pack incident (letter of def `ThreatBig`) | `ManhunterPermanent`, and each animal carries the `Scaria` hediff | 2 to 100 animals of one species, count = raid points / the species' combat power. They walk in from one map edge. Each animal gets its own leave time, 60,000 to 120,000 ticks (1 to 2 days) after arrival; after that it heads for the map edge. Staying indoors with doors shut for two days ends the event without a fight. With Anomaly the same worker also runs the "frenzied animals" variant. |
| Hunting or harming a wild animal (revenge) | `Manhunter`, or permanent if the animal has `Scaria` | See the chance table below. Herd animals can turn as a group (unverified for group size). |
| Failed taming attempt | `Manhunter` | Chance is the species' tame-fail value, not scaled by difficulty. |
| Mass or single animal insanity (psychic pulse, psychic ship part) | `Manhunter` (unverified which variant the pulse uses) | See feed-incidents.md. |

Revenge chance when a pawn damages a wild animal: species value x difficulty factor (`manhunterChanceOnDamageFactor`), plus 50 percentage points if the animal has `Scaria`. When the attacker is known the result is further multiplied by a distance factor (x3 at 1 cell, falling in a straight line to x1 at 30 cells or more), by (1 - the attacker's Hunting Stealth stat), and by an ideoligion role factor where a role grants one. Damage from an Anomaly entity never triggers it. Result is clamped to 0-100%.

Species values (Core; anything not listed is 0 for both and safe to hunt or tame):

| Species | On damage | On failed tame |
|---|---|---|
| Thrumbo, warg, wolves (timber, arctic), ostrich, emu, cassowary | 100% | warg 40%, wolves 30%, ostrich 10%, emu 100%, cassowary 10% |
| Bears (grizzly, polar), megasloth, rhinoceros, big cats (cougar, panther) | 50% | 30% |
| Lynx | 50% | 20% |
| Cobra, alphabeaver | 50% | 10% |
| Elephant, insects (megascarab, spelopede, megaspider) | 50% | 0 |
| Boomalope | 10% | 10% |
| Muffalo, bison, caribou, goose | 10% | 0 |

For any other species (including DLC animals) read the race def with `get_def`: the fields are `manhunterOnDamageChance` and `manhunterOnTameFailChance`. The Wildlife tab shows the same two numbers.

How to respond to a pack: draft nobody outside; get everyone indoors and keep doors closed (forbidding doors stops colonists walking out); animals will crowd outside doors, where turrets or shooters firing through an opened door and closing it again can thin them; animals with `Scaria` often rot at death and then give no meat or leather (unverified rate).

## Predators hunting colonists and pets

Core. A hungry wild predator picks live prey. A pawn is acceptable prey only if all of these hold:

- The prey species can be prey at all and is flesh (no mechanoids).
- Humanlikes are prey only when the difficulty setting "predators hunt humanlikes" is on.
- The prey's body size is no larger than the predator species' `maxPreyBodySize` (examples: cat 0.25, cobra 0.35, foxes 0.8, big cats 1.0, wolves and warg 2.3, bears 3; a baseline adult human is body size 1.0).
- If the prey is standing: its combat power is at most twice the predator's, and (combat power x health fraction x body size) of the prey is lower than the same product for the predator. A downed prey skips both tests, so downed colonists and pets outdoors are easy food for any predator big enough.
- A predator with a faction does not hunt pawns it is not hostile to; tame predators never hunt the colony's own pawns. Herd predators do not hunt their own species.
- Invisible or hidden pawns are not prey; with Anomaly, non-bleeding mutants (shamblers) are not prey.

Prey selection prefers weak, small, close and downed targets (a downed pawn counts as at most 20% health for scoring). The hunt is an ordinary attack job, not a mental state: killing or downing the predator, or getting the prey behind a door, ends it. Wounded and child pawns are at the most risk; keep downed pawns from lying outside.

## How big a threat is

Core. Most threats (raids, manhunter packs, infestations, mech clusters) are sized by "threat points":

1. Wealth part: a curve on storyteller wealth. 0 points up to 14,000 wealth, 2,400 at 400,000, 3,600 at 700,000, 4,200 at 1,000,000 (straight lines between). Storyteller wealth counts items and pawns in full and buildings at half.
2. Pawn part, summed per player pawn: each free colonist adds 15 points at wealth up to 10,000, rising to 140 at 400,000 and 200 at 1,000,000. Each standing, release-trainable tame animal adds 8% of its combat power. Colony mechs and subhuman pawns (ghouls) add their combat power times a wealth-dependent factor. Quest lodgers add nothing.
3. Per-pawn modifiers: 65% of the pawn's share scales with its health fraction; pawns in cryptosleep count 30%; slaves 75%; with Biotech, children count by an age curve.
4. Sum x a random factor for the target (caravans and gravship landings 0.7 to 0.9) x adaptation factor (rises when the colony has not been hurt for a long time, falls after losses; blended by the difficulty's adaptation setting) x difficulty threat scale x the storyteller's days-passed factor.
5. Clamped to a minimum of 35 and a maximum of 10,000.

Practical meaning: wealth and colonist count drive raid size; a colony that just lost people or took heavy damage gets smaller raids for a while; hoarded wealth with few defenders is the dangerous combination. `list_threats` and `get_colony_status` report what is on the map now, not future points.

## Raid strategies

Core unless noted. The arrival letter names the strategy in words; the def names below are what `get_def` and quest data use.

| Strategy def | What the raiders do | Arrival modes it can use |
|---|---|---|
| `ImmediateAttack` | Walk or drop in and attack at once. Humanlike raiders attack colonists, turrets and buildings, set fires, and may kidnap or steal (below). | EdgeWalkIn, EdgeDrop, CenterDrop, RandomDrop, EdgeWalkInGroups, EdgeDropGroups |
| `ImmediateAttackSmart` | Same, but pathing avoids turret fields of fire and they notice some traps. | Same as above |
| `StageThenAttack` | Gather at a staging spot near the edge, wait 5,000 to 15,000 ticks (2 to 6 hours), then assault. They attack early if 30% of them are lost while waiting. Attacking them first is allowed and often good. | EdgeWalkIn, EdgeDrop, and the two Groups modes |
| `ImmediateAttackSappers` | At least 2 raiders. One or more sappers (best miners, or carriers of digging gear) dig and blast a straight route through walls and rock toward the colony; the rest escort them at 15 to 19 cells (ranged) or 23 to 26 cells (melee). When no sapper can still fight, the group switches to a normal assault. | EdgeWalkIn, EdgeDrop, and the two Groups modes |
| `ImmediateAttackBreaching`, `ImmediateAttackBreachingSmart` | Breachers choose their own path into the base and destroy whatever blocks it (walls, doors), using breach weapons from range when they have them; the others escort. The smart variant also avoids turret fire and some traps. Mechanoid breach raids use the termite. | EdgeWalkIn only |
| `Siege` | At least 4 raiders. See [Sieges](#sieges). Mechanoids never use this; their equivalent is the mech cluster. | EdgeWalkIn, EdgeDrop |
| `ImmediateAttackFriendly` | Allied reinforcements: arrive and fight the colony's enemies. | As `ImmediateAttack` |
| `EmergeFromWater` | Attackers rise out of water cells on the map and attack at once. | EmergeFromWater |
| `PsychicRitualSiege` (Anomaly) | Cultists walk in and perform a psychic ritual on the map; see `anomaly.md`. | EdgeWalkIn |
| `ShamblerAssault` (Anomaly) | Shamblers enter in several groups around the map edge; see `anomaly.md`. | EdgeWalkInDistributedGroups |

Rules common to assaults:

- A raider that cannot reach any target because of walls will attack doors and walls in the way. A fully walled base is not ignored; it is dug into slowly.
- Wild animals, manhunters and insects do not open doors. Humanlike raiders and mechanoids do not open the colony's doors either; they break them.
- Mechanoid raids use the same strategies (except siege) and never flee, kidnap or steal.

## Arrival modes

Core unless noted.

| Mode def | Meaning | Limits |
|---|---|---|
| `EdgeWalkIn` | One group walks in from one map edge. The usual mode for small raids. | Any tech level |
| `EdgeWalkInGroups` | Several groups walk in from different edges at once. | Needs at least about 100 points; any tech level |
| `EdgeDrop` | Drop pods land near one map edge. | Industrial tech or higher |
| `EdgeDropGroups` | Drop pods land near several edges. | Industrial or higher |
| `CenterDrop` | Drop pods land in the middle of the colony, through thin roofs. Not chosen below about 300 points and common from 1,000. | Industrial or higher |
| `RandomDrop` | Pods scatter across the whole map. | Industrial or higher |
| `MechClusterDrop` | Used by mech clusters. | Royalty |
| `EmergeFromWater` | Out of water terrain on the map. | |
| `EdgeWalkInDistributed`, `EdgeWalkInDistributedGroups`, `EdgeWalkInHateChanters`, `EdgeWalkInDarkness` | Anomaly variants for shamblers, hate chanters and darkness creatures. | Anomaly |

Drop pods cannot land under overhead mountain; thin and constructed roofs are punched through (unverified for the exact roof rule).

## When raiders leave

Core. For humanlike factions:

| Cause | Rule | What the feed shows |
|---|---|---|
| Losses | When the number of raiders killed or downed by violence reaches a per-raid fraction of all raiders that ever belonged to the group, the rest panic and flee to the map edge (mental state `PanicFlee`). The fraction is rolled once per raid between 40% and 70% (the default for every stock faction). | A message that the fighters are fleeing |
| Time | An assault that has not ended gives up after 26,000 to 38,000 ticks (about 10 to 15 hours); sapper and breach raids after 33,000 to 38,000. Counted from the start of the assault phase. | A message that they have given up and are leaving |
| Satisfied | When damage done to the colony since the assault began exceeds 25% to 35% of the colony's total building health (and at least 900 damage), they leave. | A message that they are satisfied and leaving |
| Kidnap | Checked every 120 ticks: if no raider in the group has been harmed for 300 ticks and a raider who is up, sane and not in dangerous combat has a suitable victim (a downed colonist) within 8 cells, the group switches to kidnapping: the carrier takes the victim off the map and the others leave with it. | A message that they are kidnapping |
| Steal | Same timing: if the market value of loose items near the raiders passes a threshold for the group, they grab items worth 320 or more each and leave. | A message that they are stealing |
| Peace | The faction stops being hostile. | A message that they are leaving |

Never flee from losses: mechanoids, insects, the ancients factions, and with Anomaly the entity faction and the Horax cult. Quest raids can also be flagged to never flee. Fleeing raiders still fight back if cornered and can be shot or captured on the way out; a kidnapper who is downed drops the victim.

Mechanoid assaults only leave when the game is ending or the faction turns non-hostile.

## Sieges

Core. Humanlike factions with industrial tech.

1. The group arrives (walk-in or edge drop) and travels to a siege spot away from the base; if it has not arrived in 5,000 ticks the siege starts where it is.
2. Supplies arrive by drop pod: building materials, 5 shells per mortar, and 1 to 3 packaged survival meals per raider. 25% to 40% of the raiders act as builders; the rest guard.
3. They build mortars and sandbags from blueprints. A builder needs enough Construction skill for a mortar.
4. Mortars fire on colony buildings and pawns. The mortar's minimum range is 29.9 cells and its range covers the whole map; each shot needs about 4 seconds of aiming and the gun then cools down for 28 seconds, so one mortar fires roughly every half minute of game time at 1x. Shots scatter widely.
5. Resupply by drop pod: 6 more shells when a mortar's stock falls below 4, and 12 more meals when meals fall below 5.

The siege turns into a normal assault on the colony when any of these happens:

- no builder is left, or no mortar, frame or blueprint is left (for example all mortars destroyed);
- the group is harmed: each time a sieger takes damage there is a chance (8% per harm event) of triggering the assault;
- 30% of the group has been lost;
- 1.5 to 3 days have passed.

A "siegers are assaulting" message of the big-threat type is shown then. The usual loss-based flee rule (40% to 70%) still applies during and after.

Responses: snipe or mortar the camp (their shells explode when hit), raid it before the mortars are built, or wait under roofs away from the target area. Overhead mountain stops mortar shells; constructed roofs do not (unverified for 1.7 roof rule). A high-shield from a defeated mech cluster or a psychic/shield item blocks shells in its radius.

## Mech clusters (Royalty)

A mech cluster is a pre-built mechanoid base that drops onto the map, usually dormant, and stays until destroyed. It is not a raid: nothing attacks until it wakes.

Wake triggers (any one wakes the whole cluster):

- A cluster building or a dormant mech takes damage.
- A player building is finished within 3 cells of a dormant part.
- A proximity activator senses a colonist-type pawn within 12.9 cells. It arms 1,200 ticks (20 seconds) after landing.
- A count-down activator reaches zero. Its timer is rolled when the cluster lands: anywhere from 600 ticks to 20 days, most often short, and it is shown on the building.
- Some clusters land already awake (the letter says so).

Parts and what they do:

| Building def | Label | Function | Hit points |
|---|---|---|---|
| `ActivatorCountdown` | count-down activator | Wakes the cluster when its timer ends. Destroying it removes that trigger. | 100 |
| `ActivatorProximity` | proximity activator | Wakes the cluster when a pawn comes within 12.9 cells. Destroying it wakes the cluster by damage, so it is not a way to disarm (damage to any part wakes all). | 100 |
| `MechCapsule` | mech capsule | Holds mechs that step out on waking (about 410 points of scythers, lancers, pikemen or centipedes each). | 180 |
| `MechAssembler` | mech birther | After waking, builds a new mech about once a day. | 260 |
| `MechDropBeacon` | mech drop beacon | On waking, calls mechs that drop 10 to 30 cells away. | 100 |
| `ShieldGeneratorBullets` | mech low-shield | Blocks bullets and other direct shots crossing its 20-cell radius from outside. Pawns can walk in and shoot from inside. EMP disables it for 1,080 ticks. | 200 |
| `ShieldGeneratorMortar` | mech high-shield | Blocks mortar shells and other overhead projectiles in a 25-cell radius. EMP disables it for 1,080 ticks. | 200 |
| Mech turrets | | Several kinds fire once the cluster is awake; mortar-type ones shell the colony from across the map (unverified: exact turret list). | varies |
| `UnstablePowerCell` | unstable power cell | Explodes (radius 9.9) when damaged; can be captured for power after the cluster is beaten. | 200 |
| Condition causers: `SunBlocker`, `SmokeSpewer`, `ToxicSpewer`, `WeatherController`, `ClimateAdjuster`, `PsychicDroner`, `Defoliator` and others | | Each imposes a map condition (darkness, smoke, toxic fallout, forced weather, temperature shift, psychic drone, plant death) for as long as it stands, which pushes the player to attack. Sun blocker, smoke, weather and climate machines reach 10 world tiles; the toxic spewer 3. | 1,500 for the large ones, defoliator 400 |
| Walls and barricades | | Cover for the mechs. | |

Defeating one:

- While it is dormant nothing shoots. Use the time: build cover and traps near (not within 3 cells of) the cluster, position everyone, then open with the strongest hit available. Finishing a building within 3 cells wakes it.
- Low-shield: shots from outside the bubble are absorbed, so fight from inside it, use melee, or EMP it first. High-shield: mortars are useless until it is down or disabled by EMP.
- EMP stuns mechanoids and turrets as well as shields.
- Mechs in a cluster defend it and normally stay near it; a cluster with auto-mortars or a condition causer cannot be ignored for long.
- The cluster is over when all its mechs and threatening buildings are destroyed.

## Crashed ship parts (Core)

Two kinds arrive by incident, each defended by mechanoids worth 90% of the incident's points (minimum 300 points for the incident to fire). The mechs arrive asleep and defend a 28-cell radius around the part; they wake when the part or a mech is damaged or approached (unverified: exact approach rule). They do not go on to assault the colony.

| Part def | Effect while it stands | Response |
|---|---|---|
| `PsychicDronerShipPart` | A psychic drone on the whole map (mood penalty for one gender), starting at a moderate level and stepping up one level every 150,000 ticks (2.5 days). Also sends pulses that drive nearby animals manhunter. | Destroy it before the drone reaches higher levels. Psychically deaf pawns are unaffected. |
| `DefoliatorShipPart` | Kills plants in a radius that grows by the day (crops and trees). With Biotech it also pollutes over time. | Destroy it before the radius reaches fields. |

Either part explodes or simply breaks when destroyed (unverified which); expect mechs to engage as soon as the first shot lands.

## Infestations

Core. Insect hives (`Hive`) and their insects (megascarab, spelopede, megaspider; faction "insects").

Where an ordinary infestation can appear. All must be true for a cell to qualify:

- Under overhead mountain (thick rock roof). Constructed and thin rock roofs never qualify.
- Within 30 cells of a colony building, walkable, not fogged, nothing blocking, and in an enclosed open area of at least 2 cells.
- Temperature of the cell at least -17 C. The score rises from zero at -17 C to full at -7 C and above, so a mountain room kept below -17 C cannot be chosen.
- Enough surrounding rock and thick roof ("mountainousness").
- The incident does not fire at all when the map already has 30 hives.

What makes a qualifying cell more likely: distance from any unroofed cell (deep rooms score far higher), darkness (a fully lit cell scores 18% of a dark one), and warmth. Hive count is the incident's points / 220, at least 1. The hives tunnel up over a short delay shown by a rising-dust effect; the alert class `Alert_InfestationDelay` shows a countdown for quest- or signal-triggered infestations.

Hive behaviour:

| Aspect | Rule |
|---|---|
| Insects per hive | Starts with about 200 points of insects and spawns more over time up to 500 points per hive. |
| Reproduction | Each awake hive tries to create a new hive every 2 to 3 days, within 10 cells and preferably at least 3.5 cells away. The rate falls as more hives stand nearby. |
| Products | 20 insect jelly every 26,000 to 30,000 ticks (forbidden when spawned); glow pods now and then. |
| Hit points | 130. |
| Insect behaviour | They defend the hive area (join the hive's group within 10 cells), attack anything hostile that comes near, and will attack a door when a target they were chasing gets behind one. They also mine out rock near the hives (unverified). They do not leave to assault a distant colony, but an infestation inside the base is in contact from the start. |
| Dormant hives | Hives placed by map generation (ancient dangers, caves, quests) start dormant and do not reproduce; they wake when no longer fogged or when disturbed. |

Responses: fight at a doorway with melee blockers and shooters behind; fire and heat work well in closed rooms (insects flee burning rooms slowly); avoid letting hives multiply for days. Prevention is by design: no overhead-mountain rooms near the base, or keep such rooms lit, or below -17 C.

Other infestation sources:

| Source | Rule |
|---|---|
| Deep drill (`IncidentWorker_DeepDrillInfestation`) | An operating deep drill can trigger insects tunnelling up next to it, sized at 30% to 60% of threat points, clamped to 200 to 1,000 points. A drill cannot cause another for 7 days, and drills within 10 cells of a recent emergence are also blocked. No hives: insects only (unverified whether hives ever come). |
| Wastepack infestation (Biotech) | Dumped or dissolving toxic wastepacks can spawn insect cocoons near the waste; cocoons hold dormant insects that wake when disturbed or after a time. Keep waste away from the base or frozen. |
| Quest and ancient complex threats | Scripted infestations, announced by letter or the delay alert. |

## Mechanoid kinds

Hostile mechanoids never flee as a group and are stunned by EMP. All of them die when downed (100% death on down for non-colony mechanoids). "CP" is combat power, the cost of one unit in raid points.

Core:

| Kind def | Label | CP | Weapon and range (cells) | Behaviour |
|---|---|---|---|---|
| `Mech_Scyther` | scyther | 150 | Melee blades | Fast; charges shooters. Block it with melee pawns at a door. |
| `Mech_Pikeman` | pikeman | 110 | Needle gun, 44.9 | Long-range single shots, weak up close. |
| `Mech_Lancer` | lancer | 190 | Charge lance, 32.9 | Accurate, high-damage single shots at medium range. |
| `Mech_CentipedeBlaster` | centipede blaster | 400 | Heavy charge blaster, 26.9 | Slow, heavily armored, burst fire. |
| `Mech_CentipedeGunner` | centipede gunner | 400 | Minigun | Slow, heavily armored, long bursts with wide spread (high friendly-fire and suppression risk). |
| `Mech_CentipedeBurner` | centipede burner | 400 | Inferno cannon, 26.9 | Slow, heavily armored, incendiary blasts that set pawns and rooms on fire. |
| `Mech_Termite_Breach` | termite | 110 | Thump cannon, 24.9 | Breach raids only: demolishes walls from range. |

Biotech (also as player-controlled mechs; hostile versions appear in raids, clusters and boss fights):

| Kind def | Label | CP | Weapon and range | Behaviour |
|---|---|---|---|---|
| `Mech_Militor` | militor | 45 | Mini-shotgun, 12.9 | Cheap short-range swarm unit. |
| `Mech_WarUrchin` | war urchin | unverified | Spiner, 6.9 | Small, short range; produced in numbers by the war queen. |
| `Mech_Scorcher` | scorcher | 75 | Mini-flameblaster, 4.9 | Runs in and sets things on fire. |
| `Mech_Legionary` | legionary | 150 | Needle launcher, 24.9 | Carries a projectile-blocking shield bubble for itself and neighbours. |
| `Mech_Tesseron` | tesseron | 150 | Beam graser | Sweeping beam that ignites targets. |
| `Mech_Tunneler` | tunneler | 250 | Melee | Heavy, personal shield, mining tool; pops smoke. |
| `Mech_Centurion` | centurion | 250 | Charge blaster turret, 44.9 | Super-heavy with a large projectile-blocking shield bubble. |
| `Mech_Diabolus` | diabolus | 500 | Hellsphere cannon, charge blaster turret, fire burst | Boss. The cannon charges slowly with a visible targeting beam, then destroys everything in its blast circle: move out of the marked area. |
| `Mech_Warqueen` | war queen | 600 | Charge blaster turret | Boss. Keeps deploying war urchins. |
| `Mech_Apocriton` | apocriton | 600 | Toxic needle gun, 44.9 | Boss. Jumps long distances and resurrects recently killed mechs; kill it first or destroy mech corpses. |
| `Mech_Lifter`, `Mech_Constructoid`, `Mech_Fabricor`, `Mech_Agrihand`, `Mech_Cleansweeper`, `Mech_Paramedic` | work mechs | | none or weak melee | Labour mechs; not a combat threat. |

Odyssey adds `Mech_Cyclops` and three drones (`Drone_Hunter`, `Drone_Wasp`, `Drone_Sentry`). The hunter drone flies at a target and explodes (radius 2.9, 40 bomb damage). Details of the others are unverified; read them with `get_def`.

Boss fights (Biotech): a mechanitor summons a boss group on purpose from a mechband antenna or dish, paying an item cost; the group arrives after a delay with escorts that grow each time the same boss is called. Killing a boss drops its chip, which gates mechanitor research. Unsummoned bosses do not arrive by themselves (unverified for late-game raids).

## Turrets and traps

Core.

| Building def | Range | Minimum range | Power | Upkeep | Explodes when destroyed |
|---|---|---|---|---|---|
| `Turret_MiniTurret` | 28.9 | none | 80 W | Barrel: 60 shots (30 bursts), refilled with steel | Radius 3.9 |
| `Turret_Autocannon` | 32.9 | 8.9 | 150 W | Barrel: 90 shots (30 bursts), steel | Radius 5.9 |
| `Turret_Sniper` (uranium slug) | 45.9 | 11.9 | 150 W | 30 shots, uranium | Radius 5.9 |
| `Turret_Mortar` | whole map | 29.9 | none, manned | Barrel: 20 shots; needs a colonist to operate and shells to load | Radius 4.9 |
| `Turret_RocketswarmLauncher` | 29.9 | | 150 W | 12 rockets | Radius 6.9 |
| `Turret_FoamTurret` | 19.9 | | 80 W | 10 foam charges; puts out fires | none |

- An unmanned turret out of barrel shots stops firing until a hauler delivers the refill material; this is a Hauling job, not Construction.
- Turrets explode when destroyed, so do not stand colonists beside them.
- Turrets need power; a solar flare, short circuit or cut cable silences them (see power.md).
- Raiders using a "smart" strategy route around turret fields of fire where they can.

Traps:

| Fact | Rule |
|---|---|
| Spike trap (`TrapSpike`) | About 100 melee damage (scaled by material), single use, then must be rebuilt or re-armed. |
| IED traps | High explosive and incendiary radius 3.9; EMP 10.9; smoke 8.6; firefoam 9.9; antigrain 14.9. An IED also goes off when its health falls to 20%. |
| Enemy stepping on a trap | Springs it (chance 100% x the trap's and the pawn's spring-chance stats), unless the pawn's kind is immune. Raids with a trap-avoiding strategy know a fixed random share of the traps and walk around those. |
| Colonist, own animal, guest or released prisoner | Knows the trap: 0.5% chance per step onto it, and pathing treats trap cells as very costly so pawns avoid them when another route exists. A colonist walking a one-cell corridor of traps daily will eventually spring one; a letter of def `NegativeEvent` reports it. |
| Colony prisoner (not released) | Does not know the trap: full chance. |
| Calm wild animal | 20% chance (times the trap's wild-animal factor). An animal in an aggressive mental state does not know traps: full chance. |
| Factionless humanlike that knows of it | 30%. |

## Shooting

Core. Hit chance on the aimed target = shooter factor x weapon factor x weather x smoke x target size x posture, then cover is rolled separately.

| Factor | Rule |
|---|---|
| Shooter | The pawn's Shooting Accuracy stat is a per-cell value; it is raised to the power of the distance, so skill matters much more at long range. |
| Weapon | Each weapon has four accuracy values at 3 cells (touch), 12 (short), 25 (medium) and 40 (long), interpolated between. |
| Weather | Applies only if the shooter or the target is unroofed: fog and foggy rain x0.5; rain, thunderstorm with rain, and snow (gentle or hard) x0.8. |
| Blind smoke | x0.7 if the shot line passes through it. |
| Target size | Body size, clamped to 0.5 to 2. Small animals are hard to hit, large ones easy. |
| Lying target | x0.5 for a target that is not standing (downed, sleeping) when 4.5 cells or more away. |
| Darkness | No effect in Core. With Ideology, stat offsets for lit/dark and indoor/outdoor targets apply (darkness-related memes and genes). |
| Floor | The aim chance never drops below about 2%. |
| Cover | Each cover object adjacent to the target, on the shooter's side, has a chance to absorb the shot based on its fill percent and angle; several pieces combine. Sandbags and barricades are 55% fill. Cover only helps against shots coming from its far side (unverified: the exact angle and adjacency rules). |

A shot that misses is redirected to a nearby cell ("wild" shot) and can hit whatever is there.

## Friendly fire

Core.

- A projectile checks every cell along its path. Within 5 cells of the shooter nothing is intercepted at all: allies standing directly in front of or beside a shooter are safe from that shooter.
- From 5 cells out the interception chance rises, reaching full strength at 12 cells. At full strength a standing pawn in the path is hit with chance 40% x its body size (lying pawns one tenth of that).
- For pawns not hostile to the shooter, that chance is further multiplied by the difficulty's friendly-fire factor (100% on standard difficulties, can be 0 on custom).
- Wild (missed) shots and area weapons with a forced miss radius can hit non-target pawns only half the time.
- Explosions, fire, mortar shells and miniguns have no friendly-fire protection beyond the above; keep melee fighters out of the line once the enemy is more than 5 cells from the shooters, or put shooters close behind the melee line (within 5 cells) so the blockers are inside the safe zone.
- Hitting a friendly faction's pawn costs goodwill (see research-trade-goodwill.md).

## Melee and armor

Core.

- A melee attack first rolls the attacker's Melee Hit Chance stat, then the defender's Melee Dodge Chance stat. No dodge is possible for a target that is downed or otherwise immobile, that is surprised, or that is busy aiming or firing a ranged weapon: shooters caught in melee take every hit.
- Armor is rolled once per layer covering the part, outermost first. Effective armor = the layer's rating for the damage type (Sharp, Blunt or Heat) minus the attack's armor penetration, minimum 0. A random roll from 0 to 100% is compared with it:
  - roll below half the effective armor: no damage;
  - roll below the full effective armor: damage is halved, and Sharp damage becomes Blunt (no bleeding cut, bruise instead);
  - otherwise full damage.
- So effective armor of 100% means half the hits do nothing and the rest do half damage as blunt; 200% blocks everything. Armor apparel takes a quarter of each hit's damage as wear.
- Mechanoid bodies count as metal armor for deflection effects.

## Fleeing and the threat response setting

Core. Each colonist has a threat response setting (the tool field is the pawn's hostility response): `Flee`, `Attack` or `Ignore`. It applies only when the pawn is undrafted, not downed and not carrying out a player-forced job.

| Setting | Behaviour |
|---|---|
| `Flee` | Starts fleeing when a hostile that is able to attack is within 8 cells and in line of sight through open regions (closed doors block the check), or when something flagged "always flee" is that close. The pawn runs away from all threats, then resumes work. Default for non-violent pawns. |
| `Attack` | Attacks a visible threat within 8 cells (melee) or within 66% of weapon range, clamped to 2 to 20 cells (ranged); fires at most two bursts per decision and stays put. Pawns incapable of violence do nothing under this setting. Default for armed colonists. |
| `Ignore` | Keeps working. |

Other fleeing rules:

- Downed pawns are never fled from (they are not threats).
- Colonists also interrupt jobs to flee fire on themselves and explosives about to go off (wick burning) regardless of the setting (unverified for every explosive type).
- Wild animals flee when harmed unless they turn manhunter (see the revenge table). Prey being hunted flees the hunter.
- Wild men behave like wild animals for this purpose and are not killed on downing (they can be captured).
- Enemy humanlike raiders flee as a group by the loss rule above; a single raider with heavy pain is downed, not routed.
- A trade caravan leaves the map if 20% of its group is lost.
- Drafted pawns never auto-flee and do not auto-attack beyond firing at targets in range when "fire at will" is on.

## Fire

Core.

| Aspect | Rule |
|---|---|
| Growth | A fire grows steadily (about 0.00055 size per tick times the flammability under it) up to size 1.75, and from size 1 it throws sparks every 75 to 150 ticks that start new fires nearby. Bigger fires spark more often. |
| Heat | Fire heats its room strongly; a burning closed room quickly becomes lethal (heatstroke, burns) and can ignite what is in it. A door between rooms passes only 15% of the heat. |
| Rain and sky | Under open sky during rain or snow each fire is regularly damaged and soon goes out; roofed fires are not affected. A long outdoor fire also tends to bring on rain (unverified for 1.7 trigger numbers). |
| What burns | Anything with flammability above 0: wood and most organic items, plants, wooden walls and floors, pawns. Stone and metal walls do not burn. Fire on a floor burns it away in about 7,500 ticks. |
| Pawns on fire | A burning pawn runs around trying to put it out and can spread fire; water terrain extinguishes. |
| Firefighting | Colonists with the Firefighter work type enabled beat out fires only inside the home area. Fires outside the home area are left to burn, which is also how to keep colonists from running into a wildfire. Firefoam poppers, foam turrets and firefoam IEDs put out fires in their radius. |
| Vacuum (Odyssey) | Fire in vacuum is damaged each check and dies. |

## Downed enemies

Core. When a non-player pawn is downed by violence the game rolls whether it dies on the spot:

| Pawn | Death chance on being downed |
|---|---|
| Hostile mechanoid | 100% |
| Non-colony animal | 50% |
| Non-colony humanlike | From a curve on the storyteller's wish for the colony's population: about 50% when it strongly wants the colony to grow, about 80% at neutral, up to about 87% when the colony is over target; times the difficulty's "enemy death on downed" factor. With the "wavering prisoners" option the curve is a few points higher (55% to 92%). |
| Anomaly entity | By current threat points: 0% at 100 points, 50% at 1,000, 90% at 5,000. Some kinds override this. |
| Wild man, the colony's own pawns, prisoners and guests of the colony | Never rolled |
| Pawn kinds flagged to always die on down | 100% |

Downing from non-violent causes (blood loss, toxic buildup, heatstroke) does not roll this for most hediffs, which is why bleeding enemies out or wearing them down yields more captives than finishing blows.

A downed surviving enemy can be captured (needs a free prisoner bed and a warden-capable or any hauling colonist ordered to capture), stripped, or left; if left it will bleed out, recover and leave, or be carried off by its allies only in kidnap-style exits. Downed raiders count as lost for the flee rule.

## DLC-specific threats

| Threat | DLC | Notes |
|---|---|---|
| Empire troops (hostile Empire, deserter or stellic quests) | Royalty | Ordinary raid strategies with high-tech gear: cataphract armor, psycasters, shield belts, and frequent drop-pod arrival. Angering the Empire (attacking its people, a title holder's crimes) can make it permanently hostile. Stellarch and high stellarch guests in quests bring their own guards; their death ends the quest badly. Specific unit compositions are unverified. |
| Mech clusters and problem causers | Royalty | See above. |
| Boss mechs, hostile mechanitor camps, toxic wastepack infestations | Biotech | See the mechanoid table and infestations. |
| Xenotype raiders | Biotech | Raid strategies are unchanged; the raiders carry their genes (for example fire-spewing, tough or fast-healing pawns). |
| Ideology raids | Ideology | Unchanged strategies; raiders may prefer melee or darkness per their ideoligion. Ancient complex threats (dormant mechs, insects, alarms) trigger by proximity or timers inside the complex. |
| Entities, cultists, shamblers | Anomaly | See `anomaly.md`. |
| Drones, the cyclops mech, hazards of space and orbital sites | Odyssey | Odyssey's own map incidents are mostly environmental (volcanic ash and debris, lava, flooding, drought, orbital debris); see feed-incidents.md and gravship.md. Combat details for Odyssey drones are unverified. |
