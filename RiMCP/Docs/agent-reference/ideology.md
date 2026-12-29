# Ideology: ideoligions, roles, precepts and rituals

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

DLC: Ideology, except where a row names Biotech, Anomaly, Royalty or Odyssey (those precepts and rituals only exist with that DLC and Ideology together).

Time units: 60 ticks = 1 second at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

RimMCP tools for this file: `list_ideoligions`, `get_ideoligion` (precepts, roles with holder and eligible members, rituals with timing, what can host each (`hostedBy`, `buildingDefs`) and its placement `requirements`, and the buildings that can start it now or why not), `start_ritual` (preview gives expected quality and outcome chances, and the colonists `excluded` with the game's reason), `reform_ideoligion`, `get_pawn` (a pawn's ideoligion, certainty, role), `list_surgeries` (marks a surgeon who may not do an operation because of ideoligion). Related files: `prisoners.md` (slaves, conversion of prisoners), `royalty.md` (throne speech, bestowing, anima linking), `biotech.md` (childbirth), `gravship.md` (launch ritual), `anomaly.md` (psychic rituals).

## 1. How an ideoligion is built

- An ideoligion has one structure meme (`Structure_Animist`, `Structure_TheistEmbodied`, `Structure_TheistAbstract`, `Structure_Ideological`, `Structure_Archist`, and four origin variants) plus normal memes. Memes decide which precepts are required, offered or barred.
- Normal meme defNames: `Supremacist`, `Loyalist`, `Guilty`, `Individualist`, `Collectivist`, `MaleSupremacy`, `FemaleSupremacy`, `HumanPrimacy`, `NaturePrimacy`, `AnimalPersonhood`, `Transhumanist`, `FleshPurity`, `PainIsVirtue`, `Cannibal`, `Proselytizer`, `HighLife`, `Nudism`, `Rancher`, `Raider`, `Blindsight`, `Darkness`, `Tunneler`, `TreeConnection`; `Bloodfeeding` (Biotech); `Inhuman`, `Ritualist` (Anomaly); `Shipborn` (Odyssey).
- A precept is one stance on one issue (for example issue `DrugUse`, precept `DrugUse_Prohibited`). `get_ideoligion` lists the colony's precepts; `get_def` on a `PreceptDef` gives its fields.
- A precept acts in four ways. It makes believers unwilling to do something (the order is refused or the job is never picked). It gives a memory thought to the doer or to everyone who knows. It gives a standing thought while a condition holds. It changes a stat.
- In classic mode (no ideoligions) only the classic precepts apply: human meat, organ harvesting, executions, corpses, insect meat and nutrient paste give their base-game thoughts, and conversion does not exist.
- A pawn only follows its own ideoligion. A colony with two ideoligions can have one pawn who refuses a job that another will do. Always check the pawn that would do the work.

## 2. Certainty and conversion

| Rule | Value |
|---|---|
| Starting certainty of a generated pawn | 60% to 100% |
| Natural drift per day | +1% at mood 20% or less, +2% at mood 50%, +3% at mood 80% or more (interpolated between) |
| Random conversion attempt (social interaction) | Certainty loss = 6% x initiator `ConversionPower` x recipient `CertaintyLossFactor` x meme-versus-trait factor x relic factor x difficulty factor |
| Recipient holds the leader or moral guide role | Loss halved |
| Meme-versus-trait factor | +20% for each agreeing meme and trait pair, -20% for each disagreeing pair, floor -40% |
| Failed attempt outcome | 78% nothing, 20% recipient resents it, 2% social fight |
| Certainty reaches 0 | Recipient joins the initiator's ideoligion at 50% certainty; the converting ideoligion gains 1 development point if fluid |
| Children (Biotech) | Losses are doubled and gains halved at the start of childhood, tapering to normal at adulthood |
| Babies (Biotech) | Cannot be converted; they collect exposure to the ideoligions of pawns around them (1 point per hour) and take the most exposed one when they become children |
| Apostasy precepts | `Apostasy_Abhorrent` / `_Horrible` / `_Disapproved` multiply believers' certainty loss by 0.4 / 0.6 / 0.8 and give opinion -30 / -15 / -8 for 30 days toward someone who left |
| Proselytizing precepts | `Proselytizing_Occasionally` / `_Sometimes` / `_Frequently` multiply how often believers attempt conversion by 3 / 5 / 7 |
| Installed relics | Conversion power factor rises with a relic count: 1.1 at 1, 1.2 at 3, 1.25 at 5, 1.3 at 10 (what exactly is counted is unverified) |

Ways the player lowers or raises certainty on purpose: the moral guide's Convert and Reassure abilities, the conversion ritual, a warden set to convert a prisoner (see `prisoners.md`), and slaves and prisoners talking to each other.

## 3. Roles

Rules common to all roles:

- A role is given and removed with the role change ritual (`RoleChange`, 4,500 ticks, needs spectators). Losing a role gives `IdeoRoleLost`, mood -15 for 10 days.
- Leader and moral guide become available at 3 believers in the colony and lapse at 1. While such a role is unfilled, believers have `IdeoRoleEmpty`, mood -5.
- A role holder without the role's apparel has `IdeoRoleApparelRequirementNotMet`, mood -4. `get_ideoligion` lists the apparel each role wants.
- Leader and moral guide raise the holder's expectations by two levels.
- Specialist roles need skill 6 in the role's skill and each one disables work. A disabled work type cannot be assigned at all and the pawn never picks those jobs; `list_work` shows it as disabled.
- Ability durations below are the game's "seconds" (1 second = 60 ticks), so 1,000 s is one day.

