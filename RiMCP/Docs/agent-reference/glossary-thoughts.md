# Glossary: thoughts (mood)

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

A thought is one line of a pawn's mood list. `get_pawn` with `include` thoughts returns each group with `defName`, `label`, `moodOffset` (the sum for the group, already with stacking and the pawn's own modifiers), `count`, `kind` (`memory` wears off, `situational` lasts while its cause lasts), `endsInTicks`, `about` (the other pawn) and `precept` (the ideoligion rule it comes from). Mood thresholds and break risk are in needs-mood.md.

The six content packs define 923 thoughts: Core 281, Ideology 433, Biotech 86, Anomaly 65, Royalty 39, Odyssey 19. Roughly a third only change one pawn's opinion of another and never touch mood. This page lists the ones that move mood the most or that an agent will meet daily, with the value the data gives one instance. A value such as -6/-12/-18 is one value per stage, in the order of the stage names given. "d" is the days a memory lasts. Stacked memories count for less each time, up to a limit.

DLC tags: [R] Royalty, [I] Ideology, [B] Biotech, [A] Anomaly, [O] Odyssey; no tag means Core.

## Needs (situational, from the need's level)

| defName | Mood | Meaning |
|---|---|---|
| `NeedFood` | -6/-12/-20/-26/-32/-38/-44 | Hungry, ravenously hungry, then five stages of malnutrition. |
| `NeedRest` | -6/-12/-18 | Drowsy, tired, exhausted. |
| `NeedJoy` | -20/-10/-5/+5/+10 | Recreation from starved to fully satisfied. |
| `NeedComfort` | -3/+4/+6/+8/+10 | Comfort of the furniture used recently. |
| `NeedBeauty` | -15/-10/-5/+5/+10/+15 | Beauty of the surroundings, hideous to gorgeous. |
| `NeedRoomSize` | -10/-5/+5 | Confined, cramped, spacious. |
| `NeedOutdoors` | -9/-7/-5/-3/-1 | Too long under a roof; the worst stages are for being under mountain. |
| `NeedIndoors` | -1/-3/-5/-7/-8 | For pawns who want a roof (undergrounder-like). |
| `DrugDesireInterest`, `DrugDesireFascination` | -2/-4/-6, -4/-8/-12 | A chemical interest or fascination pawn going without drugs. |
| `DrugDesireInterestSatisfied`, `DrugDesireFascinationSatisfied` | +1/+3, +3/+6 | The same pawn after taking some. |
| `NeedLearning`, `NeedPlay` [B] | -20/-10/-5/+5/+10 | A child's learning need; a baby's play need. |
| `KillThirst` [B] | -1 and worse | A pawn with the kill-thirst gene who has not killed lately. |
| `HemogenCraving` [B] | -10/-15/-20 | A hemogen user who has run out. |
| `NeedNeuralSupercharge` [I] | -6 | Precept wants a neural supercharge and the pawn has none. |

## Expectations and standing effects

| defName | Mood | Meaning |
|---|---|---|
| `Expectations` | 0/+6/+12/+18/+24/+30 | Bonus that shrinks as colony wealth rises: sky-high, high, moderate, low, very low, extremely low. Further stages apply to titled pawns [R] (-6/-12). |
| `ExpectationsSlave` [I] | +46/+40/+34/+28 | A slave's expectations bonus. |
| `NewColonyOptimism`, `NewColonyHope` | +10, +5 | Start-of-colony bonuses, 8 d. |
| `MoodOffsetSanguine`, `MoodOffsetOptimist`, `MoodOffsetPessimist`, `MoodOffsetDepressive` | +12, +6, -6, -12 | Permanent, from the natural mood trait. |
| `MoodOffsetTorturedArtist` | -8 | Permanent, from the tortured artist trait. |
| `MoodOffsetVeryHappy`, `MoodOffsetHappy`, `MoodOffsetUnhappy`, `MoodOffsetVeryUnhappy` [B] | +10, +5, -5, -10 | Permanent, from a mood gene. |
| `Joywire` | +30 | Has a joywire implant. |
| `BlissLobotomy` [A] | +20 | Has a bliss lobotomy. |
| `PsychicDrone` | +16/-12/-22/-30/-40 | First stage is a psychic soothe; the rest are drone levels low to extreme. Scaled by psychic sensitivity. Applies to one gender during a drone or soothe event. |
| `PsychicEmanatorSoothe` | +5 | Near a psychic emanator. |
| `Aurora` | +14 | Outdoors under an aurora. |
| `ToxicFallout` | -5 | During toxic fallout. |
| `NoxiousHaze` [B] | -5 | During acidic smog. |
| `HateChantDrone` [A] | -5/-10/-20/-30/-45 | Cultists are hate chanting on the map; grows with their number and time. |
| `UnnaturalDarkness` [A], `DeathPall` [A], `GrayPall` [A] | -5, -4/-8, -3/-6 | Anomaly map conditions. |
| `SpaceHabitat_Mood` [O], `ResettledRecently` [O] | -2/+4, +4/+2/-3/-6 | Precept-driven feelings about living in space and about moving on. |

