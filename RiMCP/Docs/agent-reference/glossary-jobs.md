# Glossary: jobs, duties and group jobs

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

A pawn's `currentJob.defName` (and each `queuedJobs[].defName`) is a JobDef. `currentJob.report` is the game's own sentence for it, with the target filled in, and is usually enough; this page is for reading the bare defName, for the `job` watch field, and for telling "working" from "idle" from "in trouble". A group of visitors or raiders reports the class of its group job as `lordJob` (see the last section).

All 320 JobDefs of the six content packs are listed. DLC tags: [R] Royalty, [I] Ideology, [B] Biotech, [A] Anomaly, [O] Odyssey; no tag means Core. For anything not explained here use `get_def` or `search_defs` with kind `JobDef`.

## Idle, waiting and moving

| defName | Meaning |
|---|---|
| `Wait_Wander`, `GotoWander` | Idle: standing a moment, then strolling to a nearby spot. A colonist alternating between these two has found no work, need or recreation to do. The game's idle-colonist alert (`Alert_ColonistsIdle`) is about this. RimMCP's `idle` watch field is true for a pawn that is neither dead nor downed and has no job or one of `Wait_Wander`, `GotoWander`, `Wait`, `Wait_MaintainPosture`, `Wait_Asleep`. |
| `Wait` | Standing still for a set time. Seen on a drafted pawn told to hold, a pawn waiting for a door or a turn, and many short pauses. Not a problem by itself. |
| `Wait_Combat` | Drafted and standing ready: the pawn fires at or strikes hostiles that come into reach by itself. |
| `Wait_MaintainPosture` | Held in place in its current posture: a patient being tended, an animal being milked or sheared, a pawn being dressed, a stunned pawn. |
| `Wait_Downed` | Downed and lying where it fell. It needs rescue or capture; see health.md. |
| `Wait_Asleep` | Sleeping on the spot as part of a group order (for example raiders or mechs that sleep until disturbed). |
| `Wait_AsleepDormancy` | Dormant building-like sleep of mechanoids, insects and similar until woken by damage, proximity or a timer. |
| `Wait_SafeTemperature`, `GotoSafeTemperature` | Staying in, or walking to, a place whose temperature will not harm it. A sign the pawn's surroundings are dangerously hot or cold. |
| `Wait_WithSleeping` [B] | A mech idling near its overseer; it may sleep while waiting. |
| `StandAndStare` | Standing and staring (some entity and ritual behaviours). |
| `IdleWhileDespawned` | Placeholder for a pawn that is not on the map (inside a container, caravan or building). |
| `Carried` | Being carried by another pawn. |
| `Goto` | Walking to a cell: a drafted move order, or travel as part of a group order. |
| `GotoMindControlled` | Walking under a disorienting effect, not by its own choice. |
| `Follow`, `FollowClose` | Following another pawn (an animal following its master, an escort). |
| `FollowRoper` | A roped animal following the pawn leading it. |
| `GoForWalk` | Recreation: taking a walk. |
| `GotoOxygenatedArea` [O] | Walking out of vacuum to somewhere with air. Urgent for the pawn; see odyssey.md. |
| `GotoPatrolDest` [O] | Walking a patrol route. |
| `GotoShip`, `LeaveShip` [O] | Boarding or leaving a ship or shuttle. |

## Needs: eating, sleeping, recreation