| Role (defName) | Memes that offer it | Passive effect | Work disabled | Ability |
|---|---|---|---|---|
| Leader (`IdeoRole_Leader`) | all | none | none | `LeaderSpeech`, `Trial`, `WorkDrive`, `CombatCommand`; shared cooldown 600,000 ticks (10 days) |
| Moral guide (`IdeoRole_Moralist`) | all | must be capable of Social | none | `Convert`, `Reassure`, `Counsel`, `PreachHealth` share a 180,000 tick (3 day) cooldown; `ConversionRitual` (Proselytizer meme) has its own 480,000 tick (8 day) cooldown |
| Shooting specialist (`IdeoRole_ShootingSpecialist`) | Raider, Supremacist | Shooting accuracy +7, aiming time -50%; cannot use melee weapons | Crafting, Cooking, Plant work, Mining, Construction | `MarksmanCommand` |
| Melee specialist (`IdeoRole_MeleeSpecialist`) | Raider, Supremacist | Melee hit +7, dodge +7; cannot use ranged weapons | Crafting, Cooking, Plant work, Mining, Construction, Hunting, Shooting | `BerserkTrance` |
| Research specialist (`IdeoRole_ResearchSpecialist`) | Transhumanist | Research speed +70%, hacking speed +70% | Hauling and cleaning (dumb labour), Animals, Cooking, Plant work, Mining | `ResearchCommand` |
| Plants specialist (`IdeoRole_PlantSpecialist`) | HighLife, NaturePrimacy, TreeConnection | Plant work speed +70%, harvest yield +30% | Animals, Crafting, Cooking, Construction, Mining | `FarmingCommand` |
| Production specialist (`IdeoRole_ProductionSpecialist`) | HumanPrimacy | Construction speed +50%, general labour speed +50%, made items one quality level higher | Hauling and cleaning (dumb labour), Animals, Cooking, Plant work, Mining | `ProductionCommand` |
| Mining specialist (`IdeoRole_MiningSpecialist`) | Darkness, Tunneler | Mining speed +70% | Animals, Crafting, Cooking, Plant work, Construction | `MiningCommand` |
| Animals specialist (`IdeoRole_AnimalsSpecialist`) | AnimalPersonhood, Rancher | Tame chance x2, train chance x2, hunted animals take revenge at 20% of the usual chance; fishing speed and yield +50% (Odyssey) | Crafting, Cooking, Plant work, Construction, Mining | `AnimalCalm` |
| Medical specialist (`IdeoRole_MedicalSpecialist`) | FleshPurity, Blindsight | Tend quality x1.5, operation speed x1.5, surgery success chance x1.5; tended patients get a mood thought | All violence (cannot be drafted to fight) | `ImmunityDrive` |

Specialist abilities share one 180,000 tick (3 day) cooldown per pawn, except `AnimalCalm` (1,200,000 ticks, 20 days).

| Ability | Target | Effect | Lasts |
|---|---|---|---|
| `WorkDrive` | one colonist, touch | Global work speed +50% | 3,000 s (180,000 ticks, 3 days) |
| `CombatCommand` | self; aura 9.9 cells | Colonists in the aura get shooting accuracy +3 and melee hit +3 while linked (leaves the link beyond 10 cells) | 1,000 s (1 day) |
| `LeaderSpeech` | starts the speech ritual | See rituals | - |
| `Trial` | colonist, prisoner or slave | Starts a trial ritual | - |
| `Convert` | one pawn, touch | A conversion attempt at double power; on failure both pawns get a bad memory and the target's certainty still falls | instant |
| `Reassure` | one believer, touch | Certainty +20% | instant |
| `Counsel` | one pawn, touch | On success cancels the target's worst memory thought (or gives a mood bonus when there is none). Chance = social-skill curve (2% at skill 0, 40% at 5, 70% at 10, 90% at 20) x an opinion factor (0.7 at opinion -100, rising with opinion). On failure the target gets a bad memory | instant |
| `PreachHealth` | one pawn, touch, 12 s warmup | Immunity gain speed +25%, injury healing +25% | 1,000 s (1 day) |
| `MarksmanCommand` | self; aura 9.9 cells | Colonists linked: shooting accuracy +4, aiming time -40% | 1,000 s (1 day) |
| `BerserkTrance` | self | Caster enters the `BerserkTrance` mental state: melee hit +8, dodge +8, pain x0.1. The pawn is not controllable while it lasts | 126 s (7,560 ticks, about 3 hours) |
| `ResearchCommand` | self; aura | Research speed +30% for linked colonists | 1 day |
| `FarmingCommand` | self; aura | Plant work speed +40% | 1 day |
| `ProductionCommand` | self; aura | Construction speed +40%, general labour +20% | 1 day |
| `MiningCommand` | self; aura | Mining speed +40% | 1 day |
| `AnimalCalm` | one non-hostile-faction animal, touch | Ends a manhunter state | instant |
| `ImmunityDrive` | one pawn, touch | Immunity gain speed x2 | 1 day |

