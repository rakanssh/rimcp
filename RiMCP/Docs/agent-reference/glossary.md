# Glossary: reply fields, needs, capacities, skills, work types, traits and other identifiers

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

This page maps the identifiers in RimMCP replies to plain meaning, one line each, and points to the file that holds the rules. Three longer lists have their own pages: glossary-jobs.md (job defNames, group jobs, duties), glossary-hediffs.md (health conditions) and glossary-thoughts.md (mood thoughts).

DLC tags: [R] Royalty, [I] Ideology, [B] Biotech, [A] Anomaly, [O] Odyssey; no tag means Core. For any defName not listed, `get_def` gives its data and `search_defs` finds a defName from a word of its label.

## 1. Where each kind of identifier appears

| Reply field (tool) | Holds | Explained in |
|---|---|---|
| `kind` (`list_pawns`, `list_threats`) | RimMCP's own class of a pawn: `colonist`, `prisoner`, `slave`, `guest`, `animal`, `hostile`, `manhunter`, `humanlike`, `other` | Section 11 |
| `mentalState` (`get_pawn`, `list_threats`, watch field) | MentalStateDef defName, or null / `none` | mental-states.md |
| `breakRisk` (watch field) | `none`, `minor`, `major`, `extreme` | needs-mood.md |
| `currentJob.defName`, `job` (watch field) | JobDef defName | glossary-jobs.md |
| `lordJob` (visitor and raider groups) | Class name of the group job | glossary-jobs.md |
| `needs[].defName` (`get_pawn`) | NeedDef | Section 2; needs-mood.md |
| mood `minor`, `major`, `extreme`, `base`, `thoughtsTotal` | Break thresholds and mood parts | needs-mood.md |
| thoughts `defName`, `moodOffset`, `endsInTicks`, `precept` | ThoughtDef, its mood value, time left, the ideoligion precept behind it | glossary-thoughts.md; ideology.md |
| `health.hediffs[].defName`, `severity`, `part` | HediffDef | glossary-hediffs.md; health.md |
| capacities `defName`, `level`, `minForCapable`, `loweredBy` | PawnCapacityDef | Section 3; health.md |
| `pain`, `painShockThreshold`, `consciousness`, `moving` | Downed-rule inputs | health.md |
| skills `defName`, `level`, `passion` | SkillDef | Section 4 |
| work `workTypes`, `priorities`, `workOrder`, `urgentFirst` (`list_work`) | WorkTypeDef | Section 5; work-and-bills.md |
| `schedule`, `timeAssignments` | TimeAssignmentDef per hour | Section 9; work-and-bills.md |
| `medicalCare` | Medical care level | Section 12; medical.md |
| `hostilityResponse` | `Ignore`, `Attack`, `Flee` | Section 12; combat-threats.md |
| `prisonerInteraction`, `slaveInteraction`, `resistance`, `will`, `recruitable` | Interaction mode defNames and prisoner numbers | Section 11; prisoners.md |
| `policies` (`apparel`, `food`, `drug`, `reading`) | Policy names set on the Assign tab | drugs.md for drug policies |
| traits | TraitDef defName and degree label | Section 6 |
| stats | StatDef defName | Section 7 |
| `weather` (`get_environment`) | WeatherDef | Section 8 |
| roof layer of `get_map_view` | `-` none, `b` built, `r` thin rock, `R` overhead mountain | Section 8 |
| designations layer of `get_map_view`; `designate` | Order kinds | Section 10 |
| `quality` | Quality category | Section 13; storage-and-rot.md |
| bill `repeatModeDefName`, `storeModeDefName`, state, blockers | Bill mode defs | work-and-bills.md |
| feed `letterDef`, `alert`, `messageType` | LetterDef, Alert class, MessageTypeDef | feed-letters.md, feed-alerts.md, feed-messages.md |
| `tick`, `endsInTicks`, hours fields | Time | Section 14 |

## 2. Needs (NeedDef)

Fall rates, thresholds and effects are in needs-mood.md; chemical needs are in drugs.md.

