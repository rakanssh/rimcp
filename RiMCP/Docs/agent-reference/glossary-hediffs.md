# Glossary: hediffs (health conditions)

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

A hediff is anything on a pawn's Health tab: a wound, a disease, a drug effect, an implant, a pregnancy. `get_pawn` lists them under `health.hediffs` with `defName`, `label`, `severity` and `part`; capacity explanations name them under `loweredBy[].hediff`; surgery and drug previews name the ones an action would add. This page says in one line what each defName is. The rules (bleeding, infection, immunity, withdrawal, downing) are in health.md, drugs.md and medical.md.

The six content packs define 324 hediffs. 317 are listed here by name; what is left out is said at the end. "Lethal" means the hediff kills when its severity reaches the top of its scale. DLC tags: [R] Royalty, [I] Ideology, [B] Biotech, [A] Anomaly, [O] Odyssey; no tag means Core.

## Injuries

Injuries sit on a body part, lower that part's hit points by their severity, cause pain, and may bleed. See health.md.

| defName | Meaning |
|---|---|
| `Cut`, `Stab`, `Scratch`, `Bite`, `Gunshot`, `Shredded` | Open wounds from blades, claws, teeth, bullets and explosions. They bleed until tended. |
| `Bruise`, `Crush`, `Crack` | Blunt damage. Little or no bleeding. |
| `Burn`, `ElectricalBurn`, `ChemicalBurn`, `AcidBurn`, `BeamWound` | Burns from fire, short circuits, chemicals, acid and beam weapons. |
| `Frostbite` | Cold damage to an extremity, from hypothermia. |
| `SurgicalCut`, `ExecutionCut` | Wounds made by surgery or an execution. |
| `Misc` | A generic wound. |
| `MissingBodyPart` | The part is gone. A fresh one may bleed until tended; replace it with a prosthetic or live without. |
| `VacuumBurn` [O], `PorcupineQuill` [O] | Injury from vacuum exposure; a quill wound. |
| `PsychicInjury`, `PsychicInjurySkin`, `PsychicInjurySolid`, `EnergyBolt`, `Digested` [A] | Injuries dealt by entities. |
| `Decayed` | An organ ruined by decay. |

## Whole-body states that can kill

| defName | Meaning |
|---|---|
| `BloodLoss` | Blood lost to bleeding wounds. Rises while anything bleeds, recovers slowly afterwards. Lethal at the top. |
| `Malnutrition` | Starvation. Starts when food reaches zero and rises until the pawn eats. Lethal. |
| `Heatstroke`, `Hypothermia` | Too hot or too cold for too long. Both lethal; hypothermia causes frostbite. |
| `HypothermicSlowdown` | The cold effect on pawns that slow down instead of taking hypothermia. |
| `ToxicBuildup` | Toxins from fallout, tox gas, pollution or venom. Lethal; high levels risk dementia and carcinoma. |
| `DrugOverdose` | Too much of a drug at once. Lethal at the top; fades with time. See drugs.md. |
| `HeartAttack` | Acute and lethal unless a doctor treats it in time. |
| `WoundInfection` | Infection of a wound. A race between immunity and severity; lethal. |
| `VacuumExposure` [O] | Time spent unprotected in vacuum. Lethal. |
| `BloodRot` [R] | A disease on some quest patients: it climbs toward death unless tended every day, and ends by itself after 30 to 40 days. |
| `InfantIllness` [B] | A baby's illness; lethal unless tended. |

## Diseases and parasites