## 4. Precepts that block or penalise orders

How to read the table: "Unwilling" means a believer will not do it. A drafted or direct order is refused, a bill or designation is skipped by that pawn, and the game may warn when the designation is placed. "Doer" is a memory on the pawn who did it. "Knows" is a memory on every believer who learns of it (mood) or an opinion change toward the doer. Mood values are per stack and durations are in days.

### Drugs

Drug categories in the data: Hard = `Flake`, `GoJuice`, `WakeUp`, `Yayo`. Social = `Beer`, `SmokeleafJoint`, `PsychiteTea`, `Ambrosia`, `Drug_Psilocap`. Medical = `Penoxycyline`, `Luciferium`. "Recreational" means any drug that is not Medical, so it covers Social and Hard.

| Precept | Believer will not take | Believer will not administer (operation "administer X") | Thoughts |
|---|---|---|---|
| `DrugUse_Prohibited` | any drug, including `Penoxycyline` and `Luciferium` | any drug | Doer mood -15 for 3 days (taking or administering); others' opinion -3 for 5 days |
| `DrugUse_MedicalOnly` | any Social or Hard drug | any Social or Hard drug | Doer mood -15 for 3 days; opinion -5 for 5 days |
| `DrugUse_MedicalOrSocial` | any Hard drug | any Hard drug | Doer mood -15 for 3 days; opinion -8 for 5 days |
| `DrugUse_Essential` (HighLife) | - | - | Mood +3 while recently high, falling to -10 when long without; drug crop yield and drug synthesis speed x1.5, drug sale price +10% |

Rules for the administer-drug operation:

- The check is on the surgeon's ideoligion, not the patient's. A doctor whose precept forbids that drug class is skipped for the bill, so with only such doctors the operation sits in the queue forever. `list_surgeries` marks each surgeon and calls out an operation nobody may do.
- The patient taking a drug by this route is not asked: a prisoner, a downed pawn or a believer of a prohibiting ideoligion can all be given the drug by a willing doctor.
- A doctor with the Chemical interest or Chemical fascination trait ignores these three precepts, for both taking and administering.
- `DrugUse_Prohibited` and `DrugUse_MedicalOnly` also give believers the no-drugs policy by default.
- The refusal has no exception for addiction or luciferium need in the data, so a `DrugUse_Prohibited` believer who needs a dose most likely has to be dosed by a willing doctor (unverified in play).
- Administering a drug as an operation has no failure roll; see `medical.md`.

### Food

| Precept | Effect |
|---|---|
| `MeatEating_Abhorrent` / `_Horrible` / `_Disapproved` | Ate meat: mood -24 / -12 / -4 for 1 day; opinion -15 / -10 / -5 for 3 days. No refusal, so set a food policy |
| `MeatEating_NonMeat_Abhorrent` / `_Horrible` / `_Disapproved` | Ate a meal without meat: mood -16 / -10 / -4 for 1 day; opinion -15 / -10 / -5 |
| `Cannibalism_Abhorrent` / `_Horrible` / `_Disapproved` | Ate human meat: mood -20 / -12 / -5 (1 day). Butchered a human: doer -12 / -6 / -3 (6 days), everyone -5 / -3 / -1 (5 days), opinion of the butcher -20 / -10 / -5. Human leather apparel: up to -8 / -6 / -4 |
| `Cannibalism_Classic` (no Ideology or classic precept) | Raw human meat -20, cooked -15 (1 day); butchered: doer -6 and everyone -6 for 6 days |
| `Cannibalism_Acceptable` | No thoughts |
| `Cannibalism_Preferred` | Ate human meat +2; none recently -2; likes human leather |
| `Cannibalism_RequiredStrong` / `_RequiredRavenous` (Cannibal) | Ate human meat +4 / +6; none recently -4 / -8; ate anything else -2 / -4 (1 day) |
| `InsectMeatEating_Despised_Classic` | Ate insect meat -6 raw, -3 cooked (1 day) |
| `InsectMeatEating_Loved` | Ate insect meat +6 |
| `FungusEating_Preferred` (Tunneler, Darkness) | Ate fungus +3; ate a non-fungus plant -5 raw, -3 cooked |
| `FungusEating_Despised` | Ate fungus -6 raw, -3 cooked |
| `NutrientPasteEating_Disgusting` (classic default) | Ate paste -4 (1 day) |
| `NutrientPasteEating_DontMind` (Transhumanist, Inhuman, Shipborn) | No paste thought |
| `AnimalVenerated` | Ate the venerated animal's meat -8 for 5 days |

### Animals

