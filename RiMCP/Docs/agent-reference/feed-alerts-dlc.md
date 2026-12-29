# Alerts from the DLCs

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Continues [feed-alerts.md](feed-alerts.md), which explains how alerts work, how RimMCP writes them, and lists the Core alerts. The `alert` field in the feed is the class name in the first column. An alert here exists only when its DLC is active.

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day. "Current map" means the alert checks only the map on screen.

## Royalty

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_BestowerWaiting` | Bestower waiting | High | A bestower has arrived and waits to start a title ceremony. | Ceremony starts or the bestower leaves. Start it from the pawn receiving the title (`list_gizmos`, `use_gizmo`); the throneroom must meet the new title's needs first. |
| `Alert_PermitAvailable` | Permit choice ready | Medium | A colonist on a home map has unspent permit points. | A permit is chosen in the pawn's royalty tab. |
| `Alert_RoyalNoThroneAssigned` | Need throneroom | Medium | A colonist holds a title with throneroom requirements and has no throne assigned. | Build a throne and assign it with `assign_owner`. |
| `Alert_ThroneroomInvalidConfiguration` | Throne not usable | Medium | A colony throne stands in a room that cannot count as a throneroom; the explanation gives the reason. | Change the room as the explanation says. |
| `Alert_UndignifiedThroneroom` | Undignified throneroom | Medium | A titled colonist's throneroom misses requirements; the explanation lists them, and separately those still in a grace period after a new title. | Meet the listed size, impressiveness, floor and furniture needs. |
| `Alert_TitleRequiresBedroom` | Title requires bedroom | Medium | On a home map a colonist's title requires a personal bedroom and they have none. | Give them a bed in a room of their own. |
| `Alert_UndignifiedBedroom` | Undignified bedroom | Medium | A titled colonist's bedroom misses requirements, listed in the explanation. | Meet the listed needs. |
| `Alert_RoyalNoAcceptableFood` | No acceptable food | Medium | A colonist whose title makes them conceited and demands fine food (and who is not ascetic) can reach no food that meets the demand. | Stock the meals the explanation lists and allow them in the pawn's food policy. |
| `Alert_NeedMeditationSpot` | Need meditation spot | Medium | On a home map a psychically sensitive colonist has a psylink or has meditation in their schedule, and no valid meditation spot exists for them. | Place a meditation spot. |
| `Alert_UnusableMeditationFocus` | Unusable meditation focus | Medium | A colonist is meditating on schedule without a focus while standing near an anima tree, animus stone or nature shrine that their background does not let them use. | Give them a focus they can use, or move their spot. |
| `Alert_AnimaLinkingReady` | Anima linking ceremony ready | Medium | Current map. Enough anima grass grows around an anima tree for a colonist who can use natural focus, is psychically sensitive and is below their maximum psylink level, and no linking ritual is running. Children are skipped with Biotech. | Start the linking ritual with `start_ritual`, or ignore it. |
| `Alert_ActivatorCountdown` | Countdown activator <time> / N countdown activators | High | A countdown activator with time left stands on a map that has colonists. When it reaches zero it triggers whatever it is wired to. | Destroy it before the timer ends, or prepare for the threat. |
| `Alert_MonumentMarkerMissingBlueprints` | Monument missing blueprints | Medium | An unfinished monument marker has a part with no blueprint placed. | Re-place the missing blueprints from the marker. |
| `Alert_DisallowedBuildingInsideMonument` | Monument will be destroyed | Critical | A finished monument contains a building it does not allow. After 60,000 ticks (1 day) in that state the monument is destroyed; the explanation shows the time left. | Remove the building at once. |
| `Alert_ShuttleLandingBeaconUnusable` | Beacon unusable | Medium | An active ship landing beacon does not form a valid landing area with other beacons. | Rearrange the beacons so they mark out a landing area (layout rule unverified). |

Quest alerts seen with Royalty (class `Alert_Custom`, or `Alert_CustomCritical` when under 1 day remains or always, as noted):

| Label | Meaning | What to do |
|---|---|---|
| Shuttle arriving in <time> | A quest shuttle will come for the listed pawns. Critical under 60,000 ticks (1 day). | Have the lodgers or lent colonists alive and able to board. |
| Shuttle leaving in <time> | A landed shuttle departs at the end of the countdown. Critical under 1 day. | Load the required pawns before it leaves. |
| Guest unhappy | Always critical. A quest guest's mood is below the level the quest requires. | Raise the guest's mood (room, food, recreation) or the quest fails. |

## Ideology

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_IdeoBuildingMissing` | <building> desired | Medium | Current map. An ideoligion of the colony wants a building that the map lacks and the demand applies at the colony's expectation level. For an ideoligion that is not the colony's primary one, only with 3 or more colonist believers. | Build it; the explanation says where it is found in the build menu or which bench crafts it. |
| `Alert_IdeoBuildingDisrespected` | <building> disrespected | Medium | Current map. The wanted building exists but its room requirements are not met. | Meet the room requirements in the explanation. |
| `Alert_RolesEmpty` | <role> role unfilled / N roles unfilled | Medium | From day 10, current map. An active ideoligion role other than the leader, of a kind whose absence upsets believers, has nobody assigned. | Assign the role (a ritual, see ideology.md). |
| `Alert_DateRitualComing` | Ritual opportunity soon | Medium | A ritual tied to a calendar date becomes available in under 180,000 ticks (3 days). | Nothing yet. Hold the ritual once it opens; the opportunity lapses after the number of days in the explanation. |
| `Alert_AgeReversalDemandNear` | Age reversal demanded | Medium | A colonist whose ideoligion demands age reversal is within 300,000 ticks (5 days) of their deadline, or overdue. With a biosculpter pod tuned to them and set to reverse age automatically, only once overdue by 1 day. | Run an age reversal cycle in a biosculpter pod. |
| `Alert_GauranlenTreeWithoutProductionMode` | Dryad caste not set | Medium | A connected Gauranlen tree on a home map has no dryad caste chosen. | Choose a caste on the tree (`list_gizmos`, `use_gizmo`). |
| `Alert_ConnectedPawnNotAssignedToPlantCutting` | Connector not assigned to plant cutting | Medium | A Gauranlen tree is set to be pruned and its connected colonist has Plant cutting at priority zero. | Enable Plant cutting for that pawn. |
| `Alert_MinifiedTreeAboutToDie` | N trees dying | Medium | An extracted tree, on a map, in a container or in a caravan, has 60,000 ticks (1 day) or less to live, and some colonist's ideoligion cares about trees being cut. | Replant it now. |
| `Alert_NeedSlaveBeds` | Need slave beds | High | Only in the first 30 days: a home map has fewer slave bed places than adult slaves. | Build beds and set them for slaves (`set_building_toggle` bedFor). |
| `Alert_NeedSlaveCribs` | Need slave cribs | High | Needs Biotech too. A home map has more slave babies than spare slave bed places plus slave cribs. | Build cribs set for slaves. |
| `Alert_SlavesUnsuppressed` | Slave unsuppressed | High | A slave's suppression need is below 30%. | A warden suppresses them: keep Warden work enabled on a free colonist. |
| `Alert_SlavesUnattended` | Slave(s) unattended | High | A map with slaves has no free colonist who is not a slave and not downed. In this state each slave's time to rebellion is divided by 20. | Keep at least one free colonist on the map. |
| `Alert_SlaveRebellionLikely` | Slave rebellion likely | Medium | Current map. The combined expected time until some slave starts a rebellion is under 15 days. Points at the most rebellious slave; the explanation shows the factors. | Act on the factors the explanation lists; raising suppression is the direct lever. |
| `Alert_CasketOpening` | Cryptosleep caskets opening in <time> | Medium | In an ancient complex a triggered delay is counting down to caskets opening. | They open at zero and may hold hostiles. Get into position or leave. |
| `Alert_DormanyWakeUpDelay` | <faction> waking in <time> | Medium | A triggered delay is counting down to a sleeping hostile group waking. | They attack once awake. Strike first or leave. |
| `Alert_InfestationDelay` | Insects arriving in <time> | Medium | A triggered delay is counting down to an infestation, at the marked cell if one is given. | Leave the area or set up a kill zone. See combat-threats.md. |
| `Alert_FuelNodeIgnition` | Fuel node explodes in <time> | Medium | A fuel node has been lit and will explode at zero. | Move everyone away from it. |