| defName | Meaning |
|---|---|
| `Flu`, `Plague`, `Malaria`, `SleepingSickness` | Immunity-race diseases: tend regularly and keep the patient in bed until immunity reaches the top. Lethal if severity gets there first. |
| `Animal_Flu`, `Animal_Plague` | The same for animals. |
| `LungRotExposure`, `LungRot` | Breathing rot stink builds exposure, which can turn into lung rot, a lethal immunity-race lung disease. |
| `GutWorms`, `MuscleParasites` | Parasites that go away once the summed quality of their tendings reaches 300%. Meanwhile: pain, and doubled hunger with vomiting (worms) or lowered moving and manipulation with faster tiring (parasites). |
| `FibrousMechanites`, `SensoryMechanites` | Mechanite infections: pain and faster tiring, with a boost to moving, manipulation and blood pumping, or to sight, hearing and talking. They end by themselves after 15 to 30 days. |
| `FoodPoisoning` | A day or so of vomiting and weakness after a bad meal. |
| `ScariaInfection`, `Scaria` | Scaria: an infection that grows like a wound infection but is not lethal itself; when it reaches the top it turns into scaria, with a big-threat letter. Scaria is the disease carried by permanent manhunters. See combat-threats.md. |

## Chronic and age conditions

| defName | Meaning |
|---|---|
| `BadBack`, `Frail` | Permanent loss of moving and manipulation, usually from age. |
| `Cataract`, `Blindness`, `HearingLoss` | Sight or hearing loss on an eye or ear; a replacement part cures it. |
| `Dementia`, `Alzheimers` | Brain conditions: lowered brain efficiency, skill loss, and occasional confused wandering (`WanderConfused`). |
| `Asthma` | A lung condition kept in check by regular tending. |
| `HeartArteryBlockage` | Slowly worsening heart condition that causes heart attacks at random. A replacement heart removes it. |
| `Carcinoma` | A growing tumour on a part; excise it by surgery or replace the part. |
| `Cirrhosis`, `ChemicalDamageModerate`, `ChemicalDamageSevere` | Permanent liver, kidney or brain damage from drug use. |
| `OrganDecay` | An organ failing with age or by a quest condition; replace the organ. |
| `TraumaSavant` | Brain injury outcome: cannot talk or hear, much better at manipulation. |
| `Sterilized` | Cannot reproduce. |
| `ResurrectionPsychosis` | A possible side effect of resurrection: hidden at first, it grows over about 100 days with more and more mental breaks and ends in death. |

## Temporary states

| defName | Meaning |
|---|---|
| `Anesthetic` | Unconscious, then woozy, after surgery. The pawn is downed until it wears off. |
| `CatatonicBreakdown` | The catatonic extreme mental break: consciousness capped at 10%, so downed, for 100,000 to 300,000 ticks (about 1.7 to 5 days). See mental-states.md. |
| `PsychicShock`, `PsychicComa`, `BrainShock` | Knocked out by a psychic or EMP-like effect: seconds to hours for shock, days for coma. |
| `PsychicHangover`, `CryptosleepSickness`, `ResurrectionSickness` | Short weakness after a psychic effect, cryptosleep or resurrection. |
| `CoveredInFirefoam` | Coated in firefoam; cannot burn for a while. |
| `PsychicInvisibility` | Invisible to enemies for a short time. |
| `SandInEyes`, `DirtInEyes`, `MudInEyes`, `GravelInEyes`, `WaterInEyes` | Briefly blinded by something thrown in the eyes during melee. |
| `Pregnant` | Animal pregnancy. Human pregnancy is `PregnantHuman` [B]. |
| `VolcanicAsh` [O], `GravNausea` [O] | Breathing volcanic ash; sickness after a gravship flight. |
| `WarTrumpet`, `ThrumboRoar` [O] | Short combat effects of trained animal abilities. |

## Drugs

Each drug gives a high, and most have a tolerance and an addiction. The names follow a pattern: `<Drug>High`, `<Chemical>Tolerance`, `<Chemical>Addiction`. Per-drug rules are in drugs.md.