| Precept | Effect |
|---|---|
| `AnimalVenerated` (per animal kind) | Unwilling to slaughter or hunt that kind. A tame one dying: -5 for 5 days. Having them on the map: +1 to +5 |
| `AnimalSlaughter_Prohibited` | Unwilling to slaughter any animal. Others: opinion -10 for 20 days and mood -4 for 6 days |
| `AnimalSlaughter_Horrible` / `_Disapproved` | Doer -15 / -5 for 6 days; everyone -2 / -1; opinion -5 / -3 |
| `KillingInnocentAnimals_Abhorrent` | Unwilling to kill an animal that is not hostile or attacking (so will not hunt). Psychopaths are exempt. Hunting is an opposed work type |
| `KillingInnocentAnimals_Horrible` / `_Disapproved` | Doer -15 / -5 for 6 days; opinion -10 / -5; everyone -2 / -1 |
| `Ranching_Central` (Rancher) | Sowed a human food plant: -4 for 2 days. Plant work speed x0.7; tame chance, animal gather yield and butchery yield x1.2; animals learn x2. Mood -3 to +3 by animal mass per colonist |
| `Bonding_Disapproved` (HumanPrimacy) | Believers do not bond with animals |
| `AnimalConnection_Strong` (AnimalPersonhood) | Tame chance x2, bond chance x2 |
| `Fishing_Prohibited` (Odyssey) | Unwilling to fish. Others: opinion -10, mood -4 for 6 days |
| `Fishing_Disapproved` (Odyssey) | Doer -4, everyone -2 for 6 days; fishing speed -25%, yield -10% |
| `Fishing_Sacred` (Odyssey) | Fished recently +2; not enough fishing -4; yield +10% |

### Land and work

| Precept | Effect |
|---|---|
| `TreeCutting_Prohibited` | Unwilling to cut trees. Others: opinion -10 for 20 days, mood -4 for 3 days. The game warns when a chop designation is placed |
| `TreeCutting_Horrible` / `_Disapproved` | Doer -10 / -5 for 3 days; everyone -2 / -1; opinion -5 / -3. An extracted tree dying counts too |
| `Trees_Desired` | Standing mood from -1 up to +9 by how many and how large the trees nearby are, and down to -20 when the map's tree density has been reduced |
| `Mining_Prohibited` | Unwilling to mine. Any natural rock wall destroyed on the map: everyone -40 for 2 days. Mined: opinion -15, mood -4. Player colonies only |
| `Mining_Horrible` / `_Disapproved` | Doer -20 / -3 for 2 days; rock destroyed -20 / -3; opinion -10 / -5 |
| `MiningYield_High` (Tunneler) | Mining yield +10% |
| `Research_None` | Unwilling to research at all |
| `Research_ExtremelySlow` / `_VerySlow` / `_Slow` / `_Fast` / `_VeryFast` | Research speed x0.25 / 0.5 / 0.75 / 1.25 / 1.5 |
| `AutonomousWeapons_Prohibited` | Unwilling to build automated turrets; mood -12 while the colony has any. Player colonies only |
| `AutonomousWeapons_Horrible` / `_Disapproved` | Mood -8 / -4 while the colony has automated turrets |
| `WorkDrive_Tripled` (Collectivist) | A factor of 3 on the leader's `WorkDrive` ability (which stat it scales, most likely duration, is unverified) |
| `Raiding_Respected` / `_Required` | Global work speed -8% / -16%. Mood +6 / +12 after a recent raid by the colony, -6 / -12 when overdue; taking part +3 / +6 for 5 days |
| `MechanoidLabor_Enhanced` (Biotech) | Mech work speed +20%, believers' own work speed -8% |
| `ChildLabor_Encouraged` (Biotech) | Children work 20% faster; mood -3 while a child is assigned recreation |
| `ChildLabor_Disapproved` (Biotech) | Learning rate +20%; mood -3 while a child is assigned work |
| `GrowthVat_Prohibited` (Biotech) | Unwilling to build a growth vat; -3 while one exists, -8 for a parent whose child is in one |
| `GrowthVat_Essential` (Biotech) | Vat growth speed x1.3; natural pregnancy -5; child not in a vat -2 |
| `VoidStudy_*` (Anomaly) | Entity study speed x0.5 / 0.75 / 1.25 / 1.5 |
| `PsychicRituals_Abhorrent` (Anomaly) | Unwilling to take part in a psychic ritual; one performed -4 for everyone |
| `PsychicRituals_Disapproved` / `_Exalted` (Anomaly) | Taking part -6 / +3; ritual quality -10% / +10%; Exalted wants them regularly (-3 without) |
| `Nomadic_Preferred` (Odyssey) | Caravan speed bonus +30%; mood +4 just after resettling, down to -6 when staying too long |
| `SpaceHabitat_Preferred` (Odyssey) | Mood +4 in space, -2 on a planet |

### Bodies, surgery and death

