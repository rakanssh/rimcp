# Drugs: doses, tolerance, addiction, withdrawal and overdose

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

Related files: `health.md` (capacities, pain, chronic conditions), `needs-mood.md` (mood and the chemical joy kind), `mental-states.md` (binges and what each break does), `medical.md` (operations), `ideology.md` (precepts), `biotech.md` (genes), `anomaly.md` (serum sources).

## 1. How the system works

A drug is an item a pawn ingests. One dose can do up to five things:

| Part | What it is | Identifier pattern the agent sees |
|---|---|---|
| High | A hediff whose severity is raised by a fixed amount per dose and then falls every day. All effects of the drug come from it. Capped at 100%. | `<Drug>High`, e.g. `YayoHigh`, `AlcoholHigh` |
| Tolerance | A hediff raised per dose that falls slowly. It weakens later doses and raises the addiction chance. | `<Chemical>Tolerance` |
| Addiction | A hediff gained by chance on a dose. It creates a chemical need. | `<Chemical>Addiction` |
| Chemical need | A need bar that exists only while addicted. Each dose refills it; when it is empty the pawn is in withdrawal. | `Chemical_<Chemical>` |
| Overdose | A shared hediff raised by some drugs. Lethal at 100%. | `DrugOverdose` |

Several drugs can share one chemical: flake, yayo and psychite tea all use `Psychite`, so they share one tolerance, one addiction and one need.

### Tolerance

- Each dose adds the listed amount divided by the pawn's body size (a small pawn gains more), times any gene factor (Biotech).
- Tolerance multiplies the strength of later doses of that chemical: 100% effect at 0 tolerance falling in a straight line to 25% at full tolerance. This applies to the high, to the rest offset, and to how much the dose refills the chemical need.
- Tolerance stages: small from 0, large from 50%, massive from 80%.
- High tolerance causes permanent organ damage by chance, see section 5.

### Addiction chance

- Chance per dose = the drug's base addictiveness x a tolerance factor x a gene factor (Biotech).
- Tolerance factor: x1 at 0 tolerance, x5 at 50%, x15 at 80% and above, straight lines between.
- Some drugs cannot addict at all below a minimum tolerance (listed in the table). Below it, the roll is ignored.
- Only flesh pawns can become addicted.
- A new addiction raises a letter (see `feed-letters.md`).

### Addiction, need and withdrawal

- A new addiction starts at severity 0.5 and falls every day at the chemical's rate, whether or not the pawn keeps taking the drug. At 0 it is gone. The health tab shows 1 minus severity as progress toward recovery.
- Every further dose while addicted adds to the severity (the "relapse" column), pushing recovery further away.
- So an addiction ends only by going without: the "days clean to recover" column is the time from a fresh addiction with no further doses.
- The chemical need starts at 80 to 100% and falls at the listed rate per day. A dose adds 90% (less with tolerance, more for a small body).
- Need above 10%: satisfied. 10% down to 1%: desire, no penalty yet. At or below 1%: withdrawal, and the addiction hediff switches to its withdrawal stage with the listed penalties.
- An addicted pawn whose need is at or below 10% goes to take a dose by itself, at a priority above ordinary work, if the drug policy allows that drug "for addiction" (or the pawn has chemical interest or fascination, or is in a mental state that ignores the policy). It takes from its inventory first, then the nearest reachable, unforbidden dose.
- Withdrawal is not dangerous by itself except for luciferium. Its costs are the capacity penalties, the mood penalty and the random mental states listed.

### Overdose

- Only addictive drugs can raise `DrugOverdose`. A drug with an overdose range but no addictiveness (penoxycyline, psilocap) never raises it.
- Each dose adds a random amount in the drug's range, divided by body size.
- Separately, each dose has a small chance of a large overdose that jumps straight to 85 to 99% (skipped if overdose is already 90% or more, or if the pawn has a gene dependency on that chemical).
- Overdose severity falls by 100% per day.
- Stages: hidden below 50%; from 50% consciousness is capped at 50% and the pawn vomits often; from 75% consciousness is capped at 10% (the pawn is downed), there is a random death risk averaging once per 3 days in that stage, and a chance of permanent chemical damage; 100% is death.
- A scheduled dose is skipped if overdose is above 50% and the pawn took an overdose-capable drug within the last 1,250 ticks (half an hour).
- Biotech genes can halve or remove the overdose roll for psychite, go-juice and wake-up.