| defName | Shown as | Who has it | Meaning |
|---|---|---|---|
| `Mood` | mood | Humanlikes | Sum of thoughts; below the break thresholds the pawn risks a mental break. |
| `Food` | food | Almost everything alive | Hunger. Empty leads to malnutrition. |
| `Rest` | sleep | Humanlikes, animals | Tiredness. Empty leads to collapse. |
| `Joy` | recreation | Colonists | Recreation. The defName is `Joy`, the label is "recreation". |
| `Beauty` | beauty | Colonists | Beauty of surroundings, averaged over time. |
| `Comfort` | comfort | Colonists | Comfort of furniture used recently. |
| `Outdoors` | outdoors | Colonists | Time spent under open sky; falls indoors, fastest under mountain roof. |
| `Indoors` | indoors | Only pawns with a trait, gene or hediff that grants it (for example `Undergrounder`) | The reverse of Outdoors. |
| `RoomSize` | room size | Colonists | Space of the room the pawn is in. |
| `DrugDesire` | chemical | Pawns with chemical interest or fascination | Wants any recreational drug now and then. |
| `Chemical_Alcohol` | alcohol | Addicted pawns | Addiction need; empty means withdrawal. Same pattern for the next six. |
| `Chemical_Ambrosia` | ambrosia | Addicted pawns | |
| `Chemical_GoJuice` | go-juice | Addicted pawns | |
| `Chemical_Luciferium` | luciferium | Addicted pawns | Withdrawal is fatal. |
| `Chemical_Psychite` | psychite | Addicted pawns | Flake, yayo and psychite tea share it. |
| `Chemical_Smokeleaf` | smokeleaf | Addicted pawns | |
| `Chemical_WakeUp` | wake-up | Addicted pawns | |
| `Authority` [R] | (no label) | Nobody in normal play | Defined but not shown; treat as unused (unverified). |
| `Suppression` [I] | suppression | Slaves | Low suppression raises rebellion risk. See prisoners.md. |
| `Deathrest` [B] | deathrest | Pawns with the deathrest gene | Must deathrest before it empties. See biotech.md. |
| `KillThirst` [B] | kill satiety | Pawns with the kill thirst gene | Refilled by killing in melee; empty risks a murderous state. |
| `Learning` [B] | learning | Children | Filled by learning activities; drives growth points. |
| `Play` [B] | play | Babies | Filled by adults playing with the baby. |
| `MechEnergy` [B] | energy | Colony mechanoids | Battery; recharged at a charger. |

Biotech genes can add chemical-dependency needs and hemogen is a gene resource, not a need; see biotech.md.

## 3. Capacities (PawnCapacityDef)

Levels are fractions of normal (1.0 = 100%). Rules and numbers are in health.md.

| defName | Shown as | Zero means | Main things it gates |
|---|---|---|---|
| `Consciousness` | consciousness | Death (flesh and mechs) | Scales almost every other capacity; low values down the pawn. |
| `Moving` | moving | Cannot walk; at 15% or less the pawn is incapable of moving and is downed | Move speed. |
| `Manipulation` | manipulation | Cannot do hand work | Work speeds, melee, tending, construction. |
| `Talking` | talking | Cannot do social work | Social, recruiting, trading, taming. |
| `Eating` | eating | Must be fed | Eating speed. |
| `Sight` | sight | Blind | Shooting, melee, most work speeds, tend quality. |
| `Hearing` | hearing | Deaf | Social and animal handling stats. |
| `Breathing` | breathing | Death (flesh) | Move speed; rest. |
| `BloodFiltration` | blood filtration | Death | Immunity gain speed. |
| `BloodPumping` | blood pumping | Death | Move speed and consciousness. |
| `Metabolism` | digestion | Death (flesh) | Hunger and rest rates. The defName is `Metabolism`, the label is "digestion". |

## 4. Skills (SkillDef)

Levels 0 to 20. `passion` is none, minor or major and speeds learning. A skill the pawn's backstory or traits disable has no level.