| defName | Meaning |
|---|---|
| `AlcoholHigh`, `Hangover` | Drunkenness in stages up to blackout; the hangover after. |
| `AmbrosiaHigh`, `SmokeleafHigh`, `PsychiteTeaHigh`, `FlakeHigh`, `YayoHigh`, `GoJuiceHigh`, `WakeUpHigh`, `PsilocapHigh` [O] | The active effect of that drug. |
| `LuciferiumHigh` | The standing benefit of luciferium while the need is met. |
| `PenoxycylineHigh` | While it lasts (about 5.5 days per dose) the pawn cannot catch malaria, sleeping sickness or plague. It does not cure a disease already caught. |
| `AlcoholTolerance`, `AmbrosiaTolerance`, `GoJuiceTolerance`, `PsychiteTolerance`, `SmokeleafTolerance`, `WakeUpTolerance`, `PsilocapTolerance` [O] | Built by use; weakens the drug's effect and raises addiction risk. Fades with abstinence. |
| `AlcoholAddiction`, `AmbrosiaAddiction`, `GoJuiceAddiction`, `PsychiteAddiction`, `SmokeleafAddiction`, `WakeUpAddiction` | Addiction. The pawn gains a `Chemical_*` need; while that need is empty the hediff is in withdrawal, which ends the addiction when it has run its course. |
| `LuciferiumAddiction` | The luciferium need. It never ends. While unmet: heavy pain, frequent berserk states, and death after about 10 days on average. |
| `GeneticDrugNeed` [B] | A gene-given dependency on a drug: must take it every so often or suffer worsening effects, in the end death. |

## Artificial body parts and implants

They replace a part or add to one, and are installed and removed by surgery. A pawn's own precepts and traits decide whether it likes them (body purist, body modder).

| defName | Meaning |
|---|---|
| `PegLeg`, `WoodenHand`, `WoodenFoot`, `Denture` | Crude replacements, worse than the natural part. |
| `SimpleProstheticLeg`, `SimpleProstheticArm`, `SimpleProstheticHeart`, `CochlearImplant` | Prosthetics a little below natural. |
| `BionicEye`, `BionicArm`, `BionicLeg`, `BionicSpine`, `BionicHeart`, `BionicStomach`, `BionicEar`, `BionicTongue`, `BionicJaw` | Bionics, better than natural. |
| `ArchotechEye`, `ArchotechArm`, `ArchotechLeg` | Archotech parts, far better than natural. |
| `PowerClaw`, `DrillArm` [R], `FieldHand` [R], `HandTalon` [R], `ElbowBlade` [R], `KneeSpike` [R], `VenomFangs` [R], `VenomTalon` [R] | Weapon or work implants. |
| `Joywire` | Permanent +30 mood, with the brain's efficiency lowered by 20%. |
| `Painstopper` | Removes all pain (so pain cannot down the pawn). |
| `DeathAcidifier` | Goes off when the pawn dies, burning the corpse with acid; made to spoil what the pawn carried (the effect on gear is unverified). Common on raiders. |
| `Mindscrew` [R] | Constant pain (+20%); a punishment implant. |
| `PsychicAmplifier` | A psylink [R]: its level is the pawn's psycaster level. |
| `PsychicSensitizer`, `PsychicHarmonizer`, `PsychicReader`, `Neurocalculator`, `LearningAssistant`, `GastroAnalyzer`, `Immunoenhancer`, `Coagulator`, `HealingEnhancer`, `ToughskinGland`, `ArmorskinGland`, `StoneskinGland`, `AestheticShaper`, `AestheticNose`, `LoveEnhancer`, `DetoxifierStomach`, `ReprocessorStomach`, `NuclearStomach`, `CircadianAssistant`, `CircadianHalfCycler` [R] | Royalty utility implants; the label says what each improves. |
| `DetoxifierLung`, `DetoxifierKidney` [B] | Toxic resistance organs. |
| `MechlinkImplant`, `ControlSublinkImplant`, `RemoteRepairerImplant`, `RemoteShielderImplant`, `RepairProbeImplant`, `MechFormfeederImplant`, `BandNode` [B] | Mechanitor implants and band node tuning. |
| `BloodWarmer`, `PilotAssistant`, `VacskinGland`, `SentienceCatalyst` [O] | Odyssey implants: cold tolerance, piloting, vacuum resistance, an animal upgrade. |
| `FleshmassStomach`, `FleshmassLung`, `Tentacle`, `FleshWhip`, `GhoulPlating`, `GhoulBarbs`, `AdrenalHeart`, `CorrosiveHeart`, `MetalbloodHeart`, `RevenantVertebrae` [A] | Anomaly body modifications and ghoul upgrades. |