| Precept | Effect |
|---|---|
| `OrganUse_Abhorrent` | Harvested an organ: doer -30 (5 days), everyone -10 (8 days), opinion -30. Installing a natural organ: doer -30, everyone -4, opinion -15. Trading an organ: doer -30, everyone -4, opinion -30. No refusal |
| `OrganUse_HorribleNoSell` | Harvest: doer -15, everyone -4, opinion -20. Selling an organ: doer -8, everyone -2, opinion -10 |
| `OrganUse_HorribleSellOK` | Harvest: doer -15, everyone -4, opinion -20 |
| `OrganUse_Classic` | Organ harvested from a colonist or a guest: everyone -5 for 8 days |
| `OrganUse_Acceptable` | No thoughts |
| `BodyMod_Abhorrent` | Installing an artificial part: doer -30 for 6 days, opinion -10. Having one: -18 standing, others' opinion -5 |
| `BodyMod_Disapproved` | Installing: -5; having one: -4; opinion -3 |
| `BodyMod_Approved` | No artificial part: -3. With parts: +1 to +3 by how many |
| `Execution_Abhorrent` | Unwilling to execute a prisoner (Bloodlust and Psychopath are exempt). An innocent prisoner dying through a believer's action: doer -20. Any execution known: -3 to -7 by kind for 6 days; opinion of the executioner -25 for 20 days |
| `Execution_Horrible` | Executioner -15 for 6 days; everyone -2 to -6; opinion -15 |
| `Execution_HorribleIfInnocent` (default) | Only an innocent prisoner counts: executioner -15, opinion -30. A guilty prisoner (convicted at a trial, or otherwise flagged guilty by the game) can be executed without the doer penalty |
| `Execution_Classic` | Everyone -2 (guilty) to -6 (organ harvest death, ripscan) for 6 days |
| `Execution_DontCare` | No thoughts |
| `Execution_RespectedIfGuilty` | Executing a guilty prisoner: doer +10, everyone +3, opinion +20; 1 development point |
| `Execution_Required` | Any execution: doer +10, everyone +3 for 2 days. None recently: -3. 1 development point each |
| `Corpses_Ugly` (classic default) | Seeing a corpse -4, a rotting one -6 (half a day) |
| `Corpses_DontCare` | No corpse thoughts |
| `Skullspike_Desired` / `_Disapproved` | +1 to +3 / -1 to -3 by number of skullspikes nearby |
| `Scarification_Minor` / `_Heavy` / `_Extreme` (PainIsVirtue) | Want 1 / 3 / 5 scars. Without them: mood -1 / -2 / -3 and others' opinion down; with them: mood +1 / +2 / +3. Scars are given by the scarification ritual |
| `Scarification_Horrible` | A scarification ceremony happening: everyone -2 for 4 days |
| `Blindness_Respected` / `_Elevated` / `_Sublime` (Blindsight) | Blind believers +5 / +10 / +15 and liked; sighted ones 0 / -3 / -6 and disliked. A blindfold gives +2. Blinding someone gives 1 development point |
| `Blinding_Horrible` | A blinding ceremony happening: -2 for 4 days |
| `Blind_Psysense` (Blindsight) | Blind believers get psychic sensitivity +30% |
| `Pain_Idealized` (PainIsVirtue, Guilty) | Mood +3 / +5 / +7 / +9 by pain level |
| `AgeReversal_Demanded` (Transhumanist) | Adults want a biosculpter age reversal on a recurring deadline; overdue gives -4, then -7, then -10 |
| `BioSculpter_Despised` | Used a biosculpter pod: -8 for 12 days |
| `Biosculpting_Accelerated` (Transhumanist) | Biosculpter cycles run twice as fast |
| `NeuralSupercharge_Preferred` (Transhumanist) | -6 while without a neural supercharge |
| `SleepAccelerator_Preferred` (Transhumanist) | +3 for a day after sleeping with a sleep accelerator |
| `Bloodfeeders_Reviled` (Biotech) | Unwilling to spread the bloodfeeder gene. A bloodfeeder in the colony: -8; opinion of bloodfeeders -40; a believer who is one: -12 |
| `Bloodfeeders_Revered` (Biotech) | Opinion of bloodfeeders +20; a believer who is one +4; -2 with none in the colony, +2 with one in charge |
| `PreferredXenotype` (Biotech) | Unwilling to become a non-preferred xenotype (refuses the xenogerm). Opinion +10 for preferred, -30 for others; mood +2 to -4 by colony make-up; -6 for a believer of a disliked xenotype |
| `Inhumanizing_Required` (Anomaly) | A believer who is not inhumanized has -8 and can suffer a humanity break |

### People, comfort and belief