| defName | Meaning |
|---|---|
| `Ingest` | Eating, drinking or taking a drug (the target says which). |
| `LayDown` | In bed or on the ground to sleep, or lying as a patient. |
| `LayDownAwake` | Lying down without sleeping (kept in bed by a group order or ritual). |
| `LayDownResting` | Lying down to rest without a need for sleep (bed rest). |
| `Vomit` | Vomiting; a few seconds lost. Caused by illness, drugs, pregnancy or foul sights. |
| `Lovin` | Two partners in a shared bed; gives a mood bonus. |
| `Meditate`, `Pray`, `MeditatePray` [I] | Solitary relaxation recreation, or psyfocus meditation [R] when scheduled or told to. |
| `Reign` [R] | A titled pawn meditating on its throne. |
| `Skygaze`, `Skydreaming` [B], `BuildSnowman`, `VisitGrave`, `ViewArt`, `GoSwimming` [O], `NatureRunning` [B] | Solitary recreation. `Skydreaming` and `NatureRunning` are child learning activities. |
| `SocialRelax`, `StandAndBeSociallyActive`, `GotoAndBeSociallyActive` [I] | Social recreation at a table or gathering spot, or mingling at a party or ritual. |
| `VisitSickPawn` | Recreation spent cheering up a patient in bed. |
| `Play_Horseshoes`, `Play_Hoopstone`, `Play_GameOfUr`, `Play_Chess`, `Play_Billiards`, `Play_Poker` | Recreation at a game building. |
| `WatchTelevision`, `UseTelescope`, `Play_MusicalInstrument` | Recreation at that building. |
| `Reading` | Reading a book: recreation, or skill or research gain from the book kind. |
| `Dance` [I], `EatAtCannibalPlatter` [I], `PrepareSkylantern` [I] | Taking part in a ritual or party. |
| `GoldenCubePlay` [A], `BuildCubeSculpture` [A] | Compelled play with the golden cube, or building a sculpture during its mental state. See anomaly.md. |

## Hauling and inventory

| defName | Meaning |
|---|---|
| `HaulToCell` | Carrying a thing to a stockpile or storage cell. |
| `HaulToContainer` | Carrying a thing into a container: building materials to a blueprint or frame, a corpse to a grave, items into a shelf-like holder. |
| `HaulToTransporter`, `HaulToPortal` | Loading a transport pod or shuttle, or carrying things into a portal such as a pit gate or cave entrance. |
| `HaulCorpseToPublicPlace` | A pawn in a corpse obsession break carrying a corpse to a table or public spot. See mental-states.md. |
| `HaulToAtomizer` [B], `EmptyWasteContainer` [B] | Feeding wastepacks to an atomizer; emptying a full waste container. |
| `CarryGenepackToContainer` [B] | Carrying a genepack to a gene bank. |
| `UnloadInventory`, `UnloadYourInventory` | Unloading a pack animal or carried pawn; a pawn emptying what it carries after a caravan or pickup. |
| `TakeInventory`, `TakeCountToInventory`, `TakeFromOtherInventory`, `PickupToHold` | Picking something up into inventory (drugs or medicine to carry, an ordered pickup). |
| `GiveToPackAnimal`, `GiveToPawn` [I] | Handing an item to a pack animal or another pawn. |
| `DropEquipment`, `RemoveApparel`, `Wear`, `Equip`, `ForceTargetWear` | Dropping a weapon, undressing, dressing, picking up a weapon, dressing another pawn (for example a prisoner). |
| `Strip` | Taking everything off a pawn or corpse. |
| `Open` | Opening a casket, crate or similar container. |
| `EmptyThingContainer`, `ExtractToInventory` [I] | Taking the contents out of a container. |
| `DeliverToCell`, `DeliverToBed`, `DeliverToAltar` [I] | Carrying a pawn to a spot, bed or altar for a ritual or group order. |
| `UseOutfitStand`, `PutApparelOnOutfitStand` [O] | Swapping clothes with, or loading, an outfit stand. |

## Construction, mining, plants