## 2. Dose table (Core)

"Lasts" is the time for one dose's high to wear off from nothing; doses stack up to 100% and then last longer.

| Item defName | Label | Category | Chemical | High per dose | Lasts | Tolerance per dose | Other immediate effects |
|---|---|---|---|---|---|---|---|
| `Beer` | beer | Social | `Alcohol` | +15% | about 4.8 h per dose (falls 75%/day) | +1.6% | 0.08 nutrition, recreation |
| `SmokeleafJoint` | smokeleaf joint | Social | `Smokeleaf` | +50% | 12 h | +3% | Rest -10%, recreation |
| `PsychiteTea` | psychite tea | Social | `Psychite` | +75% | 6 h | +3% | Rest +10% |
| `Ambrosia` | ambrosia | Social | `Ambrosia` | +50% | 16 h | +3.2% | 0.2 nutrition; cannot be crafted or bought as a recipe; rots in 30 days |
| `Flake` | flake | Hard | `Psychite` | +75% | 6 h | +4% | Rest +20% |
| `Yayo` | yayo | Hard | `Psychite` | +75% | 12 h | +4% | Rest +40% |
| `GoJuice` | go-juice | Hard | `GoJuice` | +50% | 16 h | none | Rest +40%; psyfocus +15% (Royalty) |
| `WakeUp` | wake-up | Hard | `WakeUp` | +75% | 12 h | none | Rest +100% |
| `Luciferium` | luciferium | Medical | `Luciferium` | set to 100% | permanent | none | see section 4 |
| `Penoxycyline` | penoxycyline | Medical | none | set to 100% | about 5.6 days (falls 18%/day) | none | see section 4 |

Go-juice and wake-up each have a tolerance hediff defined (`GoJuiceTolerance`, `WakeUpTolerance`, which carry the organ-damage risk in section 5), but in this version's data a dose does not add to it and the chemical does not reference it, so tolerance does not build from normal use.

### What each high does

| High | Mood | Other effects while high |
|---|---|---|
| `AlcoholHigh` | +10 warm, +14 tipsy, +20 drunk, +26 hammered | Staged by severity: warm from 0 (pain x0.9, Manipulation -2%); tipsy from 25% (pain x0.8, Consciousness x0.9, Moving -5%); drunk from 40% (pain x0.5, Consciousness x0.65, Moving -10%, vomiting); hammered from 70% (pain x0.3, Consciousness x0.5, vomiting often); blackout from 90% (Consciousness capped at 10%, so the pawn is downed; random chance of brain chemical damage). Social fights become 1.5x to 5x more likely as the stage rises. Leaves a `Hangover` (mood -3 to -12, small Consciousness loss, falls over one day) |
| `SmokeleafHigh` | +13 | Consciousness -30%, Moving -10%, pain -20 points, hunger rate +30% |
| `PsychiteTeaHigh` | +12 | Pain x0.9, rest falls at 80% speed |
| `FlakeHigh` | +35 | Pain x0.5, rest falls at 33% speed |
| `YayoHigh` | +35 | Pain x0.5, rest falls at 33% speed, Moving +15% |
| `GoJuiceHigh` | +5 | Pain x0.1, Consciousness +20%, Sight +35%, Moving +50% |
| `WakeUpHigh` | none | Consciousness +10%, Moving +10%, global work speed +50%, rest falls at 80% speed, meditation focus gain +20% (Royalty). Random heart attack risk averaging once per 120 days while high |
| `AmbrosiaHigh` | +5 | Nothing else |

Six beers taken quickly reach 90% and black the pawn out; about three reach "drunk".

## 3. Addiction table (Core)

| Chemical | Base addiction chance per dose | Min tolerance to addict | Need falls per day | A dose holds off withdrawal for about | Relapse per dose | Addiction falls per day | Days clean to recover |
|---|---|---|---|---|---|---|---|
| `Alcohol` (beer) | 1% | 25% | 50% | 1.8 days | +20% | 3.33% | 15 |
| `Smokeleaf` | 2% | 15% | 50% | 1.8 days | +6% | 3.33% | 15 |
| `Psychite` via tea | 2% | 10% | 50% | 1.8 days | +15% | 3.33% | 15 |
| `Psychite` via flake | 5% | none | 50% | 1.8 days | +30% | 3.33% | 15 |
| `Psychite` via yayo | 1% | none | 50% | 1.8 days | +20% | 3.33% | 15 |
| `Ambrosia` | 1% | 15% | 50% | 1.8 days | +10% | 10% | 5 |
| `GoJuice` | 2.6% | none | 33.3% | 2.7 days | +20% | 4.5% | about 11 |
| `WakeUp` | 2% | none | 33.3% | 2.7 days | +20% | 4.5% | about 11 |
| `Luciferium` | 100% | none | 15% | 6 days | none | never | never |