## Environment and comfort

| defName | Mood | Meaning |
|---|---|---|
| `EnvironmentCold`, `EnvironmentHot` | -4/-8/-12/-16 | Air temperature outside the pawn's comfortable range, by how far. |
| `EnvironmentDark` | -5 | Awake in darkness. |
| `SoakingWet` | -3 | Rained on or waded; short. |
| `Naked` | -6 | No clothes on the parts the pawn's rules want covered. |
| `ApparelDamaged` | -3/-5 | Wearing apparel under 50% (first stage) or under 20% (second stage) of its hit points. |
| `DeadMansApparel` | -5/-8/-11/-14 | Wearing one to four or more tainted items (taken from a corpse). |
| `HumanLeatherApparelSad`, `HumanLeatherApparelHappy` | -2 to -8, +2 to +8 | Wearing human leather; happy for cannibals and bloodlusters. |
| `WrongApparelGender` | -5 | Wearing apparel styled for the other gender. |
| `Pain`, `MasochistPain` | -5/-10/-15/-20, +5/+10/+15/+20 | Pain level; reversed for a masochist. |
| `Sick` | -5 | Has any illness that counts as being sick. |
| `MissingTongue` | -8 | Tongue missing. |
| `RotStink`, `RotStinkLingering` | -10/-16, -6 | In rot stink gas; just after leaving it. |
| `ColonistLeftUnburied` | -10 | A colonist's corpse is lying unburied. |
| `PrisonCell`, `PrisonBarracks` | -2 to +8, -4 to +6 | A prisoner's room, by impressiveness. |
| `HospitalPatientRoomStats` | -4 to +6 | A patient's hospital room, by impressiveness. |
| `SleptInBedroom`, `SleptInBarracks` | -2 to +8, -7 to +4 | Memory of the room slept in, by impressiveness, 1 d. |
| `AteInImpressiveDiningRoom`, `JoyActivityInImpressiveRecRoom` | +2 to +8 | Memory of a good dining or rec room, 1 d. |
| `SleptOutside`, `SleptOnGround`, `SleptInCold`, `SleptInHeat` | -4 each | How the pawn last slept, 1 d. |
| `SleepDisturbed` | -1 | Woken by someone walking by; stacks to 3. |
| `AteWithoutTable` | -3 | Ate with no table in reach, 1 d. |
| `WantToSleepWithSpouseOrLover` | -4 | Has a partner but sleeps apart. |
| `Greedy`, `Jealous`, `Ascetic` | -8 to 0, -8, +5 to -5 | Bedroom thoughts of those traits. |
| `NightOwlDuringTheDay`, `NightOwlDuringTheNight` | -10, +16 | Night owl awake in daytime or at night. |
| `UndergrounderIndoors`, `UndergrounderUnderground`, `UndergrounderOutdoors` | +3, +4, -3 | Undergrounder trait. |
| `ClothedNudist`, `HappyNude` | -3, +20 | Nudist trait. |
| `BrawlerUnhappy` | -10 | A brawler holding a ranged weapon. |
| `ProsthophileHappy`, `ProsthophileNoProsthetic`, `ProsthophobeUnhappy` | +4 to +13, -4, -10 to -35 | Body modder with or without artificial parts; body purist with them, by count. |
| `DoingPassionateWork` | +8/+14 | Working at a skill with a minor or major passion. |
| `Pyrophobia` [B] | -10 | A fire-fearing pawn near fire. |
| `SunlightSensitivity_Mild`, `SunlightSensitivity_Major` [B] | -6, -12 | Gene: in sunlight. |
| `CryingBaby`, `MyCryingBaby`, `GigglingBaby`, `MyGigglingBaby` [B] | -8, -4, +4, +8 | A baby nearby. |
| `EntityInRoom`, `ImprisonedWithEntity` [A] | -15 | Sleeping, or imprisoned, in a room with a held entity. |

