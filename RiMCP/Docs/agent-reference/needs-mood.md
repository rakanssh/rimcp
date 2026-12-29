# Needs and mood: food, rest, recreation, the other needs, mood and break risk

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day. Need levels are 0..1 (shown as percent). Need names are the NeedDef defNames `get_pawn` returns.

Related files: what a mental break does is in mental-states.md; malnutrition, pain and temperature hediffs in health.md; chemical needs and drug policies in drugs.md.

## 1. All needs at a glance

| NeedDef | DLC | Who has it | Falls | Empty means |
|---|---|---|---|---|
| `Food` | Core | Everything that eats | 1.6 nutrition/day for an adult human | Starving: `Malnutrition` grows |
| `Rest` | Core | Everything that sleeps | 0.95/day awake | Exhausted: collapses asleep at random |
| `Joy` (recreation) | Core | Adult free colonists only; not prisoners or slaves | 0.6/day awake | Mood -20 |
| `Mood` | Core | Humanlikes | Follows thoughts | Mental breaks (section 6) |
| `Beauty` | Core | Colonists and prisoners | Follows surroundings | Mood -15 |
| `Comfort` | Core | Colonists and prisoners | Follows furniture in use | Mood -3 |
| `Outdoors` | Core | Colonists and prisoners | Falls under a roof, rises outside | Mood -1..-9 |
| `Indoors` | Core | Only pawns with a trait, gene or hediff that asks for it (undergrounder type) | Falls outdoors | Mood -1..-8 |
| `RoomSize` (space) | Core | Colonists and prisoners | Follows open space nearby | Mood -10 |
| `DrugDesire` | Core | Only pawns with chemical interest or fascination | 0.071/day | Mood down to -6 / -12 |
| `Chemical_*` | Core | Only while addicted | drugs.md | Withdrawal |
| `Authority` | Royalty | Def present in the data; whether any pawn still gets it in 1.7 is (unverified) | | |
| `Suppression` | Ideology | Slaves only | By slave traits and gear | Rebellion risk rises |
| `Deathrest` | Biotech | Pawns with the deathrest gene | 1/30 per day | `DeathrestExhaustion` |
| `KillThirst` | Biotech | Pawns with the kill-thirst gene, age 13+ | 1/30 per day | Mood penalty |
| `Learning` | Biotech | Children | 0.18/day | Mood -20, slower growth |
| `Play` | Biotech | Babies | See section 5 | Mood -20 |
| `MechEnergy` | Biotech | Mechanoids of the colony | 10/day working, 3/day idle (of 100) | Shuts down to self-charge |

Common freezes: `Mood`, `Joy`, `Beauty`, `Outdoors`, `Indoors`, `RoomSize` and `DrugDesire` do not change while the pawn sleeps; `Joy` also not during a mental state. All needs are frozen for a pawn in suspension (cryptosleep).

## 2. Food

- Hunger: an adult human loses 1.6 nutrition per day while fed. Maximum is the `MaxNutrition` stat (1.0 for an adult human), so a full bar lasts well under a day of comfort.
- Categories for an omnivore or carnivore (the "want to eat" point is 30% for these diets, 40% for egg eaters, 45% for herbivores and tree eaters):

| Category | Level | Hunger rate | Thought `NeedFood` |
|---|---|---|---|
| Fed | 24% and up | x1 | none |
| Hungry | under 24% | x0.5 | -6 |
| Urgently hungry | under 12% | x0.25 | -12 |
| Starving | 0 | x0 | -20 and worse with malnutrition: -26, -32, -38, -44 |

- From a full bar: about 11.4 hours to hungry, 15 hours to urgently hungry, 22 hours to starving.
- Hunger rate multipliers: life stage, trait Gourmand x1.5, hediff stages (malnutrition itself adds 50-60%, `GutWorms` +100%, pregnancy +10/30/50%, smokeleaf high +30%, go-juice withdrawal +50%), bed hunger factor, lactating.
- Starving: `Malnutrition` grows 0.453 per day (a fixed per-pawn factor of 0.8..1.2 applies), and shrinks at the same rate whenever the pawn is not starving. Death at 100%: about 2.2 days of continuous starvation (1.8 to 2.8), so roughly 3 days from a full stomach.
- `Malnutrition` stages: trivial (consciousness -5), 20% minor (-10), 40% moderate (-20), 60% severe (-30), 80% extreme (unconscious, life-threatening). It also multiplies social fight chance by 1.5..3.
- Other effects of hunger: urgently hungry x0.9 and starving x0.7 immunity gain; wounds do not heal at all while starving.
- The Low food alert, and RimMCP's `lowFood` stop condition, use 4 nutrition per colonist in storage.