Reading the table: beer, smokeleaf, tea and ambrosia cannot addict a pawn who uses them rarely, because tolerance stays under the minimum. One beer adds 1.6% tolerance and tolerance falls 1.6% per day, so one beer a day never builds up; one joint every two days (3% gained, 1.5% lost per day) is likewise stable. Hard drugs can addict on the first dose.

### Withdrawal effects

| Addiction hediff | Withdrawal mood | Capacity and stat penalties | Random mental states in withdrawal (average interval) |
|---|---|---|---|
| `AlcoholAddiction` | -35 | Consciousness -20%, Moving -30%, Manipulation x0.5; social fights x2 | `Binging_DrugMajor` (40 days) |
| `SmokeleafAddiction` | -20 | Consciousness -20%, Moving -15% | `Binging_Food` (30 days), `Binging_DrugMajor` (50 days) |
| `PsychiteAddiction` | -35 | Consciousness -20%, Moving -20%, Manipulation -20%; rest falls 30% faster; social fights x3 | `Binging_DrugExtreme` (40 days), `Wander_Psychotic` (10 days) |
| `GoJuiceAddiction` | -22 | Pain x3; Consciousness -20%, Moving -50%, Sight -20%, BloodPumping -20%, Manipulation -10%; hunger +50%; rest falls 30% faster | `Binging_DrugExtreme` (40 days), `Wander_Psychotic` (10 days) |
| `WakeUpAddiction` | -22 | Consciousness -30%, Manipulation -25%, Moving -20%; rest falls 30% faster; social fights x2 | `Binging_DrugExtreme` (40 days), `Wander_Psychotic` (10 days) |
| `AmbrosiaAddiction` | -10 | None | None |
| `LuciferiumAddiction` | none listed | Pain +40 points, Consciousness capped at 80% | `Berserk` (about every 0.4 days); random death averaging once per 10 days in this stage |

None of the non-luciferium withdrawals can kill directly. The mood hit is the main danger: -35 for 15 days is usually enough to cause mood breaks (thresholds in `needs-mood.md`).

## 4. Medical drugs

### Luciferium

- One dose always addicts. The addiction never fades and no item cures it.
- While the need is met the pawn keeps `LuciferiumHigh` permanently: pain x0.8, Consciousness +10%, Moving +5%, Sight +15%, BloodFiltration +70%, BloodPumping +15%, Metabolism +20%, Breathing +10%, and it slowly heals permanent injuries and scars.
- The need falls 15% a day and a dose adds 90%, so a pawn needs one dose about every 6 days. Stock check: about 10 doses per pawn per 60-day year.
- Need empty: frequent berserk states and a death risk averaging once per 10 days; a death this way destroys the brain.
- It cannot be binged on and cannot be crafted. Supply is trade, quest rewards and loot.
- A pawn who dislikes artificial body changes (body purist style traits) gets a bad memory if luciferium is administered to it.

### Penoxycyline

- One dose gives `PenoxycylineHigh`, which lasts about 5.6 days and blocks new cases of malaria, sleeping sickness and plague. It does not cure a disease the pawn already has.
- Not addictive. Because it is not addictive, it never causes an overdose in this version's code, whatever its item data lists.
- A drug policy entry of one dose every 5 days keeps cover continuous.

## 5. Long-term damage from tolerance

Permanent conditions appear by chance once tolerance is high. The chance starts at 45% tolerance (36% for smokeleaf cancer) and the average waiting time shrinks as tolerance rises.

| Tolerance hediff | Condition and body part | Average wait at 50% tolerance | At 100% |
|---|---|---|---|
| `AlcoholTolerance` | `Cirrhosis`, liver | 60 days | 45 days |
| `AlcoholTolerance` | `Carcinoma`, liver | 180 days | 150 days |
| `SmokeleafTolerance` | `Asthma`, lungs | 180 days | 135 days |
| `SmokeleafTolerance` | `Carcinoma`, lung (from 40%) | 180 days | 135 days |
| `PsychiteTolerance` | `ChemicalDamageSevere`, kidney | 180 days | 135 days |
| `GoJuiceTolerance` | `ChemicalDamageModerate`, brain | 120 days | 90 days |
| `WakeUpTolerance` | `ChemicalDamageSevere`, kidney | 180 days | 135 days |