## Food and drugs (memories)

| defName | Mood | Meaning |
|---|---|---|
| `AteLavishMeal`, `AteFineMeal` | +12, +5 | 1 d. |
| `AteNutrientPasteMeal`, `AteRawFood`, `AteKibble`, `AteRottenFood`, `AteCorpse` | -4, -7, -12, -10, -12 | 1 d. |
| `AteInsectMeatDirect`, `AteInsectMeatAsIngredient` | -6, -3 | 1 d. |
| `AteHumanlikeMeatDirect`, `AteHumanlikeMeatAsIngredient` | -20, -15 | Cannibalism, 1 d. The `...Cannibal` variants give +20 and +15 to a cannibal. |
| `AteTwistedMeat` [A] | -10 | 1 d. |
| `AteBabyFood` [B] | -5 | An adult ate baby food. |
| `AteFoodInappropriateForTitle` [R] | -8 | A titled pawn ate food below its title. |
| `Inebriated`, `Hungover` | +10/+14/+20/+26, -3/-6/-12 | Alcohol, by stage. |
| `SmokeleafHigh`, `PsychiteTeaHigh`, `FlakeHigh`, `YayoHigh`, `GoJuiceHigh`, `AmbrosiaHigh` | +13, +12, +35, +35, +5, +5 | While the high lasts. |
| `PsilocapHigh` [O] | +5/+14/+24 | By stage. |
| `AlcoholWithdrawal`, `PsychiteWithdrawal`, `GoJuiceWithdrawal`, `WakeUpWithdrawal`, `SmokeleafWithdrawal`, `AmbrosiaWithdrawal` | -35, -35, -22, -22, -20, -10 | While in withdrawal. See drugs.md. |
| `ForcedMeToTakeDrugsMood`, `ForcedMeToTakeLuciferiumMood` | -20 | Given a drug against a teetotaler's will, 6 d. |

## Death, loss and violence (memories)