| Precept | Effect |
|---|---|
| `Slavery_Abhorrent` | Unwilling to enslave a prisoner or sell a slave. Slaves in the colony: -3. A slave sold: everyone -10 for 6 days, opinion -20 |
| `Slavery_Horrible` / `_Disapproved` | Slaves present -2 / -1. Enslaving or selling: doer -10 / -5, everyone -3 / -2, opinion -10 / -5 |
| `Slavery_Classic` | A prisoner sold: everyone -3 for 4 days |
| `Slavery_Acceptable` | No thoughts |
| `Slavery_Honorable` | Slaves present +1, none -2. Enslaving a new prisoner or selling a slave: doer +4, everyone +2; 1 development point per newly enslaved prisoner |
| `Charity_Essential` / `_Important` / `_Worthwhile` | Refusing a charity quest (beggars, pilgrims, wanderer, crashed refugee, refugees to host, shuttle crash rescue, joiner in danger): -8 / -4 / -2. Betraying them: -12 / -8 / -6. Helping: +4 / +2 / +1 |
| `IdeoDiversity_Abhorrent` / `_Horrible` / `_Disapproved` | Mood down to -9 / -6 / -3 by the share of other-ideoligion colonists; opinion of them -25 / -15 / -5; taking part in another ideoligion's ritual -6 / -4 / -3; an altar shared with another ideoligion -4 / -2 / -1; a leader of another ideoligion -5 / -4 / -3 |
| `IdeoDiversity_Standard` | A leader of another ideoligion -2 |
| `IdeoDiversity_Approved` / `_Respected` / `_Exalted` | Mood up to +3 / +6 / +9 for a mixed colony; believers will also build other ideoligions' buildings |
| `Nudity_Male_*`, `Nudity_Female_*` | Per gender. Mandatory nudity: wearing any clothes -4 and opinion -5. Covering rules: uncovered groin, chest, hair or face (by variant) -4 and opinion -10. Check before stripping or equipping |
| `ApparelDesired_Strong_Subordinate` / `_Soft_Subordinate` | +2 / +1 while wearing the named item |
| `Lovin_Prohibited` | Unwilling to share a bed with a partner; lovin' -30 for a day, opinion -20 |
| `Lovin_Horrible` | Unwilling to share a bed with a non-spouse; non-spouse lovin' -30, spouse lovin' -5 |
| `Lovin_SpouseOnly_Strict` / `_Moderate` / `_Mild` | Unwilling to share a bed with a non-spouse; non-spouse lovin' -30 / -15 / -5 |
| `Lovin_Free`, `Lovin_FreeApproved` | No limits; Approved gives opinion +5 |
| `SpouseCount_Male_*`, `SpouseCount_Female_*` | Maximum spouses for that gender (1, 2, 3, 4 or unlimited); a marriage beyond it is refused |
| `MarriageName_*` | Which name a couple takes; no play effect |
| `Darklight_Preferred` (Darkness) | Indoor normal light -4, bright outdoor light -8, darklight +4. The precept is flagged as preferring darkness (the usual darkness penalties are presumably waived: unverified) |
| `DarknessCombat_Preferred` (Darkness) | Shooting accuracy +0.25 in the dark and -0.2 in light; melee hit +0.1 dark, -0.1 lit |
| `Eclipse_Beautiful` (Darkness) | +5 during an eclipse |
| `Comfort_Ignored` (PainIsVirtue) | Believers ignore comfort (exact effect unverified) |
| `SlabBed_Preferred` (PainIsVirtue) | +2 after sleeping on a slab bed; also removes the royal-bed bedroom requirement of a title |
| `RoughLiving_Welcomed` (TreeConnection, PainIsVirtue) | Believers do not mind rough sleeping conditions (exact thoughts removed are unverified) |
| `Temperature_Tough` (TreeConnection, PainIsVirtue, Shipborn) | Believers tolerate heat and cold better (exact effect unverified) |
| `Indoors_Acceptable` (Tunneler, Shipborn) | Replaces the outdoors need with an indoors need: believers want to stay under a roof |
| `NobleDespisedWeapons` | Kill with a noble weapon +3 (1 day); wielding one +3; using a despised weapon -5 (2 days) and wielding one -5 |
| `IdeoBuilding` (per building) | The ideoligion wants the building to exist, in a room that meets listed requirements at Moderate or High expectations; `get_ideoligion` shows them |
| `IdeoRelic` | See relics below |

Note: in the game's check for an "unwilling" precept, the exemption that names the `Inhumanized` hediff (on `Execution_Abhorrent` and `KillingInnocentAnimals_Abhorrent`) reads as exempting pawns who do not have it, which would exempt nearly everyone. Whether those two refusals fire in play is (unverified); trust `list_pawn_actions` or the refusal the game gives.

## 5. Rituals

### Common rules

- `start_ritual` with `preview` shows roles, candidates, blockers, expected quality and the chance of each outcome. Use it instead of computing by hand.
- Quality is the sum of the factors in the table plus any attached extras, clamped to 0% to 100%. A relic in a reliquary at the ritual adds a mood memory (+2 to +4 for 4 days).
- Outcome roll: each bad outcome keeps its base weight; each good outcome's weight is its base weight times quality. With the usual base weights 5% / 15% / 60% / 20%, quality 100% gives 5 / 15 / 60 / 20 and quality 50% gives about 8 / 25 / 50 / 17.
- Repeat penalty: a ritual that can be started at any time and was finished less than 20 days (1,200,000 ticks) ago takes a quality penalty that starts at -95% and shrinks linearly to 0 over those 20 days. Funerals, date rituals on their date, tree connection and role change have no repeat penalty.
- Obligations: a funeral is owed when a believer dies; a date ritual is owed on its date; scarification and blinding are owed for believers who lack the required scars or sight loss. An obligation lapses 9 days after it starts (the alert turns more urgent after 3). No mood penalty for a lapsed date ritual was found in the data (unverified that none exists).
- Outcome letters use `RitualOutcomePositive` or `RitualOutcomeNegative`.
- A ritual's reward (attached outcome: recruits, mood, random items and so on) only comes with the best or good outcomes; `get_ideoligion` names each ritual's attached reward.
- Development points for a fluid ideoligion: an any-time ritual or funeral gives 0 / 0 / 1 / 2 points from worst to best outcome. Date rituals give more: with one date ritual in the ideoligion 2 / 4 / 6 / 7, with two 1 / 2 / 3 / 4 each, with three 1 / 1 / 2 / 3 each.

### Ritual table

Mood memories last 6 days unless noted. "Usual" outcome set means terrible -3, poor -1, good +5, best +8.