Nutrition (use `get_def` for any food's `Nutrition` stat): simple meal, nutrient paste meal and packaged survival meal 0.9 each; pemmican and kibble 0.05 per unit; baby food 0.05; hemogen pack 0.1. Fine and lavish meals: (unverified), read the def.

Food choice: pawns pick by the food's preferability class and distance, within their food policy; ideoligion and traits change what is acceptable. (Exact scoring unverified.) A pawn will eat worse food rather than starve.

Ingestion thoughts that change decisions (all last 1 day):

| Thought | Mood | When |
|---|---|---|
| `AteLavishMeal` | +12 | |
| `AteFineMeal` | +5 | |
| `AteNutrientPasteMeal` | -4 | |
| `AteRawFood` | -7 | Raw meat or raw vegetables that are marked as disliked raw |
| `AteKibble` | -12 | Humans eating animal feed |
| `AteCorpse` | -12 | Eating directly from a corpse |
| `AteRottenFood` | -10 | |
| `AteInsectMeatDirect` / `AteInsectMeatAsIngredient` | -6 / -3 | |
| `AteHumanlikeMeatDirect` / `AteHumanlikeMeatAsIngredient` | -20 / -15 | Cannibal traits and precepts invert these |
| `AteWithoutTable` | -3 | No reachable table and chair close enough when the meal was eaten |
| `AteInImpressiveDiningRoom` | +2..+8 | By room impressiveness |

Food poisoning is in health.md.

## 3. Rest

| Category | Level | Fall rate | Thought `NeedRest` | Immunity gain |
|---|---|---|---|---|
| Rested | 28% and up | 0.95/day | none | x1 |
| Tired | under 28% | x0.7 | -6 | x0.96 |
| Very tired | under 14% | x0.3 | -12 | x0.92 |
| Exhausted | under 1% | x0.6 | -18 | x0.8 |

- From full: about 18 hours awake to tired, about 27 hours to exhausted.
- Fall rate is multiplied by the `RestFallRateFactor` stat (drug highs lower it, withdrawals and parasites raise it; see drugs.md and health.md).
- Sleeping restores 2.29 per day x the bed's rest effectiveness x the `RestRateMultiplier` stat: a full sleep is 10.5 hours at 100%. Bed 100%, royal-grade bed 105%, bedroll 95%, sleeping spot or the ground 80% (the value used when a bed has no such stat). `RestRateMultiplier` drops with low `BloodPumping`, `Breathing` and `Metabolism`.
- A pawn goes to sleep by itself below 75% during its sleep schedule and wakes at 100%.
- Involuntary collapse: once rest has been at zero for more than 1,000 ticks, the pawn falls asleep where it stands with a mean time of 0.25 days, shortening to 0.125 days after 15,000 ticks at zero, 0.083 after 30,000, and 0.0625 after 45,000. Babies and children have their own age curves on top.
- Sleep thoughts (1 day each): `SleptOnGround` -4, `SleptOutside` -4, `SleptInCold` -4, `SleptInHeat` -4, `SleepDisturbed` -1 (stacks to 3), `SleptInBarracks` -7..+4 by impressiveness, `SleptInBedroom` -2..+8 by impressiveness.

## 4. Recreation (`Joy`)

| Category | Level | Thought `NeedJoy` |
|---|---|---|
| Empty | under 1% | -20 |
| Very low | under 15% | -10 |
| Low | under 30% | -5 |
| Satisfied | under 70% | none |
| High | under 85% | +5 |
| Extreme | 85% and up | +10 |

(The match between the five thought stages and the six categories is by their order; unverified in code.)

- Falls 0.6/day while awake (x0.42 when very low, x0.7 when low; x0.5 while forming a caravan; x the `JoyFallRateFactor` stat).
- Tolerance: each recreation kind (social, meditative, gluttonous, chemical, television, and so on) has its own tolerance. Gaining X joy from a kind adds 0.65 x X tolerance to it, and joy gained from that kind is multiplied by (1 - tolerance). Above 50% tolerance the pawn is bored of that kind and stays bored until tolerance is back under 30%. Tolerance drains per day by the colony's expectation level: 0.18 at extremely low expectations down to 0.07 at sky high.
- Variety: the expectation level also sets how many different kinds must be available before the low-variety alert: 2 (extremely low), 3, 3, 4, 5, 6 (sky high).
- Recreation in an impressive rec room gives `JoyActivityInImpressiveRecRoom` +2..+8.
- Prisoners and slaves have no recreation need; children and babies use `Learning` and `Play` instead.

## 5. The other needs

Seeker needs move toward a target value at a fixed speed instead of draining.

| Need | Target comes from | Speed (rise / fall per hour) | Thought stages |
|---|---|---|---|
| `Beauty` | Beauty of what the pawn can see around it | 0.32 / 0.08 | `NeedBeauty`: under 1% -15, under 15% -10, under 35% -5, neutral to 65%, then +5, +10 from 85%, +15 from 99% |
| `Comfort` | Comfort of the furniture in use; drops when standing or working without a seat | 0.60 / 0.04 | `NeedComfort`: under 10% -3; from 60% +4, 70% +6, 80% +8, 90% +10 |
| `RoomSize` | Open cells within about 8 cells in the same room: 3 cells = 0, 9 = 25%, 16 = 50%, 42 = 71%, 100 = 100%; outdoors counts as full | 0.90 / 0.90 | `NeedRoomSize`: under 1% -10, under 30% -5, from 70% +5 |

- `Outdoors`: rises outside and under no roof, falls indoors, fastest under thick rock roof; changes at one fifth speed in bed; an indoor room with a thin roof cannot push it below 20%. Thought `NeedOutdoors`: -1, -3, -5 (cabin fever), -7, -9 (entombed). (Level thresholds for each stage unverified.) Fix: schedule time outside, or unroofed courtyards.
- `Indoors`: the reverse, for pawns that want a roof. Stages at 80 / 60 / 40 / 20 / 5%: -1, -3, -5, -7, -8.
- `DrugDesire` (trait chemical interest or fascination): falls 0.071/day (faster for fascination and slower when already low); a hard drug restores 0.3, a social drug 0.2. Interest: below 30% -2, 15% -4, 1% -6; above 60% +1, 75% +3. Fascination: below 40% -4, 25% -8, 10% -12; above 70% +3, 85% +6. Unmet desire is also what drives their drug binges.
- `Suppression` (Ideology, slaves): can be raised by a warden while at 70% or lower; below 30% is the critical band. Low suppression raises the chance of a slave rebellion. (Fall rate and rebellion numbers unverified here; see prisoners.md.)
- `Deathrest` (Biotech): full bar lasts 30 days, deathresting restores 20 points a day, alert at 10%, exhaustion hediff at zero (health.md).
- `KillThirst` (Biotech): full bar lasts 30 days; killing someone in melee or at range refills it (unverified which kills count). Thought `KillThirst` scales as it empties.
- `Learning` (Biotech, children): falls 0.18/day. Thought `NeedLearning`: under 1% -20, under 15% -10, under 30% -5, from 70% +5, from 85% +10. Higher learning speeds the growth-tier points that decide growth moments.
- `Play` (Biotech, babies): same thresholds and moods as learning (`NeedPlay`); an adult must play with the baby. (Fall rate per day unverified: the constant is 0.00025 per need interval.)
- `MechEnergy` (Biotech): 0..100. Falls 10/day while working, 3/day idle. Below the recharge threshold set for its control group the mech goes to a recharger; with none available it shuts down and self-charges 1/day until 15.

## 6. Mood and mental break risk

How mood is computed:

- Target mood = 32% base + (sum of all mood thoughts + the difficulty's colonist mood offset) / 100, clamped to 0..100%. A few hediffs replace the base (the mind-numb serum sets it to 90% and cancels all thoughts).
- Actual mood moves toward the target at up to 12 points per hour upward and 8 points per hour downward, and is frozen while asleep. So after a bad event there are hours before the bar reaches the new target: `get_pawn` shows both.
- Stacking: several copies of the same thought count as their average value x (1 + m + m^2 + ...), where m is the thought's stack multiplier (default 0.75), up to its stack limit (default 1).

Break thresholds, as fractions of the `MentalBreakThreshold` stat (default 35%):

| Risk level | Mood below | Default | Mean time to a break while below |
|---|---|---|---|
| Minor | 100% of the stat | 35% | 4 days |
| Major | 57% of the stat | 20% | 0.8 days |
| Extreme | 14% of the stat | 5% | 0.5 days |

- A break can only start after mood has been under the threshold for 2,000 ticks (48 minutes of game time) and at least 15,000 ticks (6 hours) after the pawn recovered from its last mental state.
- The roll is made every 150 ticks, so "mean 0.8 days" means some pawns break within the hour.
- Which break happens is chosen by weight among those of that intensity the pawn can do (mental-states.md).
- Stat modifiers (points added to the 35%): iron-willed -18, steadfast -9, nervous +8, volatile +15, neurotic +8, very neurotic +14, too smart +12; `ScariaInfection` +2..+8; `DuplicateSickness` +4..+14, cube obsession +4, neurosis pulse +8 (Anomaly). The stat is clamped to 1%..50%.
- Catharsis: after a mood-caused break ends the pawn gets `Catharsis`, +40 for 3 days, which usually lifts it clear of the threshold.
- Some hediffs force breaks regardless of mood (`ResurrectionPsychosis`, `PsychicBreakdown`, `LuciferiumAddiction` unmet, withdrawal stages); see health.md and drugs.md.

High mood: an inspiration can start only at 50% mood or more; at 100% mood the mean time is 10 days, longer the closer to 50%.

What an agent can do when a pawn is at risk: remove the largest negative thoughts (`get_pawn` with thoughts lists them by value), raise recreation, give a fine meal or a social drug the policy allows, let it sleep in its own room, and keep it away from corpses. A mood drug shows its effect before use with `get_def` and `pawnId`.

## 7. Expectations

The `Expectations` thought is a standing bonus that shrinks as the colony's wealth grows.

| Level | Map wealth below | Mood | Recreation kinds needed |
|---|---|---|---|
| Extremely low | 15,000 | +30 | 2 |
| Very low | 31,000 | +24 | 3 |
| Low | 81,000 | +18 | 3 |
| Moderate | 182,000 | +12 | 4 |
| High | 308,000 | +6 | 5 |
| Sky high | above | 0 | 6 |
| Noble / Royal | by royal title (Royalty) | -6 / -12 | 6 |
| Elite / Supreme | by ideoligion role (Ideology) | -6 / -12 | 6 |

(Which titles and roles map to the last two rows is unverified here; see royalty.md and ideology.md.) Prisoners and slaves are treated more leniently by the game. (unverified)

## 8. Thoughts that most often decide mood

Value is mood points; "situational" lasts as long as the cause does. Stack limit 1 unless given.

| Thought | Mood | Lasts | Stack | Notes |
|---|---|---|---|---|
| `Expectations` | 0..+30 | situational | | Section 7 |
| `NeedFood`, `NeedRest`, `NeedJoy`, `NeedBeauty`, `NeedComfort`, `NeedOutdoors`, `NeedRoomSize` | see above | situational | | |
| `Pain` | -5 / -10 / -15 / -20 | situational | | At under 15%, 40%, 80% pain, and above |
| `Sick` | -5 | situational | | Any hediff marked as making the pawn sick |
| `EnvironmentCold` / `EnvironmentHot` | -4 / -8 / -12 / -16 | situational | | Under 10, 20, 30 degrees outside the comfortable range, and beyond |
| `EnvironmentDark` | -5 | situational | | Awake in darkness |
| `Naked` | -6 | situational | | |
| `ApparelDamaged` | -3 / -5 | situational | | Worn apparel at low hit points (ratty, tattered) |
| `DeadMansApparel` | -5 / -8 / -11 / -14 | situational | | 1, 2, 3, 4+ tainted items worn |
| `HumanLeatherApparelSad` | -2 / -4 / -6 / -8 | situational | | |
| `SoakingWet` | -3 | 0.1 day | | |
| `ObservedLayingCorpse` | -4 | 0.5 day | 3 | Multiplier 0.5 |
| `ObservedLayingRottingCorpse` | -6 | 0.5 day | 5 | Multiplier 0.5 |
| `KnowColonistDied` | -3 | 6 days | 5 | |
| `PawnWithGoodOpinionDied` | -10 | 20 days | 5 | A friend |
| `BondedAnimalDied` | -8 | 20 days | 5 | |
| Family death thoughts (`MySonDied`, `MyWifeDied` and the rest) | around -20 | long | | Look up the specific def |
| `WitnessedDeathAlly` / `WitnessedDeathFamily` / `WitnessedDeathNonAlly` | -5 / -6 / -3 | 2 / 6 / 1 days | 5 / 1 / 1 | |
| `KnowPrisonerDiedInnocent` | -5 | 6 days | 5 | A prisoner died in the colony's care |
| `KnowGuestExecuted`, `KnowColonistExecuted` | -2 justified, -3 euthanized, -5 executed, -6 organ-murdered | 6 days | 1 / 5 | |
| `KnowGuestOrganHarvested`, `KnowColonistOrganHarvested` | -5 | 8 days | 5 | |
| `MyOrganHarvested` | -30 | 8 days | 5 | |
| `ButcheredHumanlikeCorpse` / `KnowButcheredHumanlikeCorpse` | -6 / -6 | 6 days | 10 / 1 | The butcher / everyone else |
| `ColonistBanished` | -3 | 6 days | 5 | |
| `WasImprisoned` | -6 | 12 days | | A colonist who was arrested |
| `ReleasedHealthyPrisoner` | +2 | 6 days | 5 | |
| `Catharsis` | +40 | 3 days | 5 | After a mental break |
| `AttendedParty` / `AttendedWedding` / `GotMarried` | +8 / +20 / +40 | 10 / 10 / 30 days | 10 / 10 / 1 | |
| `InspirationalSpeech` / `TerribleSpeech` | +10 / -8 | 8 days | 10 | |
| `GotSomeLovin` | +8 | 3 days | 10 | |
| `Nuzzled` | +4 / +6 | 1 day | 3 | |
| `NewColonyOptimism` / `NewColonyHope` | +10 / +5 | 8 days | | Colony start |
| `DefeatedHostileFactionLeader` | +10 | 6 days | 5 | |
| `PsychicDrone` | -12 / -22 / -30 / -40 (soothe +16) | while the condition lasts | | Scaled by gender targeted and psychic sensitivity |
| `PsychicEmanatorSoothe` | +5 | situational | | |
| `HospitalPatientRoomStats` | -4..+6 | situational | | Patient in a hospital room |
| Drug highs and withdrawals | drugs.md | | | |
| `HemogenCraving`, `DeathrestExhaustion` | -10..-20, -12 | situational | | Biotech |
| `GravNausea` | -6 | situational | | Odyssey |

Opinion-only thoughts (no mood): `Insulted` -15, `HadAngeringFight` -22, `RebuffedMyRomanceAttempt` -10, `BrokeUpWithMe` -50, `CheatedOnMe` -70, `DivorcedMe` -70, `Disfigured` -15, `Ugly` -20 / -40. They matter for social fights, recruitment by a specific warden, and romance.

## 9. Left out, and how to look it up

The game has about 920 thought defs across the DLCs; this file covers the ones that commonly move a colonist across a break threshold. Left out: most relationship and family variants, ideoligion precept thoughts (hundreds, one set per precept; see ideology.md), royal title demands, trait-specific versions (cannibal, bloodlust, ascetic, masochist, night owl and so on), ritual outcomes, and Anomaly event thoughts.

- `get_pawn` with thoughts included lists every active thought with its current value, which is the authoritative answer for a given pawn.
- `get_def` with a ThoughtDef defName gives its stages, duration, stack limit and what nullifies it.
- `search_defs` with a word from the thought's label finds the defName.