| defName | Used for |
|---|---|
| `Shooting` | Ranged accuracy; hunting. Disabled for pawns incapable of violence. |
| `Melee` | Melee hit and dodge chance. Disabled for pawns incapable of violence. |
| `Construction` | Building, repair, smoothing, breakdown fixes. |
| `Mining` | Mining speed and yield. |
| `Cooking` | Meals, butchering, brewing, drug cooking speed, food poisoning chance. |
| `Plants` | Sowing, harvesting, cutting. |
| `Animals` | Taming, training, gathering, hunting stealth, fishing [O]. |
| `Crafting` | Smithing, tailoring, crafting benches. |
| `Artistic` | Sculptures and their quality. |
| `Medicine` | Tend quality, surgery success. |
| `Social` | Trade prices, recruiting, converting, arrests, social impact. |
| `Intellectual` | Research, dark study [A], hacking. |

## 5. Work types (WorkTypeDef)

Column order, coverage and child age limits are in work-and-bills.md. The defName is what `set_pawn_work_priority` takes.

| defName | Column label | Note on the name |
|---|---|---|
| `Firefighter` | firefight | |
| `Patient` | patient | Being treated, not treating. |
| `Doctor` | doctor | |
| `PatientBedRest` | bed rest | |
| `Childcare` [B] | childcare | |
| `BasicWorker` | basic | Flicking, opening, small one-off chores. |
| `Warden` | warden | |
| `Handling` | handle | Animals. |
| `Cooking` | cook | Includes butchering and brewing. |
| `Hunting` | hunt | |
| `Construction` | construct | Includes repair and deconstruct. |
| `Growing` | grow | Sowing and harvesting crops. |
| `Mining` | mine | |
| `PlantCutting` | plant cut | Trees and wild plants. |
| `Smithing` | smith | Weapons, machining, fabrication. |
| `Tailoring` | tailor | |
| `Art` | art | |
| `Crafting` | craft | Stonecutting, smelting, drugs, crafting spot. |
| `Fishing` [O] | fish | |
| `Hauling` | haul | |
| `Cleaning` | clean | |
| `DarkStudy` [A] | dark study | |
| `Research` | research | |

## 6. Traits that change orders or risk (TraitDef)

A trait with degrees has one defName and several labels; replies give the degree's label. 51 TraitDefs exist (Core 43, Biotech 2, Anomaly 6); purely social or cosmetic ones are at the end.