Tolerance falls 1.5 to 2% per day with no doses (alcohol 1.6%, ambrosia and psilocap 2%, the rest 1.5%).

## 6. Drug policies

A drug policy is a per-pawn table with one row per drug. RimMCP reads and edits policies with `list_policies` and `set_policy` and assigns one with `set_pawn_assignment`.

| Column | What it does |
|---|---|
| For addiction | Lets an addicted pawn fetch this drug by itself when its need is at or below 10%. Off means the pawn goes into withdrawal even with the drug in storage. |
| For joy | Lets the pawn pick this drug as recreation. |
| Scheduled | Turns on timed doses with the columns below. |
| Frequency (days) | 1 or more: one dose every N days, counted in whole days. Less than 1: several doses a day (0.5 means twice), spread over the hours the pawn's schedule has it awake. |
| Only if mood below | Scheduled dose is skipped while mood is at or above this level. |
| Only if recreation below | Scheduled dose is skipped while recreation is at or above this level. |
| Take to inventory | The pawn carries this many doses. Used only when the row is not scheduled. |

Rules that override the policy:

- A teetotaler (see section 8) never takes a non-medical drug by policy.
- A pawn whose ideoligion forbids the drug's class never takes it (section 7).
- A pawn with a Biotech gene dependency on the chemical may always take it for that dependency.
- A pawn with chemical interest or fascination ignores the "for addiction" switch when addicted.
- Binges and other states flagged to ignore the policy ignore it.
- Guests, prisoners and slaves do not follow scheduled doses the way colonists do (unverified); use an operation for them.

Stock policies in the data: `SocialDrugs` (beer and smokeleaf for joy), `NoDrugs`, `Unrestricted`, `OneDrinkPerDay` (one scheduled beer a day, one carried; smokeleaf for joy). A new policy made in game also allows every drug for addiction by default.

## 7. Administering a drug as an operation

- "Administer <drug>" is an operation on the pawn's Operations tab (`list_surgeries`, `set_surgery`). It needs a doctor, the item, and the patient lying in a bed like any operation.
- It cannot fail: there is no success roll and no surgery injury. It also uses no medicine (unverified).
- The patient gets the full effect of a normal dose, including the addiction and overdose rolls.
- Use it to dose pawns who will not or cannot take the drug themselves: prisoners, downed or bedridden pawns, a pawn in withdrawal whose policy forbids the drug, animals.
- A teetotaler patient given a non-medical drug gets a bad memory about the doctor.
- Ideology: the doctor, not the patient, is checked. A doctor will not do the operation when their ideoligion forbids it:

| Precept (issue `DrugUse`) | Believer will not take | Believer will not administer |
|---|---|---|
| `DrugUse_Prohibited` | any drug, medical ones included | any drug |
| `DrugUse_MedicalOnly` | any non-medical drug | any non-medical drug |
| `DrugUse_MedicalOrSocial` | hard drugs | hard drugs |
| `DrugUse_Abhorrent` | any drug | not blocked, but see thoughts in `ideology.md` |
| `DrugUse_Essential` (high life) | nothing blocked | nothing blocked |

  So in a colony with `DrugUse_Prohibited`, a believer doctor cannot give penoxycyline or luciferium. Assign a doctor of another ideoligion, or expect `list_surgeries` to mark the surgeon as not allowed. "Medical" here means the item's category in the dose table: luciferium, penoxycyline and the Anomaly serums.

## 8. Traits and genes

| Trait or gene | Effect |
|---|---|
| Teetotaler (`DrugDesire` degree -1) | Will not take non-medical drugs by choice or policy; cannot have drug binges. A believer of a precept that forbids drugs counts as a teetotaler too. |
| Chemical interest (`DrugDesire` 1), chemical fascination (`DrugDesire` 2) | Takes drugs regardless of the "for addiction" switch when addicted, and goes on drug binges; the binge rules are in `mental-states.md`. |
| Addiction immune / resistant / prone genes (Biotech), per chemical | Addiction chance x0, x0.5, or near-certain. Ambrosia and luciferium have no such genes; which other chemicals have each gene is unverified beyond alcohol and smokeleaf. |
| Tolerance-buildup and overdose genes (Biotech) | Halve or remove tolerance gain (alcohol, smokeleaf, psychite) or the overdose roll (psychite, go-juice, wake-up). |
| Chemical dependency gene (Biotech), per chemical | See below. |