| Ritual (pattern defName) | Needs | Duration | Quality factors | Outcomes |
|---|---|---|---|---|
| Funeral (`FuneralStandard`) | A believer's corpse in a grave or sarcophagus; optional speaker | 5,000 ticks | Moral guide present +30%; participants up to +70% at 10 | Usual set |
| Funeral without corpse (`FuneralNoCorpse`) | An empty grave after the body was destroyed | 5,000 | Moral guide +20%; participants up to +60% | Usual set |
| Social festival and other date rituals (`CelebrationPartyChat`) | Gathering spot or altar; a speaker | 6,250 | Lectern within 5 cells +15%; ritual seat +15%; leader present +25%; participants up to +25% at 10; started at an altar +20% | Usual set |
| Dance party (`CelebrationPartyDanceTech`, industrial tech and up) | A powered lightball | 5,000 | Participants up to +30%; room impressiveness up to +20% at 120; loudspeakers within 12 cells up to +30% at 6; lightball +20% | -3 / -1 / +8 / +16 |
| Drum party (`CelebrationPartyDanceDrum`, neolithic) | Ritual spot or campfire | 5,000 | Participants up to +30%; room up to +20%; drums played up to +30% at 6; campfire +20% | -3 / -1 / +8 / +16 |
| Skylantern festival (`CelebrationSkyLanterns`) | A ritual spot, or a lit campfire under open sky, with at least 25 unroofed cells within 12 cells in the same room (so outdoors: an indoor spot fails); 4 wood per participant, carried or from a reachable stack; not in orbit | 7,500 | Participants who launch a lantern: 20% at 1 up to 100% at 10 | -3 / -1 / +6 / +10 |
| Christmas tree party (`CelebrationTree`), burn circle (`BurnCircle`), smoke circle (`SmokeCircle`), cannibal feast (`FeastCannibal`) | The consumable building (tree, pyre, burnbong, cannibal platter), which is destroyed | 5,000 | Participants up to +80% at 10; room impressiveness up to +20% | Usual set |
| Animal or prisoner sacrifice (`SacrificeAnimal`, `SacrificePrisoner`) | Ritual spot or altar; the victim; an executioner | until the kill | Lectern +15%; seat +15%; moral guide +25%; participants up to +25%; altar +20% | Usual set |
| Leader speech (`LeaderSpeech`) | Leader, an ideoligion building or ritual spot, spectators | 5,000 | Speaker's social impact up to +40%; participants up to +40% at 10; room impressiveness up to +20% | 8 days: -8 / -4 / +5 / +10 |
| Trial (`Trial`, `TrialPrisoner`, `TrialMentalState`) | Leader as judge, the accused, spectators | 5,000 | Starts at 50%, range 10% to 90%; participants up to +60% at 20; judge's negotiation ability x0.25 added, accused's x0.25 subtracted | Convicted: the accused is guilty for 15 days (can be executed or banished as guilty) and has -15 for 20 days. Exonerated: accused +8 for 10 days, judge -8 for 10 days |
| Conversion ritual (`Conversion`) | Moral guide, the target, altar or ritual spot | 5,000 | Room up to +20%; participants up to +40%; moral guide's social impact up to +30%; target's expectations from +10% (lowest) to -30% (high and above) | Target's certainty: +20% / +12% / -30% / -100% (the last converts at once) |
| Scarification (`ScarificationCeremony`) | A target believer and a cutter | until done | Lectern +15%; seat +20%; moral guide as cutter +20%; participants up to +25%; altar +20% | -2 / -1 / +1 / +3; the target gains a scar |
| Blinding (`BlindingCeremony`) | A target and a cutter | until done | Same as scarification | -2 / -1 / +1 / +3; the target loses an eye |
| Public execution (`Execution`) | A prisoner, an executioner, ritual spot, ideogram or altar | 660 | Participants 18% at 1 up to 80% at 10; altar or ideogram +20% | -1 / +6 / +8 (no terrible tier) |
| Gladiator duel (`GladiatorDuel`; PainIsVirtue, Cannibal, Supremacist or Raider) | Two prisoners or slaves as duelists, two escorts, a speaker, a ritual spot | until one is downed or dead | Participants up to +20%; leader +20%; a duelist dies +100%; weapons used +20% | Usual set; duelists do not get the memory |
| Role change (`RoleChange`) | The pawn, an altar, ideogram or ritual spot, enough spectators | 4,500 | Required spectator count | Succeeds or fails; no mood tiers |
| Tree connection (`TreeConnection`) | A gauranlen tree and a connector | 2,000 | Participants 10% at 1 up to 100% at 10 | Sets the starting connection strength; no development points |
| Throne speech (`ThroneSpeech`, Royalty) | Title holder of praetor or higher, on the assigned throne | - | As leader speech | As leader speech; see `royalty.md` |
| Anima tree linking (`AnimaTreeLinking`, Royalty) | See `royalty.md` | - | Participants 20% at 1 up to 100% at 8 | Psylink level |
| Childbirth (`ChildBirth`, Biotech) | See `biotech.md` | - | - | Healthy, sick or stillborn |
| Gravship launch (`GravshipLaunch`, Odyssey) | See `gravship.md` | - | - | Cooldown after landing |

## 6. Buildings, style and relics