| defName | Meaning |
|---|---|
| `PlaceNoCostFrame` | Turning a blueprint that needs no materials into a frame. |
| `FinishFrame` | Building: doing construction work on a frame that has its materials. |
| `Deconstruct`, `DeconstructForBlueprint`, `Uninstall` | Taking a building apart, clearing one in the way of a blueprint, or packing one up to move. |
| `Repair` | Restoring hit points to a damaged building. |
| `FixBrokenDownBuilding` | Replacing the component in a broken-down building. See power.md. |
| `BuildRoof`, `RemoveRoof` | Roof area work. |
| `SmoothFloor`, `SmoothWall`, `RemoveFloor`, `RemoveFoundation` | Smoothing stone, lifting flooring, removing bridges or substructure. |
| `PaintBuilding`, `PaintFloor`, `RemovePaintBuilding`, `RemovePaintFloor` | Painting with dye, or removing paint. |
| `FillIn` | Filling in a pit or burrow. |
| `Seal` [O] | Sealing a breach or vent. |
| `Mine` | Digging out rock or ore. |
| `OperateDeepDrill`, `OperateScanner` | Manning a deep drill, or a ground-penetrating or long-range scanner. |
| `Sow`, `Harvest`, `HarvestDesignated` | Planting a growing zone or pot; harvesting ripe crops; harvesting a plant the player marked. |
| `CutPlant`, `CutPlantDesignated` | Cutting plants (clearing, chopping trees), by zone need or by designation. |
| `PlantSeed`, `Replant`, `ExtractTree` | Planting a special seed or pod, replanting a minified tree, digging a tree out to move it. |
| `PruneGauranlenTree` [I], `ChangeTreeMode` [I] | Tending a Gauranlen tree's connection; switching its dryad caste. |
| `ClearSnow` | Clearing snow or sand from a clear area. |
| `ClearPollution` [B] | Packing pollution off the ground into wastepacks. |
| `Clean` | Cleaning filth. |
| `Forage` [O] | An animal foraging food for the colony. |
| `Fish` [O], `FishAnimal` [O] | Fishing in a fishing zone (a colonist; an animal). |

## Production, research, machines

| defName | Meaning |
|---|---|
| `DoBill` | Working a bill at a workbench, or performing surgery (an operation is a bill on the patient). See work-and-bills.md and medical.md. |
| `Research` | Researching at a research bench. |
| `StudyItem`, `StudyInteract`, `AnalyzeItem` | Studying or analysing a special item or building for research progress. |
| `ApplyTechprint` [R] | Applying a techprint at a research bench. |
| `ReadDatacore` [B] | Decrypting a mechanitor datacore. |
| `Hack` | Hacking a terminal, door or similar. |
| `Refuel`, `RefuelAtomic`, `RearmTurret`, `RearmTurretAtomic`, `Reload` | Carrying fuel or shells to a building; reloading a reloadable weapon or pack. |
| `EjectFuel` | Emptying a building's fuel. |
| `FillFermentingBarrel`, `TakeBeerOutOfFermentingBarrel` | Brewing steps. |
| `TakeBioferriteOutOfHarvester` [A] | Emptying a bioferrite harvester. |
| `Flick` | Switching a building on or off as designated. |
| `ManTurret` | Operating a mortar or other manned turret. |
| `UseCommsConsole` | Calling a faction or trade ship. |
| `InteractThing`, `UseItem`, `UseArtifact`, `UseNeurotrainer` | Activating a building or using a one-shot item. |
| `Maintain` | An insect tending its hive. |
| `InspectGravEngine` [O], `PilotConsole` [O] | Gravship work. See gravship.md. |
| `CreateXenogerm` [B] | Assembling a xenogerm at the gene assembler. |

## Medical and rescue

| defName | Meaning |
|---|---|
| `TendPatient` | Treating wounds or illness (also self-tending). |
| `FeedPatient` | Feeding a patient who cannot feed itself. |
| `Rescue` | Carrying a downed pawn to a medical or own bed. |
| `TakeToBedToOperate` | Bringing a pawn to a bed for queued surgery. |
| `TakeDownedPawnToBedDrafted`, `CarryDownedPawnDrafted` | A drafted pawn carrying a downed pawn to a bed or to a chosen spot. |
| `CarryDownedPawnToExit`, `CarryDownedPawnToPortal` | Carrying a downed ally off the map or into a portal (raiders and visitors do this for their wounded). |
| `CarryToCryptosleepCasket`, `CarryToCryptosleepCasketDrafted`, `EnterCryptosleepCasket` | Putting a pawn into, or entering, a cryptosleep casket. |
| `InstallImplant`, `InstallMechlink` [B], `RemoveMechlink` [B] | Applying an implant item directly, without surgery. |
| `Resurrect` | Using a resurrector serum on a corpse. |
| `BeatFire`, `ExtinguishFiresNearby` | Firefighting. |
| `ExtinguishSelf` | On fire and trying to put itself out. |
| `EnterBiosculpterPod` [I], `CarryToBiosculpterPod` [I], `GetNeuralSupercharge` [I] | Biosculpter and neural supercharger use. |
| `EnterBuilding` [B], `CarryToBuilding` [B] | Entering, or carrying a pawn into, a growth vat, gene extractor, subcore scanner or similar. |
| `AbsorbXenogerm` [B], `GetReimplanted` [B] | Receiving another pawn's xenogerm. |
| `Deathrest` [B] | A deathrester in its long rest. Interrupting it is harmful; see biotech.md. |
| `TendEntity` [A] | Treating a held entity. |