### Genetic chemical dependency (Biotech)

- A pawn with a dependency gene carries a hidden hediff (`GeneticDrugNeed`, label "chemical dependency") that rises 20% a day from age 13 and resets to 0 on any dose of that chemical.
- 5 days without a dose: deficiency (Consciousness capped at 70%, Moving at 80%, Manipulation at 50%).
- 30 days: deficiency coma (Consciousness capped at 10%).
- 60 days: death.
- The pawn seeks a dose itself shortly before the deficiency stage. The gene also makes the pawn immune to addiction to that chemical, and the large-overdose roll is skipped for it.

## 9. DLC drugs and serums

| Item | DLC | Category | What a dose does | Addiction |
|---|---|---|---|---|
| `Drug_Psilocap` (psilocap) | Odyssey | Social | `PsilocapHigh` +60%, lasting about 7.5 h (falls 8% an hour). Mood +5, +14 or +24 by stage. Consciousness x0.9, then x0.7 with work speed -20% from 25%, then capped at 35% with work speed -50% from 85% (two doses close together reach this). 1% chance per dose of a catatonic breakdown; otherwise 2% chance of a creativity inspiration. Tolerance +4% per dose, falling 2% a day. 0.1 nutrition; rots in 30 days | None possible; no overdose |
| `VoidsightSerum` | Anomaly | Medical | `Voidsight` for 15 days: entity study efficiency and psychic sensitivity raised by 25% | None |
| `MetalbloodSerum` | Anomaly | Medical | `Metalblood` for 5 days: incoming damage halved, but fire and burn damage x4 | None |
| `JuggernautSerum` | Anomaly | Medical | `JuggernautSerum` for 10 days: melee damage x1.5, injury healing x2, faster movement (whether the 0.5 move speed figure is an offset or a factor is unverified) | None |
| `MindNumbSerum` | Anomaly | Medical | `MindNumbSerum` for 2 days: no mental breaks, no inspirations, all thoughts suppressed, Consciousness -5%. Mood is held at a fixed level (the level itself is unverified) | None |
| `GhoulResurrectionSerum` | Anomaly | not a drug | Used on a dead ghoul; see `anomaly.md` | n/a |

Serum notes: humanlikes only; ghouls may use them; a teetotaler may take them; they are used through a "use" order on the item, not the drug policy. Sources and research are in `anomaly.md`.

Royalty, Ideology and Biotech add no new drug items. Royalty adds the psyfocus gain on go-juice and the meditation bonus on wake-up; Ideology adds the precepts in section 7; Biotech adds the genes in section 8 (hemogen packs are food for a gene need, not drugs: see `biotech.md`).

## 10. Quick answers

- "X has a smokeleaf binge": a mental state, not an addiction; see `mental-states.md`. Each joint in the binge still adds tolerance and can addict.
- "Should I let the addict have the drug?" Keeping the dose going removes the penalties but adds relapse severity each time; recovery needs 15 clean days (5 for ambrosia, about 11 for go-juice and wake-up). Turning off "for addiction" in the policy and forbidding the stock starts the clock.
- "Can I get someone off luciferium?" No, not with items or time.
- "Why is the pawn not taking the scheduled drug?" Mood or recreation is above the row's limit, the pawn is a teetotaler or its ideoligion forbids it, the stock is forbidden or unreachable, or an overdose above 50% is holding doses back.
- "Is it safe to give go-juice or yayo before a fight?" Each dose adds 18 to 35% overdose (more for small pawns) with a 0.5% (go-juice, wake-up), 1% (yayo) or 1.5% (flake) chance of a large overdose; two or three doses within a day can reach the 75% stage. Overdose clears at 100% per day.

## Left out

- Production recipes, market values and the plants behind each drug: use `get_def` on the item.
- The exact binge rules: `mental-states.md`.
- Thought values for precepts about drug use: `ideology.md` and `get_def` on the ThoughtDef.
- Drug effects on animals beyond the body-size scaling above.
- Neutroamine, hemogen packs and medicine, which are not drugs.