- Ritual focus buildings: altars (several sizes), ideogram, ritual spot. Support buildings: lectern, ritual seats (the ideoligion picks one seat type), lightball, loudspeaker, drum, pyre, burnbong, skylantern supplies, sacrificial flag, skullspike, reliquary, sarcophagus.
- A required ideoligion building (`IdeoBuilding` precept) wants a room with minimum size, full flooring and sometimes fine floors or columns, and no beds or production benches. Unmet requirements show in `get_ideoligion` and as an alert.
- Style dominance: believers judge whether the things around them are in the ideoligion's styles. The thought `IdeoDiversity_*_StyleDominance` gives +2 to +5 for own-style surroundings and 0 to -4 otherwise under the disapproving diversity precepts, and the reverse (up to +4 for mixed) under the approving ones.
- Relics: each ideoligion names relics. A relic hunt quest chain reveals where one is. A relic installed in a reliquary gives the ritual mood bonus above and feeds the conversion bonus in section 2; holding all of them gives `RelicsCollected`, +15 for 15 days. Losing or selling a relic upsets believers (amount unverified).
- Ancient complexes and hacking: quest sites hold terminals that a pawn hacks (speed from the `HackingSpeed` stat, Intellectual-based; research specialists get +70%). Complexes may wake sleeping mechanoids or insects, trigger alarms and release gas when rooms are opened. What each complex holds is given in the quest text (`list_quests`).

## 7. Reforming a fluid ideoligion

| Reform number | Development points needed |
|---|---|
| 1st | 10 |
| 2nd | 12 |
| 3rd | 14 |
| 4th | 16 |
| 5th | 18 |
| 6th and later | 20 |

- Points come from ritual outcomes (section 5), each conversion of a new member (1), and precept events marked above (executions, enslaving, blinding, planting a gauranlen tree, a hospitality quest with animals for ranchers).
- Points stop accumulating once the threshold is reached, and reset to 0 after a reform.
- A reform allows one of: change the structure, add or remove one meme, or change styles; plus precept edits and renaming. `reform_ideoligion` with `preview` lists the precepts that would result and those lost.

## 8. Gauranlen trees and dryads

| Rule | Value |
|---|---|
| Starting connection strength | 25% to 45%, by tree connection ritual quality |
| Pruning | +1% strength per hour of pruning at base, x0.8 at Plants skill 0, x1 at 8, x1.2 at 20; `GauranlenConnection_Strong` gives pruning speed +25% |
| Daily decay | 2% per day at any strength above 0, 4% from 33%, 6% from 66% |
| Artificial buildings near the tree | Extra loss per day for each one within 7.9 cells: 7% at distance 0 falling to 1% at 7.9 |
| Dryad death | -10% strength |
| Dryads supported | 1 at 5%, 2 at 25%, 3 at 50%, 4 at 75% |
| New dryad | One cocoon every 8 days while below the supported number |
| Unconnected tree | Keeps up to 2 wild dryads |
| Connection torn (connector dies or leaves) | The tree cannot be connected again for 1,800,000 ticks (30 days) |
| Tree | Cannot be cut by designation; heals itself |

Dryad castes (chosen per tree, dryads cocoon to change): `Carrier` (hauls), `Clawer` (fights), `Barkskin` (armoured fighter), `Woodmaker` (produces wood), `Medicinemaker` (herbal medicine), `Berrymaker` (berries), `Gaumaker` (TreeConnection meme only; three gaumakers merge into a pod that grows a new gauranlen seed).

## 9. Biosculpter pod

Building: 200 W while running, 50 W idle. Each cycle needs 5 nutrition of food loaded first. The pawn is inside for the whole cycle (ejecting early presumably loses it: unverified). A pod without power for a cumulative 60,000 ticks ejects its occupant. After a cycle the pod is tuned to that pawn for 4,800,000 ticks (80 days) and runs 25% faster for them; `Biosculpting_Accelerated` doubles speed.

| Cycle (key) | Base length | Extra cost | Effect |
|---|---|---|---|
| Medic (`medic`) | 6 days | - | Healing cycle (what it heals besides the listed conditions is unverified); may cure one of: malaria, sleeping sickness, flu, plague, gut worms, muscle parasites, wound infection, scaria |
| Bioregeneration (`bioregeneration`) | 25 days | 2 glitterworld medicine; research `Bioregeneration` | Restores a missing eye, ear, nose, finger, toe or tongue and may cure one of: asthma, bad back, cataract, blindness, frailty, hearing loss, artery blockage |
| Age reversal (`ageReversal`) | 8 days | - | Makes the pawn one year younger (3,600,000 ticks), not below adulthood; resets the `AgeReversal_Demanded` deadline; gives a mood memory |
| Pleasure (`pleasure`) | 4 days | - | Mood memory for 12 days |

## 10. Slaves

Slaves, suppression, rebellion and slave gear are covered in `prisoners.md`. Ideology precepts that bear on them are in section 4 (`Slavery_*`).

## What is left out

- The full text and exact requirements of every meme (which precepts each one forces): use `get_def` on a `MemeDef`, or `edit_setup_ideoligion` previews during setup.
- Apparel lists for each role: `get_ideoligion` gives them for the colony's roles.
- Every ritual reward (attached outcome) and its chance: `get_ideoligion` names the reward on each ritual.
- NPC-only precepts and the goodwill effects of meme compatibility between factions.
