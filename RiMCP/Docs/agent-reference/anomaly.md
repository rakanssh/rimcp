# Anomaly: monolith, entities, containment, rituals

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Everything in this file belongs to the Anomaly DLC. Time units: 60 ticks = 1 second at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

Numbers here (containment strengths, timers, costs, lifespans) were read from the 1.7 data and code. Sentences tagged (unverified) describe behaviour that was not traced in the 1.7 code for this reference; treat them as likely but confirm in play. Raid mechanics shared with ordinary raids (flee rules, friendly fire, death on downing) are in `combat-threats.md`; the letters that announce these events are in feed-incidents.md.

Contents: [Monolith levels](#monolith-levels) - [Incident list](#anomaly-incidents) - [Entities](#entities) - [Map conditions](#map-conditions) - [Structures and objects](#structures-and-objects) - [Obelisks](#obelisks) - [Creepjoiners](#creepjoiners) - [Ghouls and shamblers of the colony](#ghouls) - [Containment](#containment) - [Study, bioferrite and power](#study-bioferrite-and-electroharvesting) - [Psychic rituals](#psychic-rituals) - [Void awakening](#the-void-awakening-endgame)

## Monolith levels

The void monolith (`VoidMonolith`) sets how much Anomaly content the storyteller may send. The level only rises when a colonist is ordered to activate the monolith, except the last step.

| Level | Level def | Label on map | Reached by | What changes |
|---|---|---|---|---|
| 0 | `Inactive` | fallen monolith | Start of game | Almost no Anomaly threats (a small "inactive" share only). No harbinger trees wanted. A mental break has a 5% chance to be an Anomaly-themed one. |
| 1 | `Stirring` | void monolith | A colonist investigates the fallen monolith | Basic-category entities start arriving. Reaching it fires `SightstealerArrival` at once and a gray pall. The map wants 3 harbinger trees. Basic dark study opens. Anomaly break chance 20%. |
| 2 | `Waking` | void monolith | A colonist attunes the monolith. Requires 7 discovered entries of the Basic entity category first. | Advanced entities arrive and the Anomaly share of threats is multiplied by 1.5. Reaching it fires `PitGate` and a gray pall. 6 harbinger trees wanted. Advanced dark study opens. Anomaly break chance 40%. |
| 3 | `VoidAwakened` | void monolith | Not by simple activation: requires 12 discovered entries of the Advanced category, then the awakening is started at the monolith and runs as the endgame quest. | Threat tier stays at 2 with the 1.5 factor. 9 harbinger trees wanted. The monolith cannot be reached during unnatural darkness. See [Void awakening](#the-void-awakening-endgame). |

Rules for the agent:

- Activating the monolith is a deliberate escalation and cannot be undone. Do not order it without the player's say.
- The "ambient horror" playstyle chosen at game start changes how often Anomaly incidents come even without monolith activation (unverified for exact fractions).
- Entity categories are Basic and Advanced; an entity can be studied only at or above its required monolith level (level 1 for everything in the entity table below).

## Anomaly incidents

Incident def names the agent may see in quest, letter or debug data. The number is the lowest monolith threat tier at which the storyteller can send it, where the data sets one.

| Kind | Incident defs |
|---|---|
| Assaults | `ShamblerSwarm`, `ShamblerSwarmAnimals`, `SmallShamblerSwarm`, `ShamblerAssault`, `SightstealerSwarm`, `SightstealerArrival`, `GhoulAttack`, `FleshbeastAttack`, `GorehulkAssault`, `DevourerAssault`, `DevourerWaterAssault`, `ChimeraAssault`, `PsychicRitualSiege`, `HateChanters`, `FrenziedAnimals` |
| Stalkers and infiltrators | `Revenant`, `RevenantEmergence`, `MetalhorrorImplantation`, `CreepJoinerJoin`, `CreepJoinerJoin_Metalhorror` |
| Map conditions | `UnnaturalDarkness`, `DeathPall`, `BloodRain` |
| Structures | `PitGate`, `FleshmassHeart`, `Nociosphere`, `WarpedObelisk_Mutator`, `WarpedObelisk_Duplicator`, `WarpedObelisk_Abductor`, `HarbingerTreeSpawn`, `HarbingerTreeProvoked`, `MonolithMigration` |
| Objects and arrivals | `GoldenCubeArrival`, `UnnaturalCorpseArrival`, `MysteriousCargoCube`, `MysteriousCargoUnnaturalCorpse`, `MysteriousCargoRevenantSpine`, `RefugeePodCrash_Ghoul`, `VoidCuriosity`, `GiveQuest_DistressCall` |

Earliest days and refire gaps from the data: unnatural darkness from day 45, at least 75 days apart; death pall from day 15, 30 days apart, lasting 1 to 3 days; blood rain from day 14, 45 days apart, lasting 8 to 36 hours; nociosphere from day 45; fleshmass heart from day 60, 120 days apart; pit gate 45 days apart; creepjoiners from day 10, 60 days apart; metalhorror implantation from day 30.

## Entities

Death on downing for hostile entities follows the threat-points curve in `combat-threats.md` unless noted. "Min containment" is the `MinimumContainmentStrength` stat: a holding platform must have at least that Containment Strength to hold the entity safely. "Knowledge" is anomaly knowledge gained per study session and its category. "Escape base" is the base mean time between escape attempts in days, before the factors in [Containment](#containment).

| Entity (def) | Category | Min containment | Escape base (days) | Knowledge per study | Bioferrite density |
|---|---|---|---|---|---|
| Fingerspike (`Fingerspike`) | Basic | 20 | (unverified) | 1 | 2 |
| Sightstealer (`Sightstealer`) | Basic | 30 | 60 | 1.5 | 2 |
| Trispike (`Trispike`) | Basic | 40 | (unverified) | 2 | 2 |
| Toughspike (`Toughspike`) | Basic | 50 | (unverified) | 2 | 2 |
| Gorehulk (`Gorehulk`) | Basic | 60 | 60 | 2 | 1.5 |
| Noctol (`Noctol`) | Advanced | 60 | 50 | 1 | 3 |
| Chimera (`Chimera`) | Advanced | 70 | 60 | 1 | 1.5 |
| Bulbfreak (`Bulbfreak`) | Advanced | 75 | (unverified) | 2.5 | 2 |
| Revenant (`Revenant`) | Advanced | 80 | 45 | 3 | 4 |
| Devourer (`Devourer`) | Advanced | 90 | 60 | 2 | 1 |
| Metalhorror (`Metalhorror`) | Advanced | 110 | 60 | 4 | 4 |
| Nociosphere (`Nociosphere`) | Advanced | none (held by activity, not strength) | n/a | 2.5 | 2 |
| Fleshmass nucleus (`FleshmassNucleus`) | Advanced | none listed | n/a | 3 | 3 |
| Shambler, ghoul (mutants `Shambler`, `Ghoul`) | Basic | (unverified) | (unverified) | (unverified) | |

What each does and how to respond:

| Entity | What it does | Detection | Response |
|---|---|---|---|
| Shamblers | Reanimated corpses of humans and animals. Slow melee attackers that notice targets within about 20 cells, bash doors and fences, and do 1.5x damage to buildings. They carry a timer and drop dead when it ends: 10,000 to 25,000 ticks (4 to 10 hours) in a `ShamblerAssault` raid, 150,000 to 210,000 ticks (2.5 to 3.5 days) in a wandering `ShamblerSwarm`. A swarm wanders across the map and only attacks what comes close (activation radius about 10 cells). Death on downing chance 25%. | Letter on arrival. | Assault: hold a chokepoint; they come in several groups from different edges and never flee. Time is on the colony's side. Swarm: keep everyone away from its path and let it pass or expire. Shamblers do not bleed and feel no pain (unverified), so they must be destroyed part by part. |
| Sightstealers | Invisible melee hunters. A sightstealer becomes visible when a colonist is within 14 cells (first detection up to 30 cells for the swarm as a whole) and turns invisible again after 1,200 ticks (20 seconds) without being detected. They call others to ambush. They attack doors when their target gets behind one. | A letter only once one is revealed. Proximity detectors and other invisibility-revealing gear show them earlier (unverified). | Fight in a tight group near turrets; lone colonists outdoors are the targets. Keep fighters within 14 cells of each other so attackers stay visible. |
| Fleshbeasts: fingerspike, trispike, toughspike, bulbfreak | Melee beasts from pit gates, fleshmass, fleshbeast raids, mutator obelisks and the fleshbeast rituals. Larger kinds split into smaller ones when killed (unverified for exact splits). Fingerspikes can lie dormant and wake when approached. | Letter for attacks; pit gate emergences repeat. | Ordinary combat; fire is effective (unverified). Fleshbeasts are the only entities that get the cold containment bonus. |
| Dreadmeld (`Dreadmeld`) | The large fleshbeast at the bottom of a pit gate's undercave. Killing it starts the collapse of the undercave and closes the gate. | Letter when first seen. | Send a strong squad down; leave before the collapse ends. |
| Gorehulk | Slow ranged entity that launches spines from a distance. Weak in melee (unverified). | Raid letter (`GorehulkAssault`). | Close the distance or use cover; they come in groups. |
| Devourer | Leaps at a pawn and swallows it, digesting it over time; the victim is released when the devourer is killed or takes enough damage (unverified for the damage threshold). `DevourerWaterAssault` has them emerge from water. | Raid letter. | Focus fire on any devourer that has swallowed someone. Do not use explosives on it carelessly; the swallowed pawn is inside. |
| Chimera | Fast pack predators that stalk the colony before attacking and go into a rage when wounded (unverified for the trigger). | Raid letter (`ChimeraAssault`). | Engage from defences; they retreat and return (unverified), so the letter is not the end of it. |
| Noctol | Fast melee creatures that arrive with unnatural darkness and attack pawns in the dark. Raids of them come during the darkness and when a noctolith is attacked. | Unnatural darkness letters. | Stay in lit rooms; fight them in light. |
| Revenant | Invisible stalker. Every 1.8 to 3.2 days it seeks a colonist, puts them into a lasting coma (hediff `RevenantHypnosis`), waits 140 ticks, turns invisible and flees up to 200 cells away to hide. Colonists hear it within 7.9 cells and see it within 8.9 cells; hypnotised victims do not wake until the revenant is killed. If it escapes containment or is beaten down it can collapse into a `RevenantSpine`, which needs containment 80 and can revive (unverified for timing). | Message when heard, letter when seen; a hypnotised colonist. Studying it unlocks longer tracks and hearing it. | Follow its trail right after an attack, reveal it (fire, explosives, EMP-type and disruptor effects reveal it; unverified for the full list) and kill it. Killing it wakes all its victims. |
| Metalhorror | A parasite that grows hidden inside a colonist and spreads to others through surgery, tending, feeding and similar contact (unverified for the exact routes). The implant has no visible hediff until detected. Larva stage lasts up to 24 hours, juvenile up to 72 hours, then mature. When discovered, or when its hosts are threatened, all metalhorrors emerge at once, wounding their hosts, and fight; emerged ones get short speed bursts and see 29.9 cells. | Gray flesh samples found on the map, a surgical inspection operation, and interrogation of suspects (unverified). The `CreepJoinerJoin_Metalhorror` incident brings one in inside a joiner. | When infection is suspected: isolate suspects, run the surgical inspection on each colonist, and prepare fighters before confirming, because confirmation triggers emergence. Min containment 110 for a captured one, the highest of any entity. |
| Nociosphere | A sphere that arrives dormant with an activity level that starts at 20% to 40% and rises 5% per day when it is outside a containment room; damage also changes it. At 100% it activates (letter of def `ThreatBig`), attacks everything with heat spikes and agony pulses for a limited onslaught, then goes dormant again at 0% activity. After 20 to 30 days in the colony it becomes unstable, and 10 days later it leaves for good. Fully studied, it can be sent to attack a chosen spot on purpose, harming 40% to 60% (unverified meaning of this range) of colonists nearby as a price. | Letter on arrival and on activation; activity shows on the thing. | Keep it on a holding platform and have colonists suppress it (the suppression job lowers activity). Do not shoot it. If it activates, evacuate its area and wait: it cannot be killed in practice. |
| Fleshmass nucleus | What is left after a fleshmass heart is destroyed. Its activity rises 5% per day outside containment; at 100% it turns back into a spreading mass (letter of def `ThreatBig`). | Activity level on the thing. | Contain and suppress it, or destroy it (unverified whether it can be destroyed outright). It yields bioferrite and knowledge while held. |
| Cultists (`HoraxCult` faction) | Human raiders. In a `PsychicRitualSiege` they walk in, set up and perform a psychic ritual on the map (for example drawing fleshbeasts, abducting a colonist by skip, or others) and may repeat it if not stopped. `HateChanters` walk in chanting, which puts a psychic drone on the colony (`HateChantDrone`) that grows while they live. Cultists never flee from losses. | Raid letter naming the ritual. | Attack the ritual circle before the ritual completes (rituals take 2 to 6 hours); kill the invoker first. Kill chanters to end the drone. |
| Ghoul attackers | Hostile ghouls (`GhoulAttack`): very fast, tough melee pawns that never die on downing in this incident. | Raid letter. | Kite and focus fire; do not melee them one on one. |
| Frenzied animals | A manhunter-pack variant under Anomaly; same rules as manhunter packs in `combat-threats.md`. | Raid letter. | As for a manhunter pack. |

## Map conditions

| Condition def | Label | What happens | Duration and end | Response |
|---|---|---|---|---|
| `UnnaturalDarkness` | unnatural darkness | The sky goes fully dark. Any pawn standing in a completely unlit cell gains `DarknessExposure` and is wounded by something unseen: 2.5 to 5.5 damage (scratch, bite or cut) every 480 to 720 ticks at first, then every 180 to 300 ticks while it stays in the dark. Noctol raids come at half the usual points. Up to 3 noctoliths appear on the map. Crops and solar panels stop as in an eclipse. | An initial phase of 0.5 to 0.75 days of gathering dark, then a main phase of 6 to 8 days. Destroying the noctoliths ends it early (unverified whether all must be destroyed); attacking one brings a noctol raid. | Light every cell colonists use (lamps, torches, campfires; darklight counts as light) and keep power for the lamps as the top priority. Carry light when travelling: pawns are only safe where ground glow is above zero. Caravans leaving the map escape it. |
| `DeathPall` | death pall resurrection | Every unrotted-enough corpse lying outdoors under the pall rises as a hostile shambler, one corpse every 600 to 1,800 ticks, with a 15,000-tick cooldown per corpse. | 1 to 3 days. | Before or as it starts: destroy, bury under a roof or move indoors every corpse (graves and sarcophagi outdoors are not safe; unverified). Cremate. Keep the corpse stockpile roofed. |
| `BloodRain` | blood rain frenzy | Pawns under open sky build up the `BloodRage` hediff; at high severity they go berserk. It wears off indoors. | 8 to 36 hours as an incident; 3 to 16 hours when called by the player's ritual, by ritual quality. | Keep everyone under a roof: restrict colonists to an indoor area for the duration. Animals and visitors outside will turn violent. Use it on purpose against raiders. |
| `GrayPall` | gray pall stench | A short gloom when the monolith level rises; mood effect only (unverified). | Short. | None needed. |
| `HateChantDrone` | hate chanting | Psychic drone from hate chanters; strengthens while they chant. | Until the chanters die or leave. | Kill the chanters. |
| `UnnaturalHeat` | unnatural heat | Extreme heat caused by an Anomaly source (unverified which). | (unverified) | Cooling, stay indoors. |

## Structures and objects

| Thing | What it does | Response |
|---|---|---|
| Pit gate (`PitGate`) | A hole to an undercave map. Fleshbeasts climb out repeatedly: the first group shortly after it opens, later groups at random about every 2 days on average but never less than 12 days apart (unverified reading of the two timers), each announced 1,800 to 3,600 ticks ahead by rumbling. Colonists can descend. Killing the dreadmeld below starts a collapse of 25,000 to 27,500 ticks (about 10 hours), with a final stage of 3,600 ticks; anything left below when it ends is lost. | Wall or trap the gate mouth and station defenders; when strong enough, go down, kill the dreadmeld, loot, and get everyone out well before the timer ends. |
| Fleshmass heart (`FleshmassHeart`) | Grows fleshmass across the map from a central heart, with spitters and fleshbeasts defending it. The heart cannot be damaged normally. Destroying fleshmass exposes nerve bundles; studying them gives analysis progress, and 3 analyses are required before the heart can be killed. It then leaves a fleshmass nucleus. | Burn or cut back the mass near the base, reach nerve bundles, have a researcher study them, then use the unlocked kill option. Do not let it grow for weeks. |
| Nociosphere | See the entity table. | |
| Golden cube (`GoldenCube`) | An object that enthralls colonists near it: each exposed pawn gains `CubeInterest` (curious, then fascinated at 33%, obsessed at 66%), on average one new pawn every 12 days. Interested pawns spend time building sand sculptures and suffer `CubeWithdrawal` when kept from it, ending in `CubeComa` in the worst case. Deactivating it takes a colonist 540 ticks and 1 shard, destroys the cube (yielding 125 to 175 gold; unverified that this is the yield) and sends every cube-interested pawn into a temporary berserk rage (`CubeRage`); interested pawns away in a caravan are lost for good. | Decide early: either keep it and accept the obsession, or deactivate it while few pawns are interested, with those pawns restrained or isolated first and none of them away in a caravan. Studying it gives Advanced knowledge (2 per session). |
| Unnatural corpse (`UnnaturalCorpseArrival`, `MysteriousCargoUnnaturalCorpse`) | A copy of one colonist's corpse that keeps returning to that colonist. If ignored it eventually awakens (`AwokenCorpse`, a mutant that never dies on downing) and kills its counterpart; victims fall under `AwokenHypnosis`. It cannot be destroyed by ordinary means until studied enough. | Put it on a holding platform and study it to unlock the way to destroy it (needs a shard; unverified). Keep the linked colonist away from it. |
| Harbinger tree (`Plant_TreeHarbinger`, unverified def name) | Trees that appear as the monolith level rises (3, 6, 9 wanted at levels 1 to 3). They consume corpses and raw meat placed or lying nearby (4 to 12 items every 5,000 ticks), grow 1.5x faster while feeding, yield up to 30 twisted meat when fully grown and harvested, and sprout a new tree after absorbing 65 to 95 nutrition. Provoking one (`HarbingerTreeProvoked`) is a threat event. | Harmless if left alone; useful for corpse disposal and twisted meat. Do not chop them carelessly (unverified consequence). |
| Monolith migration (`MonolithMigration`) | The monolith relocates to another spot. | None. |
| Void curiosity (`VoidCuriosity`) | A harmless event tied to the monolith drawing a colonist's attention (unverified). | None. |
| Noctolith (`Noctolith`) | Structures that appear with unnatural darkness. Damaging one triggers a noctol raid. | See the darkness row above. |
| Revenant spine (`RevenantSpine`) | A dormant revenant as an item. Needs containment 80. Can arrive as mysterious cargo. | Contain it for study or destroy it (unverified method). |
| Distress call (`GiveQuest_DistressCall`) | A quest to a site overrun by entities, with loot. | Optional; scout before committing. |

## Obelisks

Warped obelisks (`WarpedObelisk_Mutator`, `WarpedObelisk_Duplicator`, `WarpedObelisk_Abductor`) land on the map with an activity level that starts at 20% to 40% and rises 20% per day; damage raises it further (0.1% per point of damage). At 90% a warning is given; at 100% the obelisk triggers its effect. They can be studied every 120,000 ticks (2 days) for 2 Advanced knowledge, and colonists can suppress them to hold the activity down. A colonist can also be sent to interact with a studied obelisk to trigger a controlled version of the effect.

| Obelisk | At full activity | Controlled use | Response |
|---|---|---|---|
| Mutator | Twists nearby life: fleshbeasts tunnel up after 60 to 120 ticks, and trees and pawns nearby can be mutated (pawns can gain fleshy mutations such as tentacles; unverified details). | Gives a chosen pawn a mutation (unverified). | Suppress it or destroy it; destroying releases fleshbeasts (unverified). |
| Duplicator | Creates hostile duplicates of colonists worth 60% of threat points (about 35 points per duplicate) around a 4.9-cell blast, 70% of them outside the blast. Only pawns aged 10 or more are duplicated. | Duplicates one chosen colonist as a new colony member. The pair risk `DuplicateSickness` (severity rises 0.1 per day) or a hostile copy (unverified chances). | Suppress, or destroy before it fills. |
| Abductor | Teleports pawns into a labyrinth map (size 90) with a short skip delay of 10 to 30 ticks: colonists are weighted 0.5 and others 0.2 for selection, and hostiles sized at 15% of points are placed in the maze. After triggering it rests for 15 to 80 days. | Sends a chosen group into the labyrinth to loot it. | Abducted pawns must find the exit obelisk inside the labyrinth to return. Suppress it to prevent the event. |

## Creepjoiners

A stranger asks to join (`CreepJoinerJoin`). Each has a form, one benefit, one hidden downside and a reaction if rejected. The downside is not shown when accepting; it surfaces later by letter.

| Aspect | Def names and labels |
|---|---|
| Forms | `LeatheryStranger`, `DarkScholar`, `DealMaker`, `CreepDrifter` (drifter), `Blindhealer`, `TimelessOne`, `CultEscapee`, `LoneGenius` |
| Benefits | `PerfectHuman`, `Occultist` (study and ritual skill), `UnnaturalHealing` (heals others), `ShamblerOverlord` (raises and commands shamblers), `Fleshcrafter`, `Alchemist`, `Joybringer`, `DeathRefusal` (can come back from death), `BodyMastery` (no food or rest needs; unverified scope), `PsychicButcher` |
| Downsides | `Nothing`, `Leaves` (departs later), `Aggressive` (turns on the colony), `Metalhorror` (carries the parasite), `CrumblingMind` (worsening hediff in stages at 40% and 80%), `EntityJailbreaker` (releases contained entities), `PsychicAgony`, `OrganDecay`, `Disturbing` (mood penalty to others) |
| When aggressive | `Assault` (attacks), `FleshbeastEmergence` (fleshbeasts burst out), `SightstealerAttack` |
| If rejected | `Departure` (leaves quietly), `AggressiveRejection` (attacks) |

Rules for the agent: accepting is the player's decision. A creepjoiner can be questioned as a prisoner before acceptance to learn about them (unverified what is revealed). The `CreepJoinerJoin_Metalhorror` variant is rare (5% base chance against 100% for the ordinary one) and guarantees the parasite. Studying a creepjoiner as a prisoner gives Advanced knowledge (2 per session).

## Ghouls

A colonist or prisoner turned by the ghoul infusion operation, or arriving from `RefugeePodCrash_Ghoul`, is a ghoul (mutant def `Ghoul`). They count as subhuman colony pawns for threat points.

- Fast, strong melee fighters that cannot wear apparel or use weapons, do no work, and cannot be drafted for anything but fighting (unverified for the exact work rule).
- Diet: strict carnivore. A ghoul needs raw meat or corpses; a starving ghoul turns on the colony (unverified for the trigger point).
- Hostile ghouls die on downing 25% of the time by default; colony ghouls do not roll that.
- Upgrades come from Anomaly research (plating, barbs, adrenal heart and similar implants).

Colony shamblers exist only through the shambler-overlord creepjoiner or the draw-shamblers ritual, whose shamblers arrive hostile to everyone (unverified) and expire on the usual timer.

## Containment

Downed entities can be carried to a holding platform (`HoldingPlatform`) or holding spot (`HoldingSpot`) with the capture order. A platform's Containment Strength must be at least the entity's minimum, or the entity is "unsafe" and escapes quickly.

Containment Strength of a platform = (lighting + walls + doors + floor + other-platform penalty + inhibitors and other offsets + roof penalty) x holder factor.

| Term | Rule |
|---|---|
| Lighting | Average ground glow of the room x 10, so up to +10 for a fully lit room. Outdoors: 0. |
| Walls | From the average hit points of the room's walls: 0 at 0 HP, 100 at 1,000 HP, 150 at 10,000 HP, straight lines between. Stronger wall material is the main lever. |
| Doors | Average hit points of the room's doors / 5. A door forced open during a breach counts as breached. |
| Floor | Average of the floor's own containment stat over the room; bioferrite plate floor gives 15 per fully covered room. |
| Roof | -30 if any cell of the room is unroofed. |
| Other platforms | x0.9 on the room terms when another holding platform shares the room (unverified whether it compounds per platform). One entity per room is strongest. |
| Outdoors | A platform not in a proper enclosed room gets none of the room terms. |
| Electric inhibitor (`ElectricInhibitor`) | +10 each to a platform within 4 cells in line; up to 6 link to one platform (unverified reading of the link limit); uses 70 W. |
| Shard inhibitor (`ShardInhibitor`) | +20, range 5.9 cells, one per platform; no power. |
| Electroharvester (`Electroharvester`) | -25 to the platform it drains. |
| Bioferrite harvester (`BioferriteHarvester`) | -15 to the platform it drains. |
| Holder factor | Holding platform 1.0; holding spot 0.7. |

Escape:

- Checked once an hour per held entity. Mean time between escape attempts in days = the entity's escape base x (1 / its Moving capacity, so a crippled entity is slower to escape) x captivity factor (x1 up to 15 days held, x1.2 at 60, x1.5 at 120, x2 at 240: long-held entities settle) x strength factor x cold factor.
- Strength factor from (platform strength - entity minimum): below zero x0.05 (escapes about 20 times as often), exactly zero x1, +100 x3, +200 x8.
- Cold factor applies to fleshbeasts only: x1 at 0 C or warmer, rising to x1.5 at -30 C or colder. Freezing a fleshbeast room makes escapes rarer; it does nothing for other entities.
- When one entity breaks out, each other held entity may join: chance 33% if its own mean time is 120 days or more, 50% at 60 days, 90% at 10 days or less. Weakly held entities turn one escape into a mass breakout.
- An escaping entity attacks doors in its way and then pawns.
- The same margin also scales study: knowledge gained is x0.5 when the platform is below the minimum, x1 at the minimum, x1.3 at +100 and x1.5 at +200.

Activity-type things (nociosphere, fleshmass nucleus, obelisks) do not use escape rolls: their activity level rises with time and falls when a colonist performs suppression at the thing. Activity rises faster outside a containment room. Keep a suppression-capable colonist assigned (work type for dark study; see the glossary) and watch for the 90% warning.

Tools: `set_entity` and the entity reads report an entity's platform, containment status and study settings; when in doubt compare the platform's strength with the table above.

## Study, bioferrite and electroharvesting

- Dark study: a colonist studies a held entity or an Anomaly object at intervals and gains anomaly knowledge in the Basic or Advanced category. Knowledge is spent on the Anomaly research tab; Basic projects accept Basic or Advanced knowledge (unverified), Advanced projects need Advanced.
- Each entity lists how much knowledge one session gives (table above), scaled by the containment margin. A void monolith gives 1 Basic per session from level 1.
- Discovering entity kinds fills the entity codex, which gates monolith levels 2 (7 Basic entries) and 3 (12 Advanced entries).
- Bioferrite: held entities produce it in proportion to their bioferrite density. A colonist can extract it by hand (leaving the `BioferriteExtracted` marker for 8 days), or a bioferrite harvester (100 W, within 5.1 cells) collects it automatically at the cost of 15 containment.
- Electroharvester: draws power from a held entity, up to 2,000 W at best, at the cost of 25 containment; range 5.1 cells.
- Bioferrite generator: burns bioferrite for 4,000 W (unverified that this figure is the generator).
- Shards come from killing or studying major entities and are needed for shard inhibitors, some rituals and for deactivating the golden cube.

## Psychic rituals

Performed at a psychic ritual spot by one invoker plus optional chanters; quality depends on the participants and on nearby ritual buildings (up to 4 or 6 of a kind within 10 cells count, by building type). Each ritual has its own cooldown. Costs are consumed at the start.

| Ritual def | Label | Effect | Time to outcome | Offering | Cooldown |
|---|---|---|---|---|---|
| `VoidProvocation` | void provocation | Forces an Anomaly incident to happen soon, to farm entities for study. Low quality risks psychic shock to the invoker. | 2 h | none | 120 h (5 days) |
| `SummonAnimals` | draw animals | Draws wild animals to the map; low quality risks them arriving manhunter. | 4 h | 10 bioferrite | 240 h (10 days) |
| `SummonShamblers` | draw shamblers | Draws a shambler group to the map. | 2 h | 20 bioferrite | 120 h |
| `SummonFleshbeastsPlayer` | draw fleshbeasts | Fleshbeasts emerge on the map, sized by quality. Not castable in pocket maps. | 2 h | 50 bioferrite | 120 h |
| `SummonPitGate` | provoke pit gate | Opens a pit gate on the map. Not castable in pocket maps. | 6 h | 75 bioferrite | 1,080 h (45 days) |
| `BloodRain` | blood rain | Starts blood rain for 3 to 16 hours by quality. Not castable in pocket maps. | 2 h | 70 bioferrite | 600 h (25 days) |
| `PleasurePulse` | pleasure pulse | Map-wide mood boost for days by quality. | 4 h | 30 bioferrite | 120 h |
| `NeurosisPulse` | neurosis pulse | Map-wide pulse that speeds work at a mood cost, for days by quality (unverified wording of the effect). | 4 h | 30 bioferrite | 120 h |
| `Chronophagy` | chronophagy | Transfers years of age from the invoker to a target (prisoner): the invoker gets younger, the target older. | 4 h | 20 bioferrite | 120 h |
| `Psychophagy` | psychophagy | Drains psychic sensitivity from a target to the invoker for days by quality; the target is left dulled. | 4 h | 20 bioferrite | 120 h |
| `Philophagy` | philophagy | Transfers skill experience from a target to the invoker, amount by quality. | 4 h | 1 shard | 120 h |
| `Brainwipe` | brainwipe | Erases a target's memories and loyalties, making them easy to recruit; the target is in a coma for days by quality. | 6 h | 1 shard | 480 h (20 days) |
| `ImbueDeathRefusal` | imbue death refusal | Gives the target a death refusal: they can rise once after dying. | 6 h | 1 shard | 360 h (15 days) |
| `SkipAbductionPlayer` | skip abduction | Teleports a random member of another faction to the colony as a captive, in a coma for days by quality. | 2 h | 60 bioferrite | 240 h |
| `SkipAbduction`, `SummonFleshbeasts` | (enemy versions) | Used by cultists in a psychic ritual siege, with defenders guarding the circle. Outcome after 4 h. | 4 h | | |

Each ritual except void provocation needs its own research project of the same name. Advanced rituals use the advanced chanter role. A target role means a prisoner or other pawn is placed in the circle and is harmed or changed. Interrupting the invoker cancels the ritual.

## The void awakening endgame

- Requirements: monolith at level 2 and 12 Advanced codex entries. The monolith then offers the awakening.
- Starting it begins a multi-stage assault on the colony: unnatural conditions and waves of entities while void structures appear across the map. Enemy groups defending a structure switch to assaulting if they lose 30% of their number.
- Colonists must activate or destroy the void structures to open the way into the void (the labyrinth-like final map), reach the void node and choose between embracing the void or closing it (unverified for the exact sequence).
- Either ending stops Anomaly threats from the monolith; one grants lasting powers to the pawn who made the choice, the other ends the monolith for good (unverified details).
- This is the largest fight in the DLC and is irreversible once started. The agent should not start it without the player.

## Left out, and how to look it up

- Per-weapon and per-attack numbers for each entity, the full list of ghoul and Anomaly implants, serums, and the Anomaly research tree: use `search_defs` with the entity or item name and `get_def` for the stats.
- Thoughts and mood effects caused by entities, darkness and rituals: see glossary-thoughts.md for the common ones; the rest are under `get_def` on the ThoughtDef.
- Exact spread and split rules for fleshmass and fleshbeasts, the labyrinth layout, and quest scripts for the distress call and mysterious cargo.