| defName | Mood | Meaning |
|---|---|---|
| `KnowColonistDied` | -3 | A colonist died, 6 d, stacks to 5. |
| `PawnWithGoodOpinionDied`, `PawnWithBadOpinionDied` | -10, +10 | A friend or a rival died. |
| `MySonDied`, `MyDaughterDied`, `MyHusbandDied`, `MyWifeDied` | -20 | Family death thoughts run from -20 (child, spouse) through -18 (fiance), -16 (lover), -14 (sibling), -12 (grandchild), -8 (parent) to -4 or -5 (other kin). The other names follow the pattern `My<Relation>Died`. |
| `My<Relation>Lost` (for example `MySonLost`), `ColonistLost`, `PawnWithGoodOpinionLost` | same scale, -6, -10 | The same when the person was lost alive (kidnapped, left behind) instead of dying. |
| `BondedAnimalDied`, `BondedAnimalLost`, `BondedAnimalBanished`, `BondedAnimalReleased` | -8, -8, -6, -5 | Loss of a bonded animal. |
| `WitnessedDeathAlly`, `WitnessedDeathFamily`, `WitnessedDeathNonAlly` | -5, -6, -3 | Saw someone die. |
| `ObservedLayingCorpse`, `ObservedLayingRottingCorpse` | -4, -6 | Saw a corpse lying about, half a day. Bury or burn corpses. |
| `KnowGuestExecuted`, `KnowColonistExecuted` | -2 to -6 | Someone was executed, euthanised or killed for organs; the stage says which. |
| `KnowPrisonerDiedInnocent` | -5 | An innocent prisoner died in custody. |
| `KnowGuestOrganHarvested`, `KnowColonistOrganHarvested`, `MyOrganHarvested` | -5, -5, -30 | Organ harvesting. |
| `KnowPrisonerSold` | -3 | A prisoner was sold. |
| `ButcheredHumanlikeCorpse`, `KnowButcheredHumanlikeCorpse` | -6, -6 | Butchered a person; knows the colony did. |
| `ColonistBanished`, `ColonistBanishedToDie`, `PrisonerBanishedToDie`, `DeniedJoining` | -3, -6, -4, -3 | Banishment and refusing a joiner. |
| `FailedToRescueRelative`, `RescuedRelative`, `Rescued` | -18, +18, +18 | Quest and rescue outcomes, 30 d. |
| `KilledHumanlikeBloodlust`, `WitnessedDeathBloodlust`, `HarvestedOrgan_Bloodlust` | +12, +8, +4 | Bloodlust trait. |
| `DefeatedHostileFactionLeader`, `DefeatedMechCluster`, `DefeatedInsectHive` | +10, +4, +4 | Victories. |
| `KilledChild` [B] | -6 | Killed a child. |
| `Stillbirth`, `Miscarried`, `PartnerMiscarried` [B] | -15, -12, -12 | Pregnancy loss. |
| `BabyBorn` [B] | +8 | A healthy birth. |
| `PsychicBondTorn` [B] | -25 | Bonded partner died, 30 d. |

## Social and events (memories)

| defName | Mood | Meaning |
|---|---|---|
| `Catharsis` | +40 | After a mental break ends, 3 d. See mental-states.md. |
| `VoidCatharsis` [A] | +30 | The same for an inhumanized pawn, 3 d. |
| `InsultedMood`, `KindWordsMood` | -5, +5 | From a chat, 2 d, stacks to 10. |
| `RebuffedMyRomanceAttemptMood`, `FailedRomanceAttemptOnMeLowOpinionMood` | -5, -3 | Romance attempts. |
| `BrokeUpWithMeMood`, `CheatedOnMeMood`, `DivorcedMeMood`, `RejectedMyProposalMood` | -15, -20, -20, -18 | Relationship events, 25 to 30 d. |
| `GotMarried`, `AttendedWedding` | +40, +20 | Wedding. |
| `AttendedParty`, `AttendedConcert`, `HeldConcert` | +8 | Gatherings, 10 d. |
| `TerribleSpeech`, `UninspiringSpeech`, `EncouragingSpeech`, `InspirationalSpeech` | -8, -4, +5, +10 | Heard a leader's speech, 8 d. |
| `Nuzzled` | +4 | Nuzzled by an animal, 1 d, stacks to 3. |
| `WasImprisoned` | -6 | Was held prisoner, 12 d. |
| `FreedFromSlavery` | +15 | 20 d. |
| `ReleasedHealthyPrisoner` | +2 | The colony let a prisoner go. |
| `SoldMyBondedAnimalMood` | -10 | 60 d. |
| `ArtifactMoodBoost` | +15 | From a psychic soothe pulser. |
| `PyroUsed`, `PyromaniacNearFire`, `PyromaniacHappy` | +8, +2, +2 | Pyromaniac trait. |
| `BondedAnimalMaster`, `NotBondedAnimalMaster` | +5, -3 | Whether the pawn is master of its bonded animal. |
| `GainedTitle`, `LostTitle` [R] | +8, -8 | Royal title changes, 7 d. |
| `DecreeMet`, `DecreeFailed` [R] | +6, -4 | A noble's decree. |
| `TitleNoThroneRoom`, `TitleThroneroomRequirementsNotMet`, `TitleNoPersonalBedroom`, `TitleBedroomRequirementsNotMet`, `TitleApparelRequirementNotMet`, `TitleApparelMinQualityNotMet` [R] | -8, -8, -6, -6, -4, -4 | A titled pawn's demands not met. See royalty.md. |
| `OtherTravelerDied`, `OtherTravelerArrested`, `OtherTravelerSurgicallyViolated`, `OtherTravelerLeftBehind` [R] | -12 | A quest lodger's companion was harmed. |
| `NeuroquakeEcho`, `AnimaScream` [R] | -12, -6 | After a neuroquake; after an anima tree was cut. |
| `PsychicRitualVictim`, `InvolvedInPsychicRitual_Abhorrent` [A] | -18, -12 | Psychic ritual effects on the target and on unwilling participants. |
| `PlayedWithCube`, `CubeWithdrawl` [A] | +15, -15/-20/-30 | Golden cube. The defName is spelled `CubeWithdrawl`. |