| defName | Degree labels | Effect that matters |
|---|---|---|
| `Nerves` | iron-willed, steadfast, nervous, volatile | Shifts all three break thresholds: -18, -9, +8, +15 points of mood. |
| `Neurotic` | neurotic, very neurotic | Work speed +20% / +40%; break thresholds +8 / +14. |
| `TooSmart` | too smart | Learns 75% faster; break thresholds +12. |
| `NaturalMood` | sanguine, optimist, pessimist, depressive | Permanent mood bonus or penalty (values under the thought in glossary-thoughts.md). |
| `Pyromaniac` | pyromaniac | Will not firefight. Its only mood break is a fire-starting spree, and it also starts one at random whatever its mood. |
| `Gourmand` | gourmand | Hunger 50% faster. Its only mood break is a food binge, and it binges at random. |
| `DrugDesire` | chemical fascination, chemical interest, teetotaler | Interest and fascination add a need for drugs and drug binges; a teetotaler never drug-binges and dislikes taking drugs. See drugs.md. |
| `Industriousness` | industrious, hard worker, lazy, slothful | Work speed +35%, +20%, -20%, -35%. |
| `SpeedOffset` | slowpoke, fast walker, jogger | Move speed -0.2, +0.2, +0.4 cells per second. |
| `Tough` | tough | Takes half damage. |
| `Delicate` [B] | delicate | Takes 15% more damage. |
| `Wimp` | wimp | Pain shock threshold lowered by 50 points: downed by little pain. Keep out of fights. |
| `Nimble` | nimble | +15 melee dodge; springs traps one tenth as often. |
| `Brawler` | brawler | Better melee hit chance; unhappy holding a ranged weapon. Give a melee weapon. |
| `ShootingAccuracy` | careful shooter, trigger-happy | Slower aim with better accuracy, or faster aim with worse. |
| `Bloodlust` | bloodlust | Social fights 4 times as likely; enjoys kills and is not upset by corpses or harvested organs. |
| `Psychopath` | psychopath | No mood loss from deaths, executions, organ harvesting or selling prisoners. |
| `Cannibal` | cannibal | Likes human meat instead of being upset by it. |
| `Kind` | kind | Never insults; no effect on orders. |
| `Abrasive` | abrasive | Insults more; more social fights around it. |
| `Masochist` | masochist | Mood bonus from pain. |
| `Ascetic` | ascetic | Wants a poor bedroom and plain food; unhappy with an impressive bedroom. Ignore bedroom alerts for it. |
| `Greedy` | greedy | Unhappy without an impressive bedroom. |
| `Jealous` | jealous | Unhappy if another colonist's bedroom is more impressive. |
| `NightOwl` | night owl | Mood bonus awake at night, penalty awake by day; schedule its sleep in daytime (exact hours unverified). |
| `Undergrounder` | undergrounder | No Outdoors need; has the Indoors need instead and likes mountain roofs. |
| `Nudist` | nudist | Mood bonus unclothed, penalty wearing clothes (which apparel slots are exempt: unverified). |
| `BodyPurist` | body purist | Mood penalty for each artificial part on itself. Do not install bionics. |
| `Transhumanist` | body modder | Mood bonus for artificial parts, penalty with none. |
| `QuickSleeper` | quick sleeper | Rests 50% faster. |
| `FastLearner`, `SlowLearner` | fast learner, slow learner | Learning +75% / -75%. |
| `GreatMemory` | great memory | Skills decay more slowly. |
| `Immunity` | super-immune, sickly | Immunity gain +30%; or catches a random disease about every 30 days. |
| `PsychicSensitivity` | psychically hypersensitive, sensitive, dull, deaf | Psychic sensitivity +80%, +40%, -50%, -100%. Scales psychic drones, soothes and psycasts; deaf pawns are immune and cannot use psycasts. |
| `TorturedArtist` | tortured artist | After a mental break, a 50% chance of a creativity inspiration. |
| `Beauty` | beautiful, pretty, ugly, staggeringly ugly | Others' opinion of the pawn. |
| `Recluse` [B] | recluse | Happier in a small colony, unhappy in a crowded one. |
| `Occultist` [A] | occultist | Studies entities faster. |
| `VoidFascination` [A] | void fascination | Not upset by entities; its only mood break is freeing a contained entity, and it tries at random. Keep it away from containment. |
| `BodyMastery` [A] | body mastery | No Food, Rest or Comfort needs. |
| `Joyous` [A], `PerfectMemory` [A], `Disturbing` [A] | | Mood aura for others; no skill decay; unsettles others. Mostly on creepjoiners. |

Left out as not changing orders: `Gay`, `Bisexual`, `Asexual`, `DislikesMen`, `DislikesWomen`, `AnnoyingVoice`, `CreepyBreathing`. The exact mood values of the mood traits are (unverified) here; read them from the trait's thought with `get_def`.

## 7. Stats commonly returned (StatDef)

Values per skill level for the work stats are in work-and-bills.md.

