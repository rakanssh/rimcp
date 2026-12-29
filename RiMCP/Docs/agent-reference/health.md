# Health: downed, death, capacities, pain, bleeding, infection, disease, temperature

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day. Rates below are per game day unless stated. Hediff and capacity names are the defNames `get_pawn` returns.

Related files: surgery, medicine, tend quality and beds are in medical.md; needs and mood in needs-mood.md; drugs, addiction and overdose in drugs.md; mental states in mental-states.md.

## 1. When a pawn is downed

A pawn is downed when any one of these holds (Core):

| Cause | Rule |
|---|---|
| Pain shock | Total pain >= the pawn's `PainShockThreshold` stat (default 80%) |
| Unconscious | `Consciousness` below 30% (races flagged always-awake are exempt) |
| Cannot move | `Moving` at 15% or less (races that never move are exempt) |
| Life stage | The life stage is flagged always-downed (newborn babies) |
| Deactivated | A deactivated mechanoid cannot be awake |

It gets up as soon as none of them holds. There is no timer.

Pain shock threshold modifiers:

| Source | DLC | Change |
|---|---|---|
| Trait Wimp | Core | -50 points (downed at 30% pain) |
| `Apparel_WarMask` / `Apparel_WarVeil` | Core | +10 / +5 points |
| `Apparel_CultistMask` | Anomaly | +15 points |
| Some entity races and mutant states | Anomaly | Set far above 100%: never downed by pain |
| Pawn kinds flagged to ignore pain shock | any | Never downed by pain |

The stat is clamped to 1%..99%.

Crawling: a downed humanlike can crawl (to a bed, away from danger) only if awake, aged 8 or more, `Manipulation` >= 15% and no hediff that prevents crawling (`Abasia` does).

A pawn that loses all `Manipulation` (not downed) drops its weapon and whatever it carries.

### Death instead of downing (enemies only)

When a pawn would be downed by violent damage (or by a hediff flagged for this: `Hypothermia`, `Heatstroke`, `ToxicBuildup`, `ToxGasExposure`, `LungRotExposure`), the game may kill it outright. This never applies to pawns of the player's faction, to prisoners and guests the colony hosts, to wild people, or to deactivated mechs.

| Pawn | Chance to die on downing |
|---|---|
| Pawn kind flagged force-death-on-downed | 100%, and this one applies to every cause |
| Mechanoid (non-colony) | 100% |
| Animal (non-colony) | 50% |
| Humanlike (non-colony) | 87% .. 26%, falling as the storyteller wants the colony to gain people (about 80% at neutral, 50% when it wants two more); times the difficulty's enemy-death factor. A slightly higher curve is used when the "unwavering prisoners" difficulty option is off |
| Anomaly entity | 0% below 100 threat points, 50% at 1,000, 90% at 5,000 |
| Shambler | 25% |
| Deathless gene or a death-preventing hediff | Brain destroyed instead of ordinary death, when the roll hits |

So a downed raider is a survivor of that roll; an agent cannot raise the capture chance by choice of weapon.

## 2. When a pawn dies

Any one of (Core):

| Cause | Rule |
|---|---|
| Lethal capacity at zero | Flesh: `Consciousness`, `Breathing`, `BloodFiltration`, `BloodPumping`, `Metabolism`. Mechanoids: `Consciousness`, `BloodFiltration`, `BloodPumping` (shown under other labels) |
| Core body part destroyed | Torso efficiency at zero |
| Total damage | Sum of the severities of all current injuries >= 150 x the race's health scale (150 for a human) |
| Lethal hediff severity | A hediff reaches its lethal severity (table below) |
| Random death stage | `DrugOverdose` major stage (mean 3 days), `LuciferiumAddiction` unmet (mean 10 days) |

A pawn with a death-preventing hediff does not die from these. A deathless pawn (Biotech) goes into a regeneration coma instead.

Hediffs that kill at 100% severity: `BloodLoss`, `Malnutrition`, `Hypothermia`, `Heatstroke`, `ToxicBuildup`, `WoundInfection`, `Flu`, `Plague`, `Malaria`, `SleepingSickness`, `LungRot`, `HeartAttack`, `HeartArteryBlockage`, `DrugOverdose`, `ResurrectionPsychosis`, `OrganDecay` (heart only), `BloodRot` (Royalty), `InfantIllness` (Biotech), `VacuumExposure` (Odyssey). `GeneticDrugNeed` (Biotech) kills at severity 12.