## Prisoners, slaves and guests

| defName | Meaning |
|---|---|
| `Arrest`, `CarryToPrisonerBedDrafted` | Arresting a pawn and taking it to a prisoner bed. The target may resist. |
| `Capture` | Carrying a downed pawn to a prisoner bed. |
| `EscortPrisonerToBed`, `TakeWoundedPrisonerToBed` | Moving a prisoner to its assigned bed or to a medical prisoner bed. |
| `DeliverFood` | Bringing food to a prisoner's room. |
| `PrisonerAttemptRecruit` | A warden talk: lowering resistance, then the recruit attempt. See prisoners.md. |
| `PrisonerConvert` [I], `PrisonerEnslave` [I], `PrisonerReduceWill` [I] | Warden talks for conversion, enslavement and will. |
| `PrisonerInterrogateIdentity` [A] | Questioning a prisoner about who they are. |
| `PrisonerBloodfeed` [B] | A bloodfeeder feeding on a prisoner. |
| `ReleasePrisoner` | Walking a prisoner out to be freed. |
| `PrisonerExecution`, `GuiltyColonistExecution`, `SlaveExecution` [I] | Carrying out an execution. |
| `SlaveSuppress` [I], `SlaveEmancipation` [I] | Raising a slave's suppression; freeing a slave. |
| `InducePrisonerToEscape`, `InduceSlaveToRebel` [I] | A pawn in a jailbreaker break, or a rebel, working on a prisoner or slave. A warning sign. |
| `TradeWithPawn`, `DismissTrader` | Trading with a visiting caravan's trader; sending the caravan away. |
| `OfferHelp` | Speaking to refugees or travellers to offer aid (a quest interaction). |
| `TalkCreepJoiner` [A] | Talking to a creepjoiner to accept or reject them. |

## Animals

| defName | Meaning |
|---|---|
| `Hunt` | A hunter stalking and shooting marked prey, then hauling the carcass. |
| `PredatorHunt` | A predator hunting prey. If the target is a colonist or colony animal this is an attack; see combat-threats.md. |
| `Slaughter`, `Milk`, `Shear` | Handler work on a colony animal. |
| `Tame`, `Train` | A handler's taming or training attempt. |
| `RopeToPen`, `RopeRoamerToUnenclosedPen`, `RopeRoamerToHitchingPost`, `Unrope` | Leading a pen animal to a pen or hitching spot; untying it. |
| `ReturnedCaravan_PenAnimals` | Penning animals after a caravan returns. |
| `ReleaseAnimalToWild` | Leading a colony animal out to be released. |
| `Nuzzle`, `Mate`, `LayEgg` | Animal behaviours: nuzzling a colonist (mood bonus), breeding, laying an egg. |
| `ReturnToGauranlenTree` [I], `MergeIntoGaumakerPod` [I], `CreateAndEnterCocoon` [I], `CreateAndEnterHealingPod` [I] | Dryad behaviours. |

## Combat, fleeing and hostile acts