| defName | Meaning |
|---|---|
| `MoveSpeed` | Cells per second on clear ground. |
| `WorkSpeedGlobal` | Multiplier on nearly all work. |
| `GeneralLaborSpeed` | Unskilled bench work speed. |
| `ConstructionSpeed`, `ConstructSuccessChance` | Building speed; chance a build does not fail. |
| `FixBrokenDownBuildingSuccessChance` | Chance a breakdown fix works. |
| `MiningSpeed`, `MiningYield` | Mining speed; share of ore obtained. |
| `PlantWorkSpeed`, `PlantHarvestYield` | Plant work speed; chance a harvest succeeds. |
| `AnimalGatherYield`, `TameAnimalChance`, `TrainAnimalChance` | Milking and shearing yield; base tame and train chances. |
| `CookSpeed`, `FoodPoisonChance`, `ButcheryFleshEfficiency`, `DrugCookingSpeed` | Cooking outputs. |
| `ResearchSpeed` | Research points per unit of work. |
| `MedicalTendQuality`, `MedicalTendSpeed`, `MedicalSurgerySuccessChance` | Doctor stats; see medical.md. |
| `NegotiationAbility`, `SocialImpact`, `TradePriceImprovement`, `ArrestSuccessChance` | Social stats; see prisoners.md and research-trade-goodwill.md. |
| `ShootingAccuracyPawn`, `AimingDelayFactor`, `MeleeHitChance`, `MeleeDodgeChance` | Combat stats; see combat-threats.md. |
| `IncomingDamageFactor` | Multiplier on damage taken. |
| `PainShockThreshold` | Pain level that downs the pawn (default 80%). |
| `MentalBreakThreshold` | Offset applied to the break thresholds. |
| `PsychicSensitivity` | Multiplier on psychic effects. |
| `ImmunityGainSpeed` | How fast immunity rises against a disease. |
| `RestRateMultiplier` | How fast rest refills while sleeping. |
| `GlobalLearningFactor` | Skill learning speed. |
| `CarryingCapacity` | Mass a pawn carries by hand per trip. |
| `ComfyTemperatureMin`, `ComfyTemperatureMax` | Comfortable temperature range with current apparel; see health.md. |
| `PawnBeauty` | How attractive others find the pawn. |
| `Wildness`, `MinimumHandlingSkill` | Animal stats: how hard to tame and keep tame; Animals skill needed. |
| `PawnTrapSpringChance` | Chance the pawn sets off a trap it walks over. |
| `MarketValue`, `Mass`, `MaxHitPoints`, `Beauty`, `Cleanliness`, `Flammability` | Thing stats seen on items and buildings. |

Every defName in this table exists in the 1.7 stat data; the one-line meanings of the thing stats and combat stats are summaries, with the rules in the files named.

## 8. Weather and roofs

Multipliers are from the weather data; blank means no change. Weathers marked rain put out fires and can short out unroofed electrics (see power.md).

| WeatherDef | Label | Shooting accuracy | Move speed | Rain or snow | Wind | Note |
|---|---|---|---|---|---|---|
| `Clear` | clear | | | | | |
| `Fog` | fog | x0.5 | | | x0.5 | Low wind: turbines produce little. |
| `Rain` | rain | x0.8 | x0.9 | rain | x1.5 | Needs 0 C or warmer. |
| `FoggyRain` | foggy rain | x0.5 | x0.9 | rain | x1.5 | |
| `RainyThunderstorm` | rainy thunderstorm | x0.8 | x0.8 | rain | x1.5 | Lightning (unverified strike rate). |
| `DryThunderstorm` | dry thunderstorm | | | none | x1.5 | Lightning with no rain: fire risk (unverified strike rate). |
| `SnowGentle` | gentle snow | x0.8 | | snow | x1.5 | Below about 0 C. |
| `SnowHard` | hard snow | x0.8 | x0.8 | heavy snow | x1.5 | Higher snow rate than gentle snow. |
| `Underground` | underground | | | | | Weather of cave and underground maps. |
| `BloodRain` [A] | blood rain | x0.5 | x0.9 | rain | | See anomaly.md. |
| `UnnaturalFog` [A] | death pall | x0.8 | | | x0.5 | See anomaly.md. |
| `GrayPall` [A] | gray pall | x0.8 | | | x0.5 | |
| `UnnaturalDarkness_Stage1`, `UnnaturalDarkness_Stage2` [A] | (unnatural darkness) | | | | | See anomaly.md. |
| `Undercave`, `MetalHell` [A] | undercave, metal hell | | | | | Weather of special Anomaly maps. |
| `Windy` [O] | windy | | x0.9 | | x1.5 | |
| `ToxRain` [O] | tox rain | x0.8 | x0.9 | rain | x1.5 | Toxic; keep pawns under a roof (effect details unverified). |
| `Sandstorm` [O] | sandstorm | x0.8 | x0.8 | | x1.5 | 10 C or warmer. |
| `BlindFog` [O] | blind fog | x0.5 | | | x0.5 | |
| `Overcast` [O] | overcast | | | | | |
| `Blizzard` [O] | blizzard | x0.7 | x0.7 | heavy snow | x1.5 | |
| `TorrentialRain` [O] | torrential rain | x0.75 | x0.8 | rain | x1.5 | |
| `Orbit` [O] | orbit | | | | | Weather of space maps. |