A stage flagged life-threatening is what raises the game's life-threatening alert; it is not death itself.

## 3. Capacities

`get_pawn` reports each lowered capacity with its cause. A capacity is "capable" while above 0, except `Moving`, which needs more than 15%.

| Capacity | Lethal at 0 | How it is derived | What it gates |
|---|---|---|---|
| `Consciousness` | yes | Brain efficiency, minus pain (nothing up to 10% pain, then linear to -40 points at 100% pain), then pulled down by low `BloodPumping` (20% weight), `Breathing` (20%), `BloodFiltration` (10%) | Awake at >= 30%. Multiplies `Moving`, `Manipulation`, `Talking`, `Eating`. Feeds reading, hacking and piloting stats |
| `Moving` | no | Legs/feet/toes, pelvis, spine; pulled down by `Breathing` and `BloodPumping` (20% each); times `Consciousness` | Move speed, melee dodge, hunting stealth. Downed at <= 15% |
| `Manipulation` | no | Arms/hands/fingers, times `Consciousness` | Almost all work speeds and qualities (construction, mining, plants, cooking, crafting, tending, surgery), melee hit, shooting accuracy, carrying. At 0: every manual work type is impossible and the weapon is dropped. Crawl needs 15% |
| `Talking` | no | Jaw/tongue path, times `Consciousness` | Negotiation, trade price, social impact, taming and training. At 0: warden, childcare and animal-handling talks are impossible |
| `Eating` | no | Jaw/tongue path, times `Consciousness`; never below 10% | Eating speed |
| `Sight` | no | Eyes | Shooting accuracy, melee hit and dodge, most work speeds, tend quality, surgery success |
| `Hearing` | no | Ears | Negotiation, trade price, social impact, taming |
| `Breathing` | yes (flesh) | Lungs and airway | Rest gain rate; feeds `Consciousness` and `Moving` |
| `BloodFiltration` | yes | Kidneys and liver | Immunity gain speed (50% weight); feeds `Consciousness` |
| `BloodPumping` | yes | Heart | Rest gain rate; feeds `Consciousness` and `Moving` |
| `Metabolism` | yes (flesh) | Stomach | Rest gain rate |

`Moving`, `Manipulation`, `Talking` and `Eating` read 0 while the pawn cannot be awake.

Work giver requirements in data: most manual jobs need `Manipulation`; warden and childcare talks need `Talking`; taming/training needs both. Being a patient, bed rest, and some basic tasks need none.

## 4. Pain