| defName | Meaning |
|---|---|
| `AttackMelee` | Closing with and striking a target. Also what berserk, manhunter and social-fight-like states use. |
| `AttackStatic` | Shooting (or striking) a target from where it stands. |
| `UseVerbOnThing`, `UseVerbOnThingStatic`, `UseVerbOnThingStaticReserve` | Using a weapon or tool action on a target, moving up if needed or from the spot. |
| `CastAbilityOnThing`, `CastAbilityOnThingUninterruptible`, `CastAbilityOnThingMelee`, `CastAbilityTouch`, `CastAbilityOnWorldTile`, `CastJump`, `CastAbilityOnThingWithoutWeapon` [B], `CastAbilityOnThingWithoutWeaponInterruptible` [B], `CastAbilityGoToThing` [B] | Using an ability (psycast, gene, role or mech ability) on a target. |
| `SocialFight` | Two pawns brawling after an insult. It ends by itself; injuries are usually light. See mental-states.md. |
| `Flee` | Running from danger to a safer cell (non-fighters with the Flee response, wild animals, routed raiders). |
| `FleeAndCower`, `FleeAndCowerShort` [A] | Running, then cowering on the spot. |
| `ExitMapFlying` | A flying animal leaving the map. |
| `Steal`, `Kidnap` | A raider carrying off an item or a downed pawn. Stopping the carrier before the map edge saves it. |
| `Ignite` | Deliberately setting something on fire (fire-starting spree, raiders). |
| `Insult` | Walking up to insult someone (insulting spree). |
| `SmashThing` [A] | Deliberately breaking a building or item. |
| `SelfDetonate` [O] | About to explode on purpose. Keep clear. |
| `HateChanting` [A] | A cultist chanting; many chanters raise a mood penalty over the map. |
| `ChimeraSwitchToAttackMode` [A], `RevenantAttack` [A], `RevenantWander` [A], `RevenantEscape` [A], `RevenantSleep` [A], `UnnaturalCorpseAttack` [A], `UnnaturalCorpseSkip` [A], `DevourerDigest` [A], `NociosphereDepart` [A] | Entity behaviours. See anomaly.md. |

## Mechanoids and mechanitor (Biotech)

| defName | Meaning |
|---|---|
| `MechCharge`, `HaulMechToCharger` | A mech recharging; carrying a drained mech to a charger. |
| `SelfShutdown` | A mech out of work or energy, dormant and slowly recharging. |
| `RepairMech`, `RepairMechRemote`, `ShieldMech` | The mechanitor repairing or shielding a mech. |
| `ControlMech`, `DisassembleMech` | Taking control of a mech; breaking one down. |
| `ReleaseMechs` | A carrier mech releasing its small mechs. |
| `Deactivated` [O] | A mech or drone that is switched off. |

## Children and babies (Biotech)

| defName | Meaning |
|---|---|
| `Breastfeed`, `BottleFeedBaby`, `BabySuckle`, `BreastfeedCarryToMom`, `CarryToMomAfterBirth` | Feeding a baby, or carrying it to its mother. |
| `BringBabyToSafety`, `BringBabyToSafetyUnforced` | Carrying a baby to a crib or a safe temperature. |
| `BabyPlay`, `PlayStatic`, `PlayWalking`, `PlayToys` | Playing with a baby. |
| `FertilizeOvum`, `TryRomance` | Fertilising an ovum; an ordered romance attempt. |

## Caravans, transport and travel

| defName | Meaning |
|---|---|
| `PrepareCaravan_GatherItems`, `PrepareCaravan_GatherAnimals`, `PrepareCaravan_CollectAnimals`, `PrepareCaravan_GatherDownedPawns` | A forming caravan collecting its goods, animals and carried pawns. |
| `EnterTransporter` | Boarding a transport pod or shuttle being loaded. |
| `EnterPortal` | Entering a pit gate, cave or similar portal. |

## Ceremonies and roles

| defName | Meaning |
|---|---|
| `MarryAdjacentPawn`, `SpectateCeremony`, `GiveSpeech` | Wedding, watching a ceremony, giving a speech. |
| `BestowingCeremony` [R], `LinkPsylinkable` [R] | Receiving a title's psylink from a bestower; linking with an anima tree. |
| `AcceptRole` [I], `Sacrifice` [I], `Scarify` [I], `Blind` [I] | Ritual acts. |
| `ExtractRelic` [I], `InstallRelic` [I], `ActivateArchonexusCore` [I] | Relic and archonexus quest steps. |
| `OpenStylingStationDialog` [I], `UseStylingStation` [I], `UseStylingStationAutomatic` [I], `RecolorApparel` [I], `DyeHair` [I] | Styling station use. |
| `ExtractSkull` | Taking the skull from a corpse. |