## Biotech

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_NoBabyFeeders` | No baby feeders | High | A colony or prisoner baby that still suckles has nobody who is set to feed it and able to carry it right now. | Set a parent or a Childcare worker to feed the baby and check they are not downed. |
| `Alert_LowBabyFood` | Low baby food | High | After the first 150,000 ticks (2.5 days): babies with no available breastfeeder exist and the map stores less than 1 nutrition of baby-edible food per such baby. | Stock baby food or milk; the explanation names what babies can eat. |
| `Alert_NoBabyFoodCaravan` | No baby food in caravan | High | A caravan carries a baby with no lactating feeder and no baby-edible food. | Add baby food or a lactating pawn. |
| `Alert_NeedBabyCribs` | Need baby cribs | High | A home map has more colonist babies than cribs and spare beds. | Build cribs. |
| `Alert_AbandonedBaby` | Abandoned baby | High | A baby of another faction (or none) that the colony could adopt is on a map with nobody able to feed it. | Adopt it with the Adopt order; otherwise nobody feeds it. |
| `Alert_Biostarvation` | Biostarvation | High | A growth vat in use has no power or no nutrition. Biostarvation then rises by half its maximum per day, and falls by a tenth per day once both are back. | Refill nutrition and restore power within 2 days; at the maximum the occupant is ejected and an embryo is destroyed. |
| `Alert_GenebankUnpowered` | Gene bank needs power | Medium | A colony gene bank holding genepacks has no power; the packs deteriorate. | Restore power. See power.md. |
| `Alert_LowHemogen` | Low hemogen | Medium | A colony pawn with the hemogen gene is below 15% hemogen. | Have them take a hemogen pack or bloodfeed. |
| `Alert_LowDeathrest` | <pawn> needs deathrest | Medium | A colony pawn's deathrest need is at 10% or below and they are not deathresting. | Send them to deathrest. |
| `Alert_DeathrestComplete` | Deathrest complete | Medium | A colony pawn has finished the minimum deathrest and is not set to wake automatically. | Wake them (`list_gizmos`, `use_gizmo`). |
| `Alert_ReimplantationAvailable` | Reimplantation available | High | A visitor is waiting to reimplant their xenogerm into a colonist. | Use the waiting pawn's actions to accept, or let them leave. |
| `Alert_PsychicBondedSeparated` | Psychic bond distance | Medium | A colony pawn with a psychic bond is not near their bonded partner, which gives a negative thought. | Bring them back to the same map or caravan. |
| `Alert_ToxicBuildup` | Toxic buildup | High | A free colonist has toxic buildup at 60% severity or more. | Move them away from pollution, toxic fallout or tox gas; keep them indoors. |
| `Alert_PollutedTerrain` | Polluted terrain | High | A free colonist with toxic buildup at 30% or more is standing on polluted terrain. | Move them off it; restrict their area. |
| `Alert_ToxifierGeneratorStopped` | Toxifier generator stopped | Medium | A colony toxifier generator finds no cell in range that it can pollute, so it makes no power. | Move it or accept the loss. |
| `Alert_SubjectHasNowOverseer` | Uncontrolled mechs | Medium | A colony mech that needs a mechanitor has none. The explanation separates those that may turn feral at any moment from those still in a delay. | Assign it to a mechanitor with free bandwidth (`set_mech_group`, pawn actions). |
| `Alert_NeedMechChargers` | Need mech rechargers | Medium | A colony mech has no compatible recharger on any map. | Build the recharger kind listed; needs basic mechtech research. |
| `Alert_MechChargerFull` | Recharger full | Medium | A colony recharger holds its maximum of toxic wastepacks; mechs cannot charge there. | Haul the wastepacks out (allow a stockpile for them). |
| `Alert_MechDamaged` | Mechanoid repair needed | Medium | A colony mech is damaged and can be repaired. | Order a mechanitor to repair it or turn on the mech's auto-repair. |
| `Alert_MechMissingBodyPart` | Mechanoid(s) missing part(s) | Medium | A colony mech has had a part missing for more than 240,000 ticks (4 days). | A mechanitor's repair restores parts. |
| `Alert_WarqueenHasLowResources` | War queen is low on resources | Medium | A colony mech that builds other mechs carries fewer than 250 of its ingredient. | Order it resupplied. |

Quest alert seen with Biotech: "<boss> incoming" (`Alert_CustomCritical`) after a mechanitor calls a boss group. It clears when the group lands; prepare defenses.

## Anomaly

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_InsufficientContainmentStrength` | Insufficient containment | Critical | Current map. An entity on a holding platform is not safely contained by its room and is able to escape. | Strengthen the room (walls, doors, inhibitors), move the entity (`set_entity`), or kill it. |
| `Alert_DangerousActivity` | Dangerous activity levels / <thing>: N% | Critical (no "Critical alert" message) | A suppressable thing, or an entity held on a platform, is still passive and its activity is above its warning level (70% by default, 90% for obelisks). At 100% it activates. | Suppress it now: enable suppression and make sure a capable colonist is free. |
| `Alert_UndercaveUnstable` | Undercave unstable: <time> | Critical | A pit gate is collapsing; the label counts down. | Get everyone out of the undercave before zero. |
| `Alert_Digesting` | Devourer digestion | Critical (no message) | A devourer is digesting a colonist or colony mech; the explanation gives seconds left. | Kill or down the devourer to free the victim. |
| `Alert_CultistPsychicRitual` | Cultist psychic ritual: <time> | Critical (no message) | Hostile cultists are performing a psychic ritual; points at the invoker. | Kill or disrupt the invoker before the countdown ends. |
| `Alert_CubeWithdrawal` | Cube withdrawal / <pawn>: N% | Critical (no message) | A colonist or prisoner has cube withdrawal at 80% severity or more (not while deathresting). | See health.md for the cube's addiction-like rules. |
| `Alert_GhoulHypothermia` | Ghoul hypothermia | Critical | A colony ghoul has hypothermia at "serious" or worse and is in air outside its safe range. | Move it somewhere warmer. |
| `Alert_MeatHunger` | Ghoul starvation | High | A colony ghoul's food need is at the starving stage. It may turn on the colony if not fed. This class still posts the "Critical alert" message although its priority is High. | Feed it raw meat. |
| `Alert_EntityNeedsTend` | Entity treatment needed | High | A held entity needs tending and would bleed to death in under 45,000 ticks (18 hours). | Enable medical care for it; a doctor tends it on the platform. |
| `Alert_CreepJoinerTimeout` | Visitor ignored | High | A mysterious visitor asking to join has under 30,000 ticks (12 hours) before they stop waiting. | Accept, reject or arrest them through pawn actions. |
| `Alert_EmergingPitGate` | Pit gate opening: <time> | High | Current map. A pit gate is forming and opens at zero. | Clear the area and get ready for what comes out; see combat-threats.md. |
| `Alert_MonolithAutoActivating` | Monolith twisting: <time> | Medium | The void monolith will activate by itself in under 300,000 ticks (5 days). | Activate it on your terms first, or prepare. |
| `Alert_NeedHoldingPlatform` | Need holding platforms | Medium | Current map, after 240,000 ticks (4 days), with anomaly study enabled: no holding platform has ever been built and none is planned. | Build a holding platform or spot. |
| `Alert_NeedAnomalyProject` | Need anomaly project | Medium | Current map. Something studiable of a knowledge category is available, a project of that category exists, and none is selected. | Pick an anomaly project with `set_research_project`. |
| `Alert_InhibitorBlocked` | Inhibitor blocked | Medium | A colony electric inhibitor's line to its target is blocked by another building. | Clear the cells between them. |
| `Alert_Analyzable_GrayFlesh` | Gray flesh | Medium | A gray flesh sample lies on a map. | Have a colonist analyze it. |
| `Alert_Analyzable_NeuralLump` | Neural lump | Medium | A fleshmass neural lump lies on a map. | Analyze it: that reveals how the fleshmass heart can be killed. |
| `Alert_Analyzable_RevenantFlesh` | Revenant flesh | Medium | A revenant flesh chunk lies on a map. | Analyze it to learn to track the revenant. |

Quest alert seen with Anomaly: "Structures activated: n/m" (`Alert_Custom`) while void structures remain to be activated.

## Odyssey

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_LowOxygen` | Vacuum exposure | Critical | A pawn of the colony stands where vacuum is 50% or more and has vacuum exposure at stage "mild" (severity 0.3) or worse. | Get them into a sealed, pressurised room or a vacuum suit. See health.md. |
| `Alert_MechThreat` | Mechanoid threat: <time>, then Incoming mechanoids | Medium (background turns red in the last day) | Only in a scenario with the pursuing-mechanoids part. Current map. Shows from the warning time until 30,000 ticks (12 hours) after the raid time. On a newly reached map the warning starts 14 to 16 days after arrival and the raid comes 18 to 35 days after arrival. Timing on the starting map (unverified). | Launch the gravship to another tile before the countdown ends, or fight the waves. See gravship.md. |

Quest alerts seen with Odyssey (class `Alert_Custom`): "Protect the scanner: <time>" while a survey runs; "Stabilizers remaining: n/3" and its relay variant while a protected target still has stabilizers to destroy or hack.

## Not covered here

- Alerts added by mods: read `label` and the explanation from `get_events` with `detail=normal`.
- The exact wording of explanations, which the game supplies at run time.