## Royalty: psycasting

| defName | Meaning |
|---|---|
| `PsychicEntropy` | Neural heat. Below the limit its stage is "safe"; in the overloaded stages it gives a growing chance of a psychic breakdown. |
| `PsychicBreakdown` | The result of staying overloaded: a mood penalty in three grades. |
| `PsychicFocus`, `EntropyLink`, `NeuralHeatRecoveryGain` | Psycast buffs on the caster. |
| `PsychicAnesthesia`, `PsychicBurden`, `PsychicBlindness`, `PsychicVertigo`, `PsychicSuppression`, `HungerMaker` | Psycast debuffs, usually cast on enemies. |
| `NoPain`, `SpeedBoost`, `Joyfuzz`, `PsychicLove` | Psycast buffs on a target. |
| `Abasia` | Paralysis on some quest patients: moving capped at 10%. It ends by itself after 30 to 40 days, with a small daily chance of ending sooner. |

## Ideology

| defName | Meaning |
|---|---|
| `WorkDrive`, `CombatCommand`, `MarksmanCommand`, `ResearchCommand`, `FarmingCommand`, `ProductionCommand`, `MiningCommand`, `PreachHealth`, `ImmunityDrive`, `WorkFocus` | A role ability in effect on its user or target. |
| `CombatCommandBuff`, `MarksmanCommandBuff`, `ResearchCommandBuff`, `FarmingCommandBuff`, `ProductionCommandBuff`, `MiningCommandBuff` | The same ability's effect on pawns near the role holder. |
| `BerserkTrance` | A role holder's self-induced berserk state. See mental-states.md. |
| `Scarification`, `Blindfold`, `TortureCrown` | Ritual scars; a worn blindfold (sight capped at 20%); a worn torture crown (a little pain). |
| `NeuralSupercharge` | One day of +10% consciousness and +25% learning, with 20% more hunger. |
| `BiosculptingSickness` | A few hours of vomiting and weakness connected with biosculpter use. |

## Biotech

| defName | Meaning |
|---|---|
| `PregnantHuman`, `MorningSickness`, `PregnancyMood` | Human pregnancy and its side effects. |
| `PregnancyLabor`, `PregnancyLaborPushing` | Labour. The mother needs a bed and a doctor now. |
| `PostpartumExhaustion`, `Lactating` | After birth. |
| `Stillborn` | A baby born dead. |
| `OvumExtracted`, `Vasectomy`, `ImplantedIUD`, `TubalLigation` | Fertility procedures and their cooldown. |
| `Deathrest`, `InterruptedDeathrest`, `DeathrestExhaustion` | Deathresting; 5 days of weakness for waking early; consciousness capped at 50% for putting deathrest off too long. |
| `HemogenCraving` | Out of hemogen; mood and health penalties until fed. |
| `HemogenAmplified`, `GlucosoidRush`, `PsychofluidRush` | Deathrest building bonuses. |
| `BloodfeederMark` | Bite marks on a pawn that was fed on. |
| `RegenerationComa`, `XenogerminationComa` | Unconscious for days after a regrowth or after a xenogerm implant. Expected, not an emergency. |
| `XenogermReplicating`, `XenogermLossShock` | Genes regrowing after extraction, for 100 to 140 days (extracting again before it ends kills the pawn); shock after losing genes. |
| `BioStarvation`, `VatLearning`, `VatGrowing` | Growth vat states; bio-starvation means the vat ran out of nutrition. |
| `ScanningSickness` | After a subcore scan. |
| `PsychicBond`, `PsychicBondTorn` | Bonded pair bonus; the penalty when the partner dies or is far away for good. |
| `ToxGasExposure`, `PollutionStimulus` | Breathing tox gas; a speed and consciousness boost that builds while in pollution, for pawns with the pollution rush gene. |
| `SelfShutdown`, `MechBoost` | Mech states. |

## Anomaly