Roofs (RoofDef):

| defName | Label | Map view symbol | Meaning |
|---|---|---|---|
| (none) | unroofed | `-` | Open sky: rain, snow and sunlight reach the cell. |
| `RoofConstructed` | constructed roof | `b` | Built by colonists; can be removed. Collapses if too far from a supporting wall or column (distance unverified). |
| `RoofRockThin` | rock roof (thin) | `r` | Natural; can be removed. |
| `RoofRockThick` | overhead mountain | `R` | Natural and thick; cannot be removed by a roof area; infestations spawn under it (see combat-threats.md). What it stops from above is covered in combat-threats.md. |
| `VoidmetalRoof` [A] | void metal ceiling | `R` | Thick natural roof of Anomaly structures. |

## 9. Timetable assignments (TimeAssignmentDef)

`Anything`, `Work`, `Joy` (label "recreation"), `Sleep`, `Meditate` [R]. What each does to job choice is in work-and-bills.md.

## 10. Designations (orders placed on the map)

DesignationDef defNames in the game data, with the kind of target. `designate` takes RimMCP's own action names; the map view groups them into the symbols shown.

| defName | Target | Meaning | Map view |
|---|---|---|---|
| `Mine`, `MineVein` | cell | Dig out rock or ore; the vein kind spreads along the ore. | `m` |
| `Deconstruct` | building | Take apart for part of its materials. | `d` |
| `Uninstall` | building | Pack into a movable crate. | `o` |
| `CutPlant` | plant | Remove a plant (wood from trees). | `c` |
| `HarvestPlant` | plant | Harvest, or chop a tree for wood. | `h` |
| `ExtractTree` | tree | Dig a tree up to replant elsewhere. | `o` |
| `Hunt`, `Tame`, `Slaughter`, `ReleaseAnimalToWild` | animal | Animal orders. | `a` |
| `Haul` | item | Haul something not normally haulable (chunks) to storage. | `u` |
| `Strip` | pawn or corpse | Take off its apparel and gear. | `x` |
| `SmoothFloor`, `SmoothWall` | cell | Smooth natural stone. | `s` |
| `RemoveFloor`, `RemoveFoundation` | cell | Take up built flooring; remove a foundation. | `f` |
| `PaintBuilding`, `PaintFloor`, `RemovePaintBuilding`, `RemovePaintFloor` | building or cell | Painting orders (need dye). | `o` |
| `Flick` | building | Switch on or off; needs a colonist to walk there. | `o` |
| `Open` | container | Open a casket or crate. | `o` |
| `EjectFuel` | building | Remove fuel from it. | `o` |
| `ExtractSkull` | corpse | Take the skull. | `o` |
| `FillIn` | pit or hole | Fill in a pit or hole (which ones: unverified). | `o` |
| `Plan` | cell | A planning mark with no effect on pawns. | (plans are read with `list_plans`) |

Forbidding is not a designation: it is a flag on the item or door.

## 11. Pawn status values

RimMCP `kind`:

| Value | Meaning |
|---|---|
| `colonist` | A free member of the player's faction. |
| `prisoner` | Held by the colony; see prisoners.md. |
| `slave` [I] | Enslaved colony member; works, cannot be drafted for everything a colonist can. |
| `guest` | Of another faction and not hostile: visitor, trader, quest lodger, rescued patient. Harming them costs goodwill. |
| `animal` | Any animal; the faction says whether it is tame. |
| `hostile` | Hostile to the colony. |
| `manhunter` | An animal in a manhunter state. |
| `humanlike`, `other`, `unknown` | Fallbacks when none of the above applies. |

