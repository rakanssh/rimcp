# RimMCP agent reference: index

Game version: RimWorld 1.7.5041 rev1065, with Royalty, Ideology, Biotech, Anomaly and Odyssey.

This folder is a game-rules reference for an AI agent that plays RimWorld through RimMCP. It explains what the names in tool replies and in the event feed mean for play: what a pawn or event will do, how long it lasts, how it ends, and what the player can do. Open only the file you need; each line below says what a file answers.

## How to read these files

- Every rule was checked against the 1.7.5041 game data or code unless it carries the tag `(unverified)`. Treat an unverified line as a lead to confirm in the running game, not as fact.
- Entries belong to the base game (Core) unless tagged Royalty, Ideology, Biotech, Anomaly or Odyssey.
- Identifiers in `code style` are the game's own names as RimMCP returns them (defNames, alert class names).
- Time: 60 ticks = 1 second at 1x speed; 2,500 ticks = 1 game hour; 60,000 ticks = 1 day; 15 days = 1 quadrum; 60 days = 1 year.
- Long lists (hundreds of thoughts, hediffs, jobs, genes) cover the entries that change decisions. For anything else use `search_defs` to find a defName from a word, and `get_def` to read its values.
- Mods can change any number here. When a reply from the running game disagrees with this reference, the game is right.

## The event feed

| File | Open it when |
|---|---|
| [feed-letters.md](feed-letters.md) | A feed line has a `letterDef`: every LetterDef, its severity, whether it waits for an answer, and the letters the game raises outside incidents (deaths, births, breaks, prisoners, factions, quests). |
| [feed-incidents.md](feed-incidents.md) | A letter names an event (eclipse, psychic drone, raid, toxic fallout, trader): every IncidentDef and GameConditionDef, what happens, how long, what to do, and which incidents send no letter. |
| [feed-alerts.md](feed-alerts.md) | A feed line has an `alert` class: how alerts work, priorities, and every Core alert with its trigger, what clears it and the usual fix. |
| [feed-alerts-dlc.md](feed-alerts-dlc.md) | The alert class belongs to a DLC (royal titles, precepts, mechs, genes, entities, gravship, vacuum). |
| [feed-messages.md](feed-messages.md) | A feed line has a `messageType`: the message types and the common on-screen messages, their causes and responses. |

## Pawns

| File | Open it when |
|---|---|
| [mental-states.md](mental-states.md) | `mentalState` is set, or a break is near: every mental break, mental state and inspiration, what the pawn does, who it can hurt, how it ends, arrest, doors, catharsis, manhunter and other animal states. |
| [health.md](health.md) | A pawn is hurt, sick, downed, too hot or too cold: downed and death rules, capacities, pain, bleeding and blood loss timing, infection, diseases, chronic conditions, hypothermia and heatstroke. |
| [needs-mood.md](needs-mood.md) | A need is low or mood is falling: every need, hunger and starvation, rest, recreation, mood thresholds and break risk, expectations, the thoughts that most often decide mood. |
| [drugs.md](drugs.md) | A drug, addiction, withdrawal or overdose is involved: per-drug effects, need intervals, withdrawal, overdose, drug policies, administering a drug as an operation. |

## Threats

| File | Open it when |
|---|---|
| [combat-threats.md](combat-threats.md) | Something hostile is on the map: manhunters, predators, raid kinds and arrival, sieges, mech clusters, infestations, mechanoid kinds, turrets and traps, accuracy and cover, friendly fire, fleeing, fire. |
| [anomaly.md](anomaly.md) | Anomaly: monolith levels, each entity and what to do about it, containment, study, psychic rituals, the endgame. |

## Colony systems

