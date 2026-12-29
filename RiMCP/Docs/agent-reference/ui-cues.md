# UI cues: name colours, icons, letter colours, time and dates

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

An agent does not see the screen, but the player does and will ask what a colour or icon means. This file maps what the player sees to the state behind it, and names the RimMCP read that confirms it. Colours are given as plain names with RGB on a 0 to 255 scale.

Related files: `mental-states.md`, `prisoners.md`, `feed-letters.md`, `feed-alerts.md`, `power.md`, `needs-mood.md`, `health.md`.

## 1. Pawn name colours

The colour of the name label under a pawn (and in several lists) is decided by the first rule that matches, in this order:

| Order | Condition | Colour | RGB | Confirm with |
|---|---|---|---|---|
| 1 | The pawn is in any mental state | The state's own colour, see next table | | `get_pawn` field `mentalState` |
| 2 | Prisoner (of the colony) | Pale yellow-orange | 255, 217, 128 | `get_pawn` guest or prisoner status; `prisoners.md` |
| 3 | Slave taking part in a rebellion (Ideology) | Red | 230, 51, 51 | |
| 4 | Slave (Ideology) | Mustard yellow | 222, 192, 22 | |
| 5 | Wild man | Pale pink | 255, 204, 255 | |
| 6 | No faction (wild animals, some entities) | Light blue | 102, 217, 230 | |
| 7 | Colony mech with no mechanitor controlling it (Biotech) | Red | 230, 51, 51 | `list_mech_groups`; `biotech.md` |
| 8 | Colony member: colonists, colony animals, controlled mechs | Near white | 230, 230, 230 | |
| 9 | Member of a faction hostile to the colony | Red | 230, 51, 51 | `list_threats` |
| 10 | Member of any other faction: visitors, traders, allies, quest lodgers | Light blue | 102, 217, 230 | |

Notes:

- Prisoner, neutral and hostile colours are tinted slightly per faction (ten fixed tints, some a little greener, bluer, brighter or duller), so two prisoners from different factions can be slightly different yellows, and two raider groups slightly different reds. The tint carries no meaning beyond "different faction".
- Rule 2 comes before faction, so a captured raider turns from red to yellow-orange the moment it becomes a prisoner. "Why is X's name yellow?" almost always means X is a prisoner; a deeper mustard yellow means slave.
- Allies and neutral factions share the same light blue; the label does not distinguish them. Goodwill is in `list_world` and `research-trade-goodwill.md`.
- A guest or quest lodger living with the colony keeps its own faction's light blue unless it has formally joined.
- A downed or sleeping pawn keeps its colour.

### Mental state name colours

| Colour | RGB | States |
|---|---|---|
| Magenta-red | 230, 51, 128 | `Berserk` and its variants (`BerserkShort`, `BerserkTrance`, `BerserkMechanoid`, `BerserkWarcall`), `Manhunter`, `ManhunterPermanent`, `ManhunterBloodRain`, `MurderousRage`, `CocoonDisturbed` |
| Orange | 224 to 250, 122, 41 | `SocialFighting`, `Slaughterer`, `EntityKiller`, `Tantrum` and its variants, `InsultingSpree` and its variants |
| Green | 128, 230, 128 | `Binging_DrugExtreme`, `Binging_DrugMajor`, `Binging_Food`, `FireStartingSpree` |
| Purple | 204, 92, 255 | `Jailbreaker`, `CorpseObsession`, `EntityLiberator`, `IdeoChange`, `Rebellion` |
| Pale cyan | 166, 230, 237 | The wandering and fleeing states: `Wander_Psychotic`, `Wander_Sad`, `Wander_OwnRoom`, `WanderConfused`, `PanicFlee`, `PanicFleeFire`, `Terror`, `Roaming`, `GiveUpExit`, `HumanityBreak`, `DarkVisions`, `InsaneRamblings`, `TerrifyingHallucinations`, `CubeSculpting` |

- Rough reading: magenta-red will kill, orange is violent or destructive but limited, green consumes or burns things, purple interferes with prisoners, corpses or beliefs, pale cyan is harmless to others.
- A state whose data sets no colour falls back to pure green (0, 255, 0) (which states, if any, is unverified).
- What each state does is in `mental-states.md`.

## 2. Overlay icons on buildings and items

The game draws small icons over things. The set that exists:

| Icon as the player describes it | Internal name | Meaning | Fix, and where to read more |
|---|---|---|---|
| Red X on an item, door or building | Forbidden (a larger variant exists for big things) | Colonists will not use or haul it | `designate` unforbid; `storage-and-rot.md` |
| Lightning bolt with a slash, or "no power" symbol | NeedsPower | Wants power and is getting none: not connected, or the net cannot supply it | `get_power`, `get_building`; `power.md` |
| Power switch symbol | PowerOff | Switched off by the player; waiting to be flicked back on, or just flicked | `set_building_toggle`; a colonist must walk over and flick it |
| Wrench or broken-gear symbol | BrokenDown | Random breakdown: needs one component and Construction work. Not a power problem | `power.md`, alert in `feed-alerts.md` |
| Empty fuel can | OutOfFuel | Fuel store is empty | Haulers refuel if fuel is in stock and refuelling is allowed |
| Fuel can with a red mark | ForbiddenRefuel | Refuelling has been turned off for this building | `set_building_toggle` or `use_gizmo` |
| Burning fuse | BurningWick | An explosive is about to go off | Move pawns away |
| Question mark | QuestionMark | The thing has something to offer or ask: a quest giver, a trader or visitor who can be talked to, an offer waiting | `list_quests`, `list_pawn_actions` |
| Shutdown symbol on a mech | SelfShutdown | The mech has powered itself down, usually out of energy (Biotech) | Recharge; `biotech.md` |
| Red mark on a wastepack atomizer | ForbiddenAtomizer | Loading of the atomizer is turned off (Biotech) | toggle on the building |

Other common marks, described from play rather than read from one place in the code (unverified in detail):

- "Z" letters rising from a pawn: asleep.
- A cross or bandage symbol by a colonist bar portrait: needs medical attention; a skull-like or red tint: downed or in danger. Use `get_colony_status` and `get_pawn` rather than the portrait.
- A coloured ring or bracket around a pawn: selected. A weapon-drawn stance and a green or white outline under the pawn: drafted.
- A blueprint is a translucent blue shape; a frame under construction shows a progress bar.
- Designations draw their own marks on the target: pickaxe (mine), axe or scissors (cut plants), crosshair (hunt), hand or paw (tame), arrow into a box (haul), hammer with a cross (deconstruct), and so on. `get_map_view` and `find_things` report designations by name.

## 3. Letter colours (the envelope stack on the right)

| Colour | RGB | `letterDef` values | Behaviour |
|---|---|---|---|
| Red | 204, 115, 115 | `ThreatBig`, `NewQuest_ThreatBig` and other ThreatBig-family letters | Flashes fast and bounces |
| Orange | 204, 155, 125 | `ThreatSmall` | Flashes and bounces |
| Yellow | 204, 196, 135 | `NegativeEvent`, `Death`, `RitualOutcomeNegative` | Flashes slowly |
| Grey | 175, 176, 185 | `NeutralEvent`, `BundleLetter` | Rare flash |
| Light blue | 120, 176, 216 | `PositiveEvent`, `NewQuest`, `EntityDiscovered`, `RelicHuntInstallationFound`, `RitualOutcomePositive` | Rare flash |
| Deeper blue | 95, 151, 191 | Choice letters: `AcceptJoiner`, `AcceptVisitors`, `AcceptCreepJoiner`, `ChoosePawn`, `RansomDemand`, `BetrayVisitors`, `GameEnded` | No flash; waits for an answer |

Letters of defs not listed here inherit one of these colours from their parent def. What each def means, which ones pause the game and which wait for `answer_letter` is in `feed-letters.md`.

## 4. Alerts (the list at the lower right)

- Alerts are text lines, most important at the top. The class name is the feed's `alert` field; see `feed-alerts.md`.
- A Critical alert has a pulsing red background. High and Medium alerts have no background in the base class; the difference the player notices is that High and Critical alerts bounce in and ring a bell when they start.
- A few alerts draw their own background (for example the mech threat and undercave instability alerts).
- Clicking an alert jumps the camera to its culprits; the feed's `culprits` field carries the same targets.

## 5. Text colours in messages, tooltips and lists

| Colour | Hex | Used for |
|---|---|---|
| Bright green | 00ff00 | An allied faction's name or relation |
| Sky blue | 00bfff | A neutral faction's name or relation |
| Red | readable red | A hostile faction's name or relation; also severe health states |
| Gold, orange, red | | Mood break risk thresholds: minor, major, extreme, in that order |

Health tab:

| Colour | RGB | Meaning |
|---|---|---|
| Soft green | 153, 204, 166 | Good condition |
| Yellow | 230, 179, 0 | Slightly impaired |
| Orange | 230, 89, 0 | Impaired |
| Red | readable red | Severe or life-threatening |
| Pink-magenta label | 255, 0, 128 | Drug-related hediffs: highs, tolerance, addiction, overdose (see `drugs.md`) |

Individual hediff label colours are set per hediff in the data (`get_def` shows `defaultLabelColor` where present); bad conditions are generally shown in warmer colours and neutral or good ones in white or grey (unverified as a rule).

## 6. Schedule (timetable) colours

| Assignment defName | Label | Colour | RGB |
|---|---|---|---|
| `Anything` | anything | Grey | 114, 114, 114 |
| `Work` | work | Olive yellow | 133, 133, 61 |
| `Joy` | recreation | Purple | 115, 74, 138 |
| `Sleep` | sleep | Dark blue | 51, 51, 127 |
| `Meditate` (Royalty) | meditate | Green | 85, 185, 85 |

What each assignment makes a pawn do is in `work-and-bills.md`.

## 7. Time, speed and dates

| Unit | Ticks | Notes |
|---|---|---|
| 1 real second at speed 1 | 60 | |
| 1 game hour | 2,500 | About 42 real seconds at speed 1 |
| 1 day | 60,000 | 24 hours; about 16.7 real minutes at speed 1 |
| 1 quadrum (also 1 season) | 900,000 | 15 days |
| 1 year | 3,600,000 | 60 days, 4 quadrums |

- Quadrums in order: Aprimay, Jugust, Septober, Decembary. Dates read like "5th of Jugust, 5503". The default starting year is 5500.
- Which season a quadrum is depends on the hemisphere and latitude: in the north Aprimay is spring; near the equator and poles the game uses permanent summer or permanent winter. `get_environment` reports the season.
- A new game starts at hour 6.
- Local time depends on longitude (time zones 15 degrees wide), so two maps can show different hours at the same tick.
- Speed buttons: paused 0x, normal 1x, fast 3x. Superfast is faster again (6x in ordinary play; the exact value and the conditions for the still higher rate are unverified). The game forces normal speed for a short time when a threat appears (unverified detail). RimMCP sets speed with `set_game_speed` and advances with `advance_time`.
- Ticks only pass on the game clock; a paused game has no ticks, so durations in this reference do not elapse while paused.

## 8. Need bars and mood

- Each need is a bar from 0 to 100%. Small marks on the bar are the thresholds at which the need changes category (hungry, tired, withdrawal at 10% for chemical needs and so on); the values are in `needs-mood.md`.
- On the mood bar the three marks are the mental break thresholds; the bar's current level against them is the "break risk". The colonist bar tints a portrait's background by the same risk level in gold, orange and red.
- A small arrow on a bar shows the direction the need is moving.

## 9. Things the player may call by sight

| What the player says | What it is |
|---|---|
| "The envelope is flashing" | An unread letter; colour table above |
| "Red text bottom right" | A critical alert |
| "Yellow name" | Prisoner (pale yellow-orange) or slave (mustard) |
| "Blue name" | Wild animal, visitor, trader, ally or other non-hostile outsider |
| "Red name" | Hostile, a rebelling slave, or an uncontrolled colony mech |
| "Pink name" | Wild man (pale pink) or a berserk or manhunting pawn (magenta-red) |
| "Green name" | A binge or fire-starting spree |
| "Purple name" | Jailbreaker, corpse obsession, entity liberator, slave rebellion state or conversion crisis |
| "Orange name" | Social fight, tantrum, insulting spree, slaughterer |
| "Red X on my stuff" | Forbidden |
| "Lightning symbol on the bench" | No power reaching it |
| "Wrench on the cooler" | Broken down: needs a component |

## Left out

- Exact icon artwork and screen positions; the descriptions of icon shapes are approximate.
- Colours of zones and areas (chosen per zone, and changeable by the player), plan colours (`list_plans` reports them), overlay heat maps (temperature, beauty, fertility) and the wealth graph.
- Quality label colours, faction colours on the world map, and ideoligion colours, which are per-faction or per-ideoligion data.
- Royal title styling of names (Royalty): titles are shown as a prefix in the name rather than by colour (unverified).
- Interface text itself, which the game supplies at run time and RimMCP passes through in labels.