- Total pain = (sum of each hediff's pain offset, plus gene and trait offsets) x (every pain factor from hediffs, genes, traits), clamped to 0..100%.
- Each wound adds pain in proportion to its severity: 0.0125 per damage point for most wound types, 0.01 for bone cracks. (Whether this is scaled by the race's health scale is unverified.)
- Non-flesh pawns feel none.
- Pain lowers `Consciousness` (see above) and downs the pawn at the shock threshold.
- Mood thought `Pain`: under 15% pain -5, under 40% -10, under 80% -15, 80% and over -20.
- Common pain factors: go-juice high x0.1, yayo/flake high x0.5, alcohol x0.9..x0.1 by stage, luciferium x0.8, anesthetic sedated x0, gene `Pain_Reduced` x0.5 (Biotech), `Inhumanized` -50 points (Anomaly), go-juice withdrawal x3.

A pawn downed by pain alone can be put back on its feet by a painkilling drug; `get_def` with `pawnId` on the drug previews this.

## 5. Bleeding and blood loss

- Only flesh pawns bleed; deathresting pawns and some mutants do not.
- A wound's bleed rate = severity x the wound type's rate (0.06 for cuts, stabs, scratches, bites, gunshots, shredding and surgical cuts; 0.01 for crush; 0 for bruises, burns, cracks and frostbite) x the body part's bleed factor x the race factor. A freshly lost limb bleeds in proportion to the part's hit points.
- Total bleed rate = sum over wounds x any stage bleed factors / health scale. It is shown as percent per day.
- `BloodLoss` severity rises by the total bleed rate per day (100%/day adds 1.0 per day) whenever the total is at least 10%/day. Below that, blood loss recovers at 0.33 per day (about 3 days from near-fatal).
- Time to death = (1 - current blood loss severity) / bleed rate, in days. Example: 40% blood loss at 300%/day leaves 0.2 days = 4.8 hours. The game's own urgent-case test uses under 2,500 ticks (1 hour) by this formula.
- What stops a wound bleeding: tending it (bleeding stops at once, at any tend quality), the wound becoming a scar, or age: an untended wound clots by itself after 90,000 ticks (1.5 days) at severity 1, rising linearly to 180,000 ticks (3 days) at severity 30 or more. A missing-part wound stops being fresh after 90,000 ticks.
- Wounds on solid parts (bone) and on artificial parts do not bleed.

| `BloodLoss` severity | Stage | Effect |
|---|---|---|
| under 15% | hidden | none |
| 15% | minor | Consciousness -10 points |
| 30% | moderate | Consciousness -20 |
| 45% | severe | Consciousness -40 |
| 60% | extreme | Consciousness capped at 10% (unconscious); life-threatening |
| 100% | | death |

## 6. Wound healing

Checked every 600 ticks; nothing heals while the pawn is starving.

| Source | Healing per day (hit points, x health scale x `InjuryHealingFactor`) |
|---|---|
| Natural, standing | 8, applied to one random non-permanent wound per check |
| Natural, lying down | 12 |
| Lying in a bed | 12 + the bed's bonus: 4 for ordinary beds and bedrolls, 10 for a hospital bed, 1 for an ancient bed |
| Tended wounds | A further 8 x (0.5 at 0% tend quality .. 1.5 at 100%) |

- Permanent injuries (scars, old wounds) never heal naturally. Base chance for a wound to become permanent is 2%, scaled by severity (0 at 4 damage or less, full at 14 or more) and by wound type and part. (When exactly the roll happens is unverified.)
- `InjuryHealingFactor` modifiers: Biotech healing genes x0.5 / x2 / x4, `JuggernautSerum` x2 (Anomaly), an Ideology role ability buff +25 points; a `Shambler` heals nothing.
- Regeneration (Anomaly) heals continuously and also blocks infection.

## 7. Infection (`WoundInfection`)

Two rolls per wound:

1. When the wound is made: chance by wound type. Bites and frostbite-class wounds 25-30%, shredded 20%, cuts, stabs, scratches, gunshots and crush 15%, energy bolt 5% (Anomaly); burns, bruises, cracks and surgical cuts 0%. Animals x0.1. Never on bone, never on or below an artificial part, never on a wound that is already permanent.
2. If the first roll hits, a second roll comes 15,000 to 45,000 ticks later (6 to 18 hours): chance = severity factor (10% at severity 1, 100% at severity 12 or more) x the difficulty's infection factor for colony pawns, and, only if the wound has been tended by then, x the tending room's infection-chance factor x the tend-quality factor (0.7 at 0% quality, 0.4 at 100%).

So: tend every wound within 6 hours, in a clean room. An untended wound gets no reduction.

Progress once infected:

| Quantity | Per day |
|---|---|
| Severity, not immune | +0.84 |
| Severity while a tend is active | additional -0.53 x tend quality (a tend lasts 12 hours) |
| Immunity | +0.644 x `ImmunityGainSpeed` x a fixed 0.8..1.2 per-case luck factor |
| Severity once immunity reaches 100% | -0.70 |

Death at severity 100% (untended: about 1.2 days). Stages: minor, major at 33%, extreme at 78% (life-threatening), 87% (unconscious, pain +85 points). At base speed, survival needs tend quality of roughly 40% or better kept up continuously; more with bad luck.

`ImmunityGainSpeed` (all diseases): base 100%; x1.1 while resting in bed; x the bed's factor (bed 1.07, hospital bed 1.11, bedroll 1.05, sleeping spot none); `BloodFiltration` at 50% weight; urgently hungry x0.9, starving x0.7; tired x0.96, very tired x0.92, exhausted x0.8; falls with old age; trait Super-immune +30 points; Biotech immunity genes x0.9 / x1.1 / x1.5.

## 8. Diseases

Severity and immunity race the same way as infection. "Tended" is the extra change while a tend is active at 100% quality (scale by actual quality). All Core unless marked.

| defName | Severity/day | Tended/day | Immunity/day | Tend lasts | Lethal | Notes |
|---|---|---|---|---|---|---|
| `Flu` | +0.249 | -0.077 | +0.239 | 12 h | yes | Breathing, manipulation, consciousness down; major at 67%, extreme 83% |
| `Plague` | +0.666 | -0.363 | +0.522 | 12 h | yes | Heavy pain (20..85 points); major 60%, extreme 80% / 90% |
| `Malaria` | +0.370 | -0.232 | +0.315 | 12 h | yes | Blood filtration down; unconscious at 91% |
| `SleepingSickness` | +0.12 | -0.07 | +0.10 | 32 h | yes | Slow (8+ days); unconscious at 94% |
| `WoundInfection` | +0.84 | -0.53 | +0.644 | 12 h | yes | Section 7 |
| `Animal_Flu`, `Animal_Plague` | as above | -0.11 / -0.43 | +0.26 / +0.61 | 48 h | yes | Animal versions |
| `GutWorms` | none | n/a | none | 48 h | no | Pain +20, hunger rate doubled, vomiting. Ends when summed tend quality reaches 300% |
| `MuscleParasites` | none | n/a | none | 48 h | no | Pain +20, manipulation and moving -30, rest falls twice as fast. Ends at 300% summed tend quality |
| `FibrousMechanites` | +0.25 | -1.0 | none | 48 h | no | Manipulation, moving, blood pumping +50; pain +20 (+60 at severity 50%). Lasts 15-30 days regardless; tending keeps it in the mild stage |
| `SensoryMechanites` | +0.25 | -1.0 | none | 48 h | no | Sight, hearing, talking +50, manipulation +30; same pain and duration |
| `LungRot` | +0.3 | -1.0 | none | 48 h | yes | From rot stink (`LungRotExposure` at 50% or more). Lasts 4-8 days; untended it kills in about 3.3 days |
| `BloodRot` | +0.4 | -1.0 | none | 24 h | yes | Royalty. Lasts 30-40 days; must be tended every day |
| `Abasia` | none | n/a | none | n/a | no | Royalty. Moving capped at 10% (downed, cannot crawl). Lasts 30-40 days, 1% chance per day to end early |
| `InfantIllness` | random | -0.35 | +0.1 | 18 h | yes | Biotech, babies. Starts at 40% |
| `ScariaInfection` | as infection | as infection | as infection | 12 h | no | At 100% it turns into `Scaria` (permanent berserk rage; cured by an operation on the downed pawn) |
| `FoodPoisoning` | starts at 100%, -1.0 | n/a | none | n/a | no | One day. Vomiting, consciousness x0.5-0.6, moving x0.5-0.8 |
| `ToxicBuildup` | from exposure; -0.08 when not exposed | n/a | none | n/a | yes | Consciousness -5..-25; from 40% risk of `Dementia` and `Carcinoma`; unconscious at 80% |

Rule of thumb: the patient survives if immunity reaches 100% before severity does. Without tending, flu, plague, malaria, sleeping sickness and infection all outrun base immunity; bed rest alone is not enough for plague, malaria or infection. `PenoxycylineHigh` blocks catching malaria, sleeping sickness and plague (drugs.md).

A pawn cannot catch a disease while its immunity to it is still above 60%. Immunity fades after recovery (fastest for infection, -0.40/day).

## 9. Chronic and age conditions (Core)

Treatments in this table are (unverified) unless a rate or number is given.

| defName | Effect | Treatment |
|---|---|---|
| `BadBack` | Moving -30, manipulation -10 | Spine replacement |
| `Frail` | Moving -30, manipulation -30 | None short of healer serum or similar |
| `Cataract` | That eye -50% | Replace the eye |
| `Blindness` | That eye -100% | Replace the eye |
| `HearingLoss` | That ear -50% | Replace the ear |
| `Dementia` | Brain -15%, talking and hearing -25; confused wandering about every 5 days; skills decay | None |
| `Alzheimers` | Brain -5..-20%, worsening slowly; confused wandering every 12..4 days; forgets memories | None |
| `Asthma` | Lung -10% / -30% / -50%; rises 0.25/day to its cap of 50% | Tend weekly (a tend lasts 168 h and pushes it back) or replace the lung |
| `HeartArteryBlockage` | Heart -5..-60%, grows very slowly; heart attacks every 300..30 days by stage; lethal at 100% | Replace the heart |
| `Carcinoma` | That part -10..-100%, pain 10..70 points; destroys the part at 100% | Tend (96 h) slows it; excise by operation or replace the part |
| `HeartAttack` | Starts at 40%: pain +40, consciousness halved; 60%: unconscious; fatal at 100%. Severity jumps by -0.4..+0.6 at irregular intervals | Tend at once and repeatedly: each tend has 65% x quality chance to cut severity by 0.3 |
| `OrganDecay` | Part -10..-75%, slow; life-threatening only on the heart | Replace the organ |
| `ChemicalDamageModerate` / `ChemicalDamageSevere` | Brain -50% / kidney -80% | Replace (kidney); brain damage is permanent short of special items |
| `Cirrhosis` | Liver -60%, pain +15 | Replace the liver |
| `TraumaSavant` | Cannot talk or hear, manipulation +50 | None |
| `ResurrectionPsychosis` | Slow terminal decline after a resurrection: mental breaks ever more often, catatonic at 85%, death at 100% (about 100 days) | None |

## 10. Body temperature

- Comfortable range for a baseline human is 16 C to 26 C. Apparel insulation widens it: cold insulation lowers the minimum, heat insulation raises the maximum. Read the pawn's `ComfyTemperatureMin` and `ComfyTemperatureMax` stats for the result.
- Outside the comfortable range the pawn only gets mood thoughts (needs-mood.md).
- The safe range is 10 degrees wider on each side. Hediffs start outside the safe range.
- Biotech genes shift it: cold-tolerance genes lower the minimum by 10 or 20 (a weakness gene raises it by 5), heat-tolerance genes raise the maximum by 10 or 20 (weakness lowers it by 5); furskin-type cosmetic genes lower the minimum by 10. Anomaly mutants get offsets: shamblers -60 on the minimum and +30 on the maximum, a second mutant kind (ghouls, unverified which) -40 / +40.

Hypothermia (below safe minimum):

- Severity gain per day = the larger of 0.75 and 0.0645 x degrees below the safe minimum. At the floor rate death takes 1.3 days; at 30 below, about 12 hours.
- Recovery once the air is above the comfortable minimum: very fast, 1.5 to 15 per day (a full case clears in a few hours).
- Frostbite: while the air is below 0 C and severity is above 37%, each 60 ticks there is a 2.5% x severity chance that a frostbite-vulnerable extremity takes damage equal to half its hit points. Frostbite wounds can get infected.
- Insectoids get `HypothermicSlowdown` instead: slower and less hungry, never lethal.

Heatstroke (above safe maximum):

- Severity gain per day = the larger of 0.375 and 0.0645 x adjusted overage, where overage is used as-is up to 25 degrees and is compressed above that (50 over counts as 40, 100 as 60). Floor rate kills in 2.7 days.
- Recovery once the air is below the comfortable maximum: same fast rate as hypothermia.
- Burning: when the air is more than 150 degrees above the comfortable maximum (a room on fire), the pawn takes burn damage every 420 ticks, at least 3 points.

| Severity | `Hypothermia` | `Heatstroke` |
|---|---|---|
| 4% | Manipulation -8, consciousness -5 | Consciousness -5 |
| 20% | Moving -10, manipulation -20, consciousness -10 | Moving -10, consciousness -10 |
| 35% | Moving -30, manipulation -50, consciousness -20, pain +15 | Moving -30, consciousness -20, pain +15 |
| 62% | Unconscious, pain +30, life-threatening | same |
| 100% | death | death |

## 11. Short-lived states

| defName | DLC | Duration | Effect |
|---|---|---|---|
| `Anesthetic` | Core | Sedated for about 6 hours (severity 100% falling 0.8/day; unconscious above 80%), then woozy to 60% (another 6 hours), gone after 45,000-120,000 ticks | Unconscious, then consciousness capped 70% / 90%, vomiting, may wander confused |
| `PsychicShock` | Core | 7,500 ticks (3 h) | Unconscious |
| `PsychicComa` | Core | 7,500 ticks as defined; abilities may set longer | Unconscious |
| `BrainShock` | Core | 2,500-3,500 ticks | Unconscious (EMP on a pawn with brain implants) |
| `CatatonicBreakdown` | Core | 100,000-300,000 ticks (1.7-5 days) | Unconscious; gives the catharsis thought when it ends (mental-states.md) |
| `CryptosleepSickness` | Core | 8,000-12,000 ticks | Vomiting, consciousness x0.8 |
| `ResurrectionSickness` | Core | 90,000-150,000 ticks (1.5-2.5 days) | Moving and manipulation x0.1 (downed), vomiting |
| `Hangover` | Core | Starts at 100%, 1 day | Consciousness -3..-18 |
| `DrugOverdose` | Core | Falls 1.0/day | drugs.md |
| `BiosculptingSickness` | Ideology | 8,000-12,000 ticks | Minor sickness after a pod cycle |
| `PsychicBreakdown` | Royalty | Falls 1.0/day from up to 15 | From neural heat overload: consciousness -25 / -50 / unconscious at 10+, extra break risk |
| `PsychicEntropy` | Royalty | While neural heat is over the limit | Above 100% risks `PsychicBreakdown` every 2 h on average; at 200% psychic shock |
| `MorningSickness` | Biotech | 10,000-20,000 ticks | Vomiting, consciousness x0.8 |
| `PregnancyLabor` / `PregnancyLaborPushing` | Biotech | 1,700-25,000 then 800-5,000 ticks | Pain 25..85 points, moving down to zero; cannot sleep |
| `PostpartumExhaustion` | Biotech | 40,000 ticks | Moving x0.1 then x0.3 |
| `XenogerminationComa` | Biotech | 120,000 ticks (2 days) | Unconscious after a xenogerm implant |
| `XenogermLossShock` | Biotech | 120,000 ticks | Minor; after gene extraction |
| `XenogermReplicating` | Biotech | 6,000,000-8,400,000 ticks (100-140 days) | Genes regrowing: extracting again in this time kills |
| `RegenerationComa` | Biotech | 420,000 ticks (7 days), paused while lethal injuries remain | Deathless pawn recovering instead of dying |
| `InterruptedDeathrest` | Biotech | 300,000 ticks (5 days) | Consciousness x0.8, moving and manipulation x0.9 |
| `GravNausea` | Odyssey | 5,000-12,000 ticks | Vomiting, consciousness and moving x0.9, mood -6; a rough gravship landing outcome |
| `DarkPsychicShock` | Anomaly | 60,000-120,000 ticks | Unconscious |
| `ResurrectionComa` | Anomaly | 10,000-15,000 ticks | Unconscious |
| `DeathRefusalSickness` | Anomaly | 60,000 ticks | Mild; mood -8 |

## 12. Biotech health notes

- Pregnancy (`PregnantHuman`): three trimesters at 0 / 33% / 67% severity. Hunger rate +10% / +30% / +50%; second trimester moving -10, manipulation -5; third moving -50, manipulation -10. Ends in labor (above).
- Deathrest need: falls 1/30 per day, so a full bar lasts 30 days; deathresting refills 20 points per day. The alert shows at 10%. At zero the pawn gets `DeathrestExhaustion`: consciousness capped at 50%, psychic sensitivity -100 points, mood -12. Waking early gives `InterruptedDeathrest`. A deathresting pawn (`Deathrest`) is unconscious and does not bleed.
- Hemogen: the Hemogenic gene drains 0.02 per day, the Hemogen drain gene a further 0.08; abilities spend more. A hemogen pack restores 0.2. At zero, `HemogenCraving` grows 0.05 per hour (falls 0.1 per hour once fed): pain +5..+15, consciousness capped 90% / 80% / 50%, mood -10 / -15 / -20.
- `GeneticDrugNeed` (chemical dependency gene): see drugs.md.
- `ToxGasExposure`: severity 1-3 follows gas density; sight -10..-40, breathing -15..-60, pain 10..25 points. Leaving the gas clears it.
- `PollutionStimulus`: for pawns with the matching gene, a small move-speed and consciousness bonus on polluted ground.
- `BioStarvation`: after a growth vat ran without nutrition; consciousness -25, falls 1.0/day.
- Deathless gene: section 2. Health genes that change healing and immunity: sections 6 and 7.

## 13. Anomaly hediffs an agent meets

| defName | Meaning | Response |
|---|---|---|
| `MetalhorrorImplant` | Hidden while undetected; the pawn carries a metalhorror | Surgical inspection finds it; see combat/anomaly file |
| `DuplicateSickness` | Grows 0.1/day while a duplicate of this pawn lives: consciousness -5..-15 and break threshold +4..+14, unconscious at 95% | Only one copy can stay |
| `CrumblingMind` | Consciousness x0.9 / x0.75 / x0.6, 0.33/day; becomes permanent `CrumbledMind` (cannot do skilled, caring, intellectual or dumb labour) | No cure seen in the def (unverified) |
| `OrganDecayCreepjoiner` and the undiagnosed variants | A creepjoiner's or duplicate's hidden organ decay coming out | Replace organs |
| `Inhumanized` | Pain -50 points, no opinion of others, no beauty or outdoors need | A choice, not an illness |
| `Shambler` | The pawn is a shambler: no pain, no healing, expires after 252,000-288,000 ticks (4.2-4.8 days) and dies | Hostile unless raised by the colony |
| `Ghoul`, `MeatHunger`, `GhoulFrenzy` | Colony ghoul states; meat hunger has stages at 10% / 50% / 80% (cause and cure unverified) | Feed the ghoul (unverified) |
| `LightExposure` | For darkness creatures in light: slower, more pain | Use light against them |
| `DarknessExposure` | A colonist in unnatural darkness (effects unverified) | Light the area (unverified) |
| `CubeInterest` / `CubeWithdrawal` / `CubeComa` / `CubeRage` | Golden cube obsession: work speed x0.9 / x0.8, then withdrawal (consciousness -10..-20) and a coma (trigger unverified) | See anomaly.md |
| `BloodRage` | Blood rain: melee damage up to x1.5, mood down to -24, no sleep at 100% | Keep pawns indoors |
| `SleepSuppression`, `FrenzyField`, `PainField`, `AgonyPulse`, `PleasurePulse`, `NeurosisPulse` | Area effects from entities or void structures | End the source |
| `Regeneration`, `RapidRegeneration`, `VoidTouched`, `DeathRefusal` | Benefits: fast healing, no rest or comfort need, one self-resurrection per charge | none |
| `Voidsight`, `Metalblood`, `JuggernautSerum`, `MindNumbSerum` | Serum effects | drugs.md |
| `BlissLobotomy` | Permanent +20 mood, no intellectual or skilled work, learning halved | none |

## 14. Odyssey

- `VacuumExposure`: builds while exposed in vacuum without protection; recovers 0.1 per second once out. Consciousness -5 (15%), -10 (30%), -20 (50%), unconscious at 85%, death at 100%. Vacuum also causes `VacuumBurn` wounds unless a hediff prevents them.
- `GravNausea`: section 11.
- `VolcanicAsh`, `WarTrumpet`, `ThrumboRoar`, `PorcupineQuill`: brief local effects; look up with `get_def`.

## 15. Left out, and how to look it up

Not covered here: every implant and prosthetic (about 70 defs), psycast and ideoligion-role buff hediffs, mechanitor and mech hediffs, eye-irritant terrain effects (`SandInEyes` and similar), and cosmetic or marker hediffs. For any hediff name in a reply:

- `get_def` with the defName (kind HediffDef) returns its stages, capacity changes, lethal severity and comps.
- `search_defs` with a word from the label finds the defName.
- `get_pawn` already resolves the live effect: each lowered capacity lists the hediffs causing it.