## Ideology precept thoughts

Most of Ideology's 433 thoughts come in families named `<Subject>_<Grade>`, where the grade is the precept's stance: `Abhorrent`, `Horrible`, `Disapproved`, `Prohibited` (negative, strongest first), or `Approved`, `Preferred`, `Respected`, `Honorable`, `Exalted`, `Required`, `Essential` (positive or demanding). A `_Know_` name is the thought of others who learn of the act; a `_Mood` suffix marks the mood part and the bare `_Know_` form is opinion only. The reply's `precept` field names the rule. Rules that block work are in ideology.md.

| Family (examples) | Mood | Meaning |
|---|---|---|
| `IngestedDrug_Horrible`, `IngestedRecreationalDrug_Horrible`, `IngestedHardDrug_Horrible` | -15 | Took a drug the precept forbids, 3 d. |
| `AdministeredDrug_Horrible`, `AdministeredRecreationalDrug_Horrible`, `AdministeredHardDrug_Horrible` | -15 | Gave someone such a drug, 3 d. |
| `AteMeat_Abhorrent` / `_Horrible` / `_Disapproved` | -24, -12, -4 | Ate meat against a vegetarian precept. |
| `AteNonMeat_Abhorrent` / `_Horrible` / `_Disapproved` | -16, -10, -4 | Ate plants against a carnivore precept. |
| `AteHumanMeat_Abhorrent` / `_Horrible` / `_Disapproved`, `AteHumanMeat_Preferred` / `_RequiredStrong` / `_RequiredRavenous` | -20, -12, -5; +2, +4, +6 | Cannibalism by precept. `NoRecentHumanMeat_*` (-2 to -8) is the demand going unmet. |
| `ButcheredHuman_*`, `HumanLeatherApparel_*` | -12 to +8 | Butchering people and wearing their leather, by precept. |
| `HarvestedOrgan_Abhorrent` / `_Horrible`, `HarvestedOrgan_Know_*_Mood` | -30, -15; -10, -4 | Organ harvesting, for the surgeon and for those who know. |
| `InstalledProsthetic_Abhorrent`, `HasProsthetic_Abhorrent`, `HasProsthetic_Approved`, `HasNoProsthetic_Disapproved` | -30, -18, +1 to +3, -3 | Body modification precepts. |
| `SlaughteredAnimal_*`, `KilledInnocentAnimal_*` | -1 to -15 | Killing animals against the precept. |
| `CutTree_Horrible` / `_Disapproved`, `CutTree_Know_*_Mood`, `TreesDesired`, `TreeDensityReduced` | -10, -5; -1 to -4; +9 to -5; 0 to -20 | Tree precepts: cutting, wanting trees nearby, clearing the map. |
| `Mined_Horrible` / `_Disapproved` | -20, -3 | Mining against the precept. |
| `ExecutedPrisoner_Horrible`, `InnocentPrisonerDied_Abhorrent`, `ExecutedPrisoner_Respected`, `NoRecentExecution` | -15, -20, +10, -3 | Execution precepts. |
| `EnslavedPrisoner_Horrible` / `_Disapproved` / `_Honorable`, `Slavery_*_SlavesInColony`, `SoldSlave_*`, `WasEnslaved` | -10, -5, +4; -3 to +1; varies; -6 | Slavery precepts. |
| `HasAutomatedTurrets_Prohibited` / `_Horrible` / `_Disapproved` | -12, -8, -4 | The colony has turrets against the precept. |
| `IdeoDiversity_Abhorrent` / `_Horrible` / `_Disapproved` / `_Approved` / `_Respected` / `_Exalted` | -9 to +9 | Share of colonists with another ideoligion. |
| `CharityRefused_*`, `CharityFulfilled_*` | -2 to -12, +1 to +4 | Turning away or helping beggars, refugees and the like under a charity precept. |
| `Blindness_*`, `Scarification_*`, `Pain_Idealized`, `Skullspike_*`, `Darklight_Preferred_*`, `SlabBed_Preferred`, `HighLife`, `Ranching_*`, `WearingDesiredApparel_*`, `RecentConquest_*`, `ParticipatedInRaid_*`, `GotLovin_*` | varies | Smaller precept families; the label and `precept` field explain them. |
| `IdeoRoleEmpty`, `IdeoRoleLost`, `IdeoRoleApparelRequirementNotMet` | -5, -15, -4 | A required role is unfilled; the pawn lost its role; role apparel missing. |
| `IdeoBuildingMissing`, `IdeoBuildingDisrespected` | -4 | A required ideoligion building is missing or in a poor room. |
| `RelicsCollected`, `RelicLost`, `RelicDestroyed` | +15, -5, -5 | Relic quest results. |
| `AgeReversalDemanded` | -4/-7/-10 | Precept wants a biosculpter age reversal that is overdue. |
| Ritual results such as `FunFestival`, `TerribleFuneral`, `SpectacularSacrifice`, `BoringParty` | varies | Memory of a ritual by its outcome quality; names are `<Quality><Ritual>`. |