| File | Open it when |
|---|---|
| [medical.md](medical.md) | Tending or operating: tend quality, medicines, surgery success and failure, operations that cannot fail, who may operate, beds, rescue and capture. |
| [prisoners.md](prisoners.md) | Holding people: arrest and capture, interaction modes, warden talks, resistance, will, recruiting, converting, enslaving, prison breaks, slaves and suppression. |
| [work-and-bills.md](work-and-bills.md) | A pawn is not doing what was expected: work types in order, how a job is picked and why one is skipped, timetable, areas, bills and their counting rules, construction, hauling, animals. |
| [storage-and-rot.md](storage-and-rot.md) | Items are spoiling, deteriorating or not being hauled: storage priority, filters, rot against temperature, days to rot, deterioration, forbidding, quality, wastepacks. |
| [power.md](power.md) | Power is short or a building is off: generators, batteries, breakdowns, short circuits, solar flare, eclipse, flicking, EMP. |
| [temperature-and-growing.md](temperature-and-growing.md) | Rooms are the wrong temperature or crops are not growing: room heat model, heaters, cooler orientation, vents, plant growth rules, crop table, growing period, blight. |
| [research-trade-goodwill.md](research-trade-goodwill.md) | Choosing research, trading or dealing with factions: research speed and blockers, trader kinds, beacons, prices, gifts, goodwill events and thresholds, what allies give. |
| [ui-cues.md](ui-cues.md) | The player asks what something on screen means: pawn name colours, overlay icons, letter and alert colours, time and date units. |

## DLC systems

| File | Open it when |
|---|---|
| [royalty.md](royalty.md) | Royalty: titles and their demands, permits, psylinks, psyfocus, neural heat, psycasts, the Empire, ceremonies and lodger quests, persona weapons. |
| [ideology.md](ideology.md) | Ideology: certainty, roles, precepts that block or punish orders (drug administration, organ use, slavery and the rest), rituals and their outcomes, relics, reform, dryads, biosculpter. |
| [biotech.md](biotech.md) | Biotech: xenotypes and genes, hemogen, deathrest, pregnancy and children, growth moments, mechanitors and mechs, wastepacks and pollution. |
| [odyssey.md](odyssey.md) | Odyssey apart from the ship: biomes and map features, vacuum and oxygen, fishing, new incidents, quests and sites. |
| [gravship.md](gravship.md) | Odyssey gravship, shuttles and transport pods: parts, fuel and range, launch and landing refusals, cooldown, what travels. |

## Glossary

| File | Open it when |
|---|---|
| [glossary.md](glossary.md) | You need to know which kind of identifier a reply field holds, or the meaning of a need, capacity, skill, work type, trait, stat, weather, roof, designation, timetable slot, interaction mode or quality name. |
| [glossary-jobs.md](glossary-jobs.md) | A pawn's job, group job (`lordJob`) or duty defName needs a plain meaning, and whether it signals a problem. |
| [glossary-hediffs.md](glossary-hediffs.md) | A hediff defName in a health reply needs a plain meaning. |
| [glossary-thoughts.md](glossary-thoughts.md) | A thought defName in a mood reply needs a plain meaning and typical value. |

## Quick answers

| Question | Where |
|---|---|
| Why is this pawn's name that colour? | ui-cues.md |
| Will this manhunter attack a downed pawn or break a door? | mental-states.md, combat-threats.md |
| Can I arrest a pawn in a mental break, and will it work? | mental-states.md |
| When does a pawn go down, and how long until it bleeds out? | health.md |
| Why did the doctor refuse to administer a drug? | medical.md, ideology.md |
| Why has the warden not talked to the prisoner? | prisoners.md |
| Why is a higher-priority job being skipped? | work-and-bills.md |
| Is "broken down" a power problem? | power.md |
| Which side of a cooler is cold? | temperature-and-growing.md |
| What does an eclipse or solar flare stop? | feed-incidents.md, power.md |

## What this reference does not hold

- The feed's line format and how to follow it: that is in RimMCP's own instructions for reading the feed.
- Tool parameters: each tool describes itself.
- Game text. Rules are stated as facts in this project's own words; labels of a few words are quoted only so a line in the feed can be recognised.