## Anomaly containment and study

| defName | Meaning |
|---|---|
| `CarryToEntityHolder`, `CarryToEntityHolderAlreadyHolding`, `TransferBetweenEntityHolders` | Putting an entity on a holding platform, or moving it between platforms. |
| `ReleaseEntity`, `ExecuteEntity` | Letting a held entity go; killing it. |
| `ExtractBioferrite` | Drawing bioferrite from a held entity. |
| `ActivitySuppression` | Suppressing a held entity's or object's activity level. |
| `ActivityDormant`, `EntityGoPassive` | An entity sinking into, or going, dormant. |
| `InvestigateMonolith`, `ActivateMonolith` | Interacting with the void monolith. Activation advances the Anomaly storyline and its threats (unverified). |

## Group jobs (`lordJob`)

`list_pawns` and `get_colony_status` report visitor groups with a `purpose` sentence and the class name of the group job. Raiders and other organised groups run the same kind of job even when RimMCP shows them only as threats. These are class names, not defs, so `get_def` does not know them.

| lordJob | Meaning |
|---|---|
| `LordJob_TradeWithColony` | A trade caravan staying to trade, then leaving. |
| `LordJob_VisitColony` | Guests who stay a while, then leave. |
| `LordJob_Travel`, `LordJob_TravelAndExit` | Passing through the map. |
| `LordJob_ExitMapBest`, `LordJob_ExitMapNear`, `LordJob_WaitForDurationThenExit`, `LordJob_ExitOnShuttle` | Leaving now, leaving after a wait, or leaving by shuttle. |
| `LordJob_DefendAttackedTraderCaravan` | A caravan fighting because it was attacked. |
| `LordJob_AssistColony` | Allied fighters who came to help; they leave when the fight is over. |
| `LordJob_BegForItems` [I] | Beggars waiting for a gift. |
| `LordJob_EscortPawn`, `LordJob_WaitForEscort` | A group escorting someone, or the one waiting for it. |
| `LordJob_AssaultColony` | A raid attacking directly. |
| `LordJob_StageThenAttack`, `LordJob_SleepThenAssaultColony` | A raid that gathers (or sleeps) first and attacks later. |
| `LordJob_Siege` | A siege: builds mortars and shells the colony until attacked or out of supplies. |
| `LordJob_Kidnap`, `LordJob_Steal` | Raiders who have switched to carrying off people or goods. |
| `LordJob_AssaultThings`, `LordJob_DefendPoint`, `LordJob_DefendBase`, `LordJob_SitePawns`, `LordJob_ManTurrets` | Attackers of specific objects, or defenders of a spot, base or quest site. |
| `LordJob_MechanoidsDefend`, `LordJob_SleepThenMechanoidsDefend`, `LordJob_MechanoidDefendBase` | Mechanoids guarding a mech cluster or ship part, some asleep until disturbed. |
| `LordJob_StructureThreatCluster` | Guards placed inside a generated structure such as an ancient complex or lair. |
| `LordJob_BossgroupAssaultColony` [B] | A summoned mech boss and its escort attacking. |
| `LordJob_DefendAndExpandHive` | Insects guarding and growing a hive. |
| `LordJob_HiveQueen`, `LordJob_WanderNest` | Insects around a hive queen in an insect lair; animals wandering near their nest (DLC not confirmed, unverified). |
| `LordJob_PrisonBreak` | Prisoners escaping together. |
| `LordJob_SlaveRebellion` [I] | Slaves rebelling. |
| `LordJob_FormAndSendCaravan`, `LordJob_ReturnedCaravan`, `LordJob_LoadAndEnterTransporters`, `LordJob_LoadAndEnterPortal` | The colony's own caravan forming or returning, or pawns loading pods or entering a portal. |
| `LordJob_Joinable_Party`, `LordJob_Joinable_MarriageCeremony`, `LordJob_Joinable_Speech`, `LordJob_Joinable_Concert` [R], `LordJob_Joinable_Gathering`, `LordJob_PartyDanceDrums` [I] | A gathering colonists may join. |
| `LordJob_Ritual`, `LordJob_Ritual_Duel`, `LordJob_Ritual_Mutilation`, `LordJob_Ritual_ChildBirth` [B], `LordJob_BestowingCeremony` [R], `LordJob_Venerate` [I] | A ritual or ceremony in progress [I unless tagged]. |
| `LordJob_SanguophageMeeting` [B], `LordJob_ReimplantXenogerm` [B] | Biotech quest gatherings. |
| `LordJob_PsychicRitual`, `LordJob_PsychicRitualRepeating`, `LordJob_HateChant` | A psychic ritual or hate chant [A], by the colony or by cultists. |
| `LordJob_ShamblerAssault`, `LordJob_ShamblerSwarm`, `LordJob_SightstealerAssault`, `LordJob_SightstealerSwarm`, `LordJob_FleshbeastAssault`, `LordJob_GorehulkAssault`, `LordJob_DevourerAssault`, `LordJob_ChimeraAssault`, `LordJob_EntitySwarm`, `LordJob_Metalhorror`, `LordJob_DefendFleshmassHeart`, `LordJob_VoidAwakeningDefendStructure`, `LordJob_VoidAwakeningWander`, `LordJob_CreepJoiner` | Entity groups [A]: an assault heads for the colony, a swarm crosses the map and attacks what it meets. See anomaly.md. |
| `LordJob_DefendCerebrexCore` [O] | Mechanoids defending the cerebrex core. |
| `LordJob_VoluntarilyJoinable` | Base kind for gatherings pawns join by choice. |