| defName | Meaning |
|---|---|
| `Shambler`, `ShamblerCorpse`, `Rising` | A shambler, a corpse that can rise as one, and a corpse in the act of rising. |
| `Ghoul`, `MeatHunger`, `GhoulFrenzy` | A ghoul; its hunger when it goes without raw meat, in three stages (what happens at the top is unverified); its combat frenzy. |
| `Inhumanized` | Inhumanized: no beauty or outdoors need, no opinions of others, half the pain, and much lower Animals, Social and Artistic skill. |
| `CubeInterest`, `CubeWithdrawal`, `CubeComa`, `CubeRage` | Golden cube obsession; the withdrawal when kept from it; a near-unconscious coma; a hidden build-up that ends in a berserk state. |
| `MetalhorrorImplant` | A metalhorror growing inside the pawn. The game hides it from the Health tab until it is discovered; see the note on hidden hediffs below. |
| `RevenantHypnosis`, `AwokenHypnosis` | Hypnotised by a revenant or awoken corpse: consciousness capped at 10%, so helpless, until the entity is dealt with. |
| `DarkPsychicShock`, `PsychicTrance`, `VoidShock`, `BrainwipeComa`, `ResurrectionComa`, `PsychicallyDead` | Unconscious or mindless states from rituals and entities. |
| `DeathRefusal`, `DeathRefusalSickness`, `Regeneration`, `RapidRegeneration`, `Metalblood`, `Voidsight`, `VoidTouched`, `ShardHolder` | Lasting gifts or marks from rituals, serums and the void. |
| `MindNumbSerum`, `JuggernautSerum` | Serum effects. Mind-numb, 2 days: thoughts stop counting, mood rests at 90%, no mental breaks and no inspirations. Juggernaut, 10 days: melee damage x1.5, healing x2, faster movement, with a -10 mood thought. |
| `BloodRage`, `FrenzyField`, `RageSpeed`, `MetalhorrorSpeedBoost` | Aggression or speed effects during blood rain and entity fights. |
| `LightExposure`, `DarknessExposure` | Light exposure slows and weakens an entity that cannot bear light, in stages. Darkness exposure builds on people standing in unnatural darkness; keep colonists in lit places during that event (the exact harm is unverified). |
| `PainField`, `AgonyPulse`, `PleasurePulse`, `NeurosisPulse`, `DisruptorFlash`, `SleepSuppression`, `Psychophage`, `CorpseTorment`, `HoraxianInvisibility` | Area effects of entities, rituals and Anomaly buildings. |
| `DuplicateSickness`, `CrumblingMind`, `CrumbledMind` | Problems that can follow an obelisk duplication. |
| `BlissLobotomy` | Permanent +20 mood; the pawn can no longer do intellectual or skilled manual work and learns at half speed. |
| `BioferriteExtracted` | Cooldown on a held entity after bioferrite extraction. |
| `AwokenCorpse` | An unnatural corpse that has woken. |

## Hidden hediffs

The game keeps some hediffs off the Health tab until a threshold or a discovery: the first stage of `ToxicBuildup` and `ResurrectionPsychosis`, `MetalhorrorImplant`, `CubeRage`, `DarknessExposure`, the first stage of `MeatHunger` and `LightExposure`, and the `Undiagnosed` Anomaly conditions. At the commit this page was written against, `get_pawn` lists every hediff on the pawn without checking that flag, so an agent may see one of these before the player can. Treat such an entry as knowledge the player does not have yet.

## Left out

- `DEV_Unburnable` (a developer tool), and six Anomaly hediffs that are creepjoiner or pre-diagnosis variants of a condition listed above: the four whose defNames contain `Undiagnosed`, `DeathRefusalCreepJoiner` and `OrganDecayCreepjoiner`.
- Nothing else: every other hediff of the six packs is named in a row above. Hediffs added by mods are not covered.

To look one up: `get_def` with the defName (kind `HediffDef`) gives the label, stages and what it changes; `search_defs` with kind `HediffDef` and a word finds a defName from a label.