## Biotech, Anomaly and Odyssey extras

| defName | Mood | Meaning |
|---|---|---|
| `PregnancyMood_Collapse`, `PregnancyMood_Down`, `PregnancyMood_Up`, `PregnancyMood_High` [B] | -14, -8, +4, +8 | Pregnancy mood swings. |
| `DeathrestExhaustion` [B] | -12 | Overdue for deathrest. |
| `MyChildHappy`, `MyChildSad`, `MyChildrenHappy`, `MyChildrenSad` [B] | +6, -6, +8, -8 | A parent's view of its children's mood. |
| `BabySick`, `ChildInGrowthVat`, `EnslavedChild` [B] | -8, -4, -8 | Parent worries. |
| `PsychicBondProximity` [B] | +12/-10 | Bonded partner near or far. |
| `Recluse` [B] | +12/+6/-4/-8 | Recluse trait, by colony size. |
| `HateAura` [B] | -16/-10/-4 | An apocriton is on the map. |
| `Inhumanizing_Required_Human` [A] | -8 | Precept wants inhumanization. |
| `HeardInhumanRambling`, `SpokeToDisturbingMood` [A] | -2, -4 | Unsettling talk. |
| `DarknessLifted`, `VoidClosed`, `EmbracedTheVoid`, `ClosedTheVoid` [A] | +8, +8, +14, +14 | After Anomaly events end. |
| `JuggernautSerum`, `DeathRefusalSickness` [A] | -10, -8 | Side effects. |
| `ToxWater`, `HotSpring`, `BlowingSand` [O] | -8, +2, -3 | Standing in tox water, a hot spring, a sandstorm. |

## Left out

- About 300 opinion-only thoughts (they change how one pawn regards another: insulted me, rescued me, same or different ideoligion, appearance, relationship terms). They matter for social fights, romance and recruitment opinion but not for mood.
- The remaining members of each Ideology precept family, ritual outcome thoughts one by one, bonded-weapon thoughts [R], music-listening thoughts [R], xenotype and bloodfeeder precept thoughts [B], growth-vat and child-labour precept thoughts [B], cube sculpture and tome thoughts [A], fishing precept thoughts [O], and `DebugGood`/`DebugBad`.

To look one up: `get_def` with the defName (kind `ThoughtDef`) gives its stages and duration; `search_defs` with kind `ThoughtDef` and a word from the label finds the defName.