## Duties

Inside a group job each pawn has a duty (a DutyDef). RimMCP does not report duties, but they appear in game text and in `get_def` output. The ones that explain behaviour:

| DutyDef | Meaning |
|---|---|
| `AssaultColony` | Attack colonists and buildings. |
| `Sapper` | Dig or blast a path through walls toward the colony instead of using the open route. |
| `Breaching` | Break through walls with breach weapons while the rest follow. |
| `Build` | Siege builders putting up mortars and cover. |
| `Defend`, `DefendBase`, `ManClosestTurret` | Hold a point; man the nearest mortar or turret. |
| `HuntEnemiesIndividual`, `HuntDownColonists` | Seek and attack enemies one by one. |
| `Kidnap`, `Steal`, `TakeWoundedGuest` | Carry off a downed pawn or goods; pick up the group's own wounded. |
| `ExitMapBest`, `ExitMapRandom`, `ExitMapNearDutyTarget`, `ExitMapBestAndDefendSelf` | Leave the map (the last one fights back if attacked). |
| `TravelOrLeave`, `TravelOrWait` | Walk to a destination; leave or wait if it cannot be reached. |
| `Escort`, `Follow` | Stay with a given pawn. |
| `Idle`, `IdleNoInteraction`, `WanderClose`, `WanderClose_NoNeeds` | Hang around a spot. |
| `PrisonerEscape`, `PrisonerEscapeSapper`, `PrisonerAssaultColony` | Prison break roles: run for the edge, dig out, or fight. |
| `DefendAndExpandHive`, `DefendHiveAggressively`, `NestAssault` | Insect hive defence and attack. |
| `SleepForever` | Stay asleep until the group job changes (dormant raiders or mechs). |
| `AssaultThing` | Attack one given object. |
| `Party`, `Spectate`, `SpectateCircle`, `SpectateSocial`, `GiveSpeech`, `MarryPawn` | Gathering and ceremony roles. |
| `PrepareCaravan_GatherItems`, `PrepareCaravan_Wait`, `PrepareCaravan_Pause`, `PrepareCaravan_GatherAnimals`, `PrepareCaravan_CollectAnimals`, `PrepareCaravan_GatherDownedPawns` | Caravan forming steps. |
| `LoadAndEnterTransporters`, `EnterTransporter`, `EnterTransporterAndDefendSelf`, `LoadAndEnterPortal` | Loading and boarding. |

Left out: ritual-position duties of Ideology and Anomaly (speak on cell, deliver to altar, dance, invoke and similar), Royalty ceremony duties and entity duties; their names say what they do. Look them up with `search_defs` kind `DutyDef`.