The game's own guest status has three values: `Guest`, `Prisoner`, `Slave`.

Prisoner interaction modes (PrisonerInteractionModeDef; rules in prisoners.md):

| defName | Label | Meaning |
|---|---|---|
| `MaintainOnly` | maintain only | Feed and tend, no talks. |
| `ReduceResistance` | reduce resistance only | Talks lower resistance; no recruit attempt at zero. |
| `AttemptRecruit` | recruit | Lower resistance, then recruit. |
| `Convert` [I] | convert | Wardens of the colony ideoligion wear down certainty. |
| `ReduceWill` [I] | reduce will only | Lower will without enslaving. |
| `Enslave` [I] | enslave | Lower will, then enslave. |
| `Bloodfeed` [B] | bloodfeed | Kept as a blood source for bloodfeeders. |
| `HemogenFarm` [B] | hemogen farm | Hemogen packs are extracted when safe. |
| `Study` [A], `Interrogate` [A] | study, interrogate | Anomaly-related questioning or study of a prisoner; see anomaly.md. |
| `Release` | release | A warden walks the prisoner out. |
| `Execution` | execute | A warden kills the prisoner. |

Slave interaction modes (SlaveInteractionModeDef, [I]): `NoInteraction`, `Suppress`, `Imprison` (back to prisoner), `Emancipate` (free as colonist), `Execute`.

## 12. Assign-tab enumerations

Hostility response (what an undrafted pawn does when an enemy is near):

| Value | Meaning |
|---|---|
| `Ignore` | Keeps working. |
| `Attack` | Fights back if armed. |
| `Flee` | Runs from threats. Which mode is the default, and the limits for pawns incapable of violence, are (unverified). |

Medical care (the best medicine a doctor may use on this pawn; potency in medical.md):

| Value | Meaning |
|---|---|
| `NoCare` | Not tended at all. |
| `NoMeds` | Tended without medicine. |
| `HerbalOrWorse` | Herbal medicine at most. |
| `NormalOrWorse` | Industrial medicine at most. |
| `Best` | Glitterworld medicine allowed. |

## 13. Quality and tech level

Quality categories, worst to best: `Awful`, `Poor`, `Normal`, `Good`, `Excellent`, `Masterwork`, `Legendary`. Quality scales weapon and armour performance, comfort, beauty and market value; see storage-and-rot.md.

Tech levels, lowest to highest: `Animal`, `Neolithic`, `Medieval`, `Industrial`, `Spacer`, `Ultra`, `Archotech` (plus `Undefined`). A faction's tech level sets research cost multipliers and what its traders carry; see research-trade-goodwill.md.

## 14. Time units

| Unit | Ticks | Note |
|---|---|---|
| 1 second at 1x speed | 60 | Fast speed runs 3 times as many ticks per second (180); superfast runs 6 times (360), or 12 times when nothing is happening in the game. |
| 1 game hour | 2,500 | RimMCP hour fields (`spanHours`, `showedHours`) divide ticks by 2,500. |
| 1 day | 60,000 | 24 hours. |
| 1 quadrum | 900,000 | 15 days: Aprimay, Jugust, Septober, Decembary. |
| 1 year | 3,600,000 | 60 days, four quadrums. |

"MTB" in these files means mean time between events: an event with an MTB of 10 days happens on average once per 10 days, at random.

## 15. Left out

- Job, hediff and thought defNames: their own glossary pages.
- JoyKind, MeditationFocus, RoomRole, TerrainDef and ThingCategory defNames: read them with `search_defs` and `get_def`; placement rules for terrain come back from `check_placement` in words.
- Building toggle names: `get_building` and `list_gizmos` return the labels the game shows.
- Gene, xenotype, precept, ritual, permit and psycast defNames: biotech.md, ideology.md, royalty.md.
