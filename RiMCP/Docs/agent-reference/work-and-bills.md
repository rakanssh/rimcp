# Work, job choice and bills

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

RimMCP tools for this file: `list_work`, `set_pawn_work_priority`, `set_work_priorities`, `set_pawn_assignment` (schedule, allowed area), `list_production`, `get_bill`, `set_bill`, `add_bill_to_workshop`, `list_workshops`, `get_workshop`, `set_area`, `designate`, `place_blueprint`.

## 1. Work types

The table is in the game's left-to-right column order (highest "natural priority" first). `list_work` returns columns in this order and gives each one's `naturalPriority`. All are Core unless tagged.

| defName | Column label | Natural priority | Skill | Earliest age (Biotech children) | What it covers |
|---|---|---|---|---|---|
| `Firefighter` | firefight | 1400 | none | 7 | Beating out fires in the home area, and on burning colonists nearby. Emergency work. |
| `Patient` | patient | 1350 | none | 0 | Going to a bed to be treated. The urgent-treatment part is emergency work. |
| `Doctor` | doctor | 1300 | Medicine | 10 | Tending people and animals, surgery bills on pawns, feeding patients, rescuing downed colonists, taking patients to bed for an operation, visiting the sick. Urgent tending is emergency work. |
| `PatientBedRest` | bed rest | 1200 | none | 0 | Staying in bed to recover while hurt or sick. |
| `Childcare` (Biotech) | childcare | 1175 | Social | not limited by the Core age list | Feeding, carrying to safety and playing with babies, teaching children. |
| `BasicWorker` | basic | 1150 | none | 3 | Flicking switches, opening containers, ejecting fuel, extracting skulls, releasing prisoners marked for basic release, changing a Gauranlen tree's mode. |
| `Warden` | warden | 1100 | Social | 10 | Everything done to prisoners and slaves: talks, recruiting, converting, enslaving, feeding, taking to bed, release, execution, slave suppression. See prisoners.md. |
| `Handling` | handle | 1050 | Animals | 7 | Taming, training, milking, shearing, slaughter, roping animals to pens, releasing to the wild, feeding sick animals. |
| `Cooking` | cook | 1000 | Cooking | 7 | Bills at stoves and campfires, butchering, brewing. |
| `Hunting` | hunt | 950 | Shooting, Animals | 7 | Killing animals marked with Hunt. |
| `Construction` | construct | 900 | Construction | 10 | Building frames, delivering materials to them, roofs, deconstruct, uninstall, repair, fixing broken-down buildings, smoothing, removing floors. |
| `Growing` | grow | 700 | Plants | 7 | Sowing and harvesting in growing zones and planters, replanting. |
| `Mining` | mine | 600 | Mining | 7 | Mine designations and deep drills. |
| `PlantCutting` | plant cut | 500 | Plants | 7 | Cut and harvest designations on wild plants and trees, extracting trees, pruning Gauranlen trees (Ideology). |
| `Smithing` | smith | 470 | Crafting | 13 | Weapon bills, machining table, fabrication bench; with Biotech also mech gestator bills, subcore encoder and repairing mechs. |
| `Tailoring` | tailor | 450 | Crafting | 7 | Apparel bills. |
| `Art` | art | 430 | Artistic | 10 | Sculpting bills; painting and unpainting buildings and floors. |
| `Crafting` | craft | 400 | Crafting | 7 | Crafting spot, stonecutting, smelter, refinery, drug lab; with Biotech, operations on mechanoids. |
| `Fishing` (Odyssey) | fish | 350 | Animals | not limited by the Core age list | Fishing in fishing zones. |
| `Hauling` | haul | 300 | none | 3 | Moving items to storage, delivering to blueprints and frames (also done by Construction), refuelling, rearming turrets, loading transporters and caravans, corpses, cremation, filling hoppers and fermenting barrels, stripping. |
| `Cleaning` | clean | 200 | none | 3 | Cleaning filth in the home area, clearing snow in the snow-clear area, clearing pollution (Biotech). |
| `DarkStudy` (Anomaly) | dark study | 150 | Intellectual | not limited by the Core age list | Studying contained entities and anomalous objects. See anomaly.md. |
| `Research` | research | 100 | Intellectual | 13 | Research benches, hacking, scanners, assembling xenogerms (Biotech). |

Notes:
- Stonecutting, smelting and drug making are `Crafting`, not `Smithing`. Butchering is `Cooking`. Refuelling and cremation are `Hauling`. Repairing a damaged building is `Construction`; fixing a "broken down" building is also `Construction` and needs one component (see power.md).
- A work type a pawn cannot do (backstory, trait, title, age, ideoligion role, health) shows as `null` in `list_work`; setting it is refused. A pawn incapable of a work tag cannot be forced to do it by any order.
- The age limits come from the human race data and apply only to children when Biotech is active. The three DLC work types are not in that list; whether another rule limits children there is (unverified).

## 2. How a pawn chooses what to do

A pawn that needs a new job runs down a fixed list. The first entry that produces a job wins.

1. Being downed, in a mental state, on fire, drafted, or under a group order (ritual, caravan forming, party) comes before everything below. A drafted pawn does no work at all.
2. Colonists outside their allowed area walk back into it; pawns in unsafe temperatures seek a safe one.
3. Emergency work (see below).
4. Eating, if starving.
5. A sorted group: each entry reports a priority number for the pawn's current state, and the highest number goes first. Work is one entry in this group.

### The sorted group: needs against work

| Activity | Priority by timetable slot | Condition |
|---|---|---|
| Eat | 9.5 in every slot | Food below 30% for humans (the "want to eat" level is 30% for omnivores and carnivores, 45% for herbivores) |
| Learning (Biotech children) | 9.1 where the slot allows recreation | Learning need not satisfied |
| Work | Work slot 9; Anything 5.5; Sleep 3; Recreation 2; Meditate 2 | Always, if the pawn can work |
| Meditate (Royalty) | Meditate slot 9; Anything 7.1 when the pawn has a psylink and psyfocus is under its target | |
| Sleep | Sleep slot 8; Anything 8 when rest is under 30%; Recreation 8 when under 30%; Meditate 8 when under 16%; Work slot 0 | |
| Recreation | Recreation slot 7 until 95% full; Anything 6 when under 35%; Sleep 2 until 95%; Meditate 0; Work slot 0 | Not in the first 5,000 ticks of a game |

Reading the table:
- In an **Anything** slot a pawn works (5.5) unless it is hungry (9.5), tired below 30% (8) or recreation is below 35% (6).
- In a **Work** slot a pawn never chooses sleep or recreation, however low they are. It still eats when hungry. Exhaustion can still make it collapse (see needs-mood.md).
- In a **Sleep** slot sleep (8) beats work (3), so a pawn that cannot fall asleep or is fully rested works.
- In a **Recreation** slot a pawn seeks recreation until 95%, then works.
- Drug policy doses, satisfying an addiction, hemogen (Biotech) and reloading are in the same group with their own priorities; they usually interrupt work briefly.

### The order inside work

`list_work` gives this order per pawn as `workOrder`, and the emergency part as `urgentFirst`.

1. Work types are sorted by the pawn's priority number: all 1s, then 2s, 3s, 4s. Priority 0 is never done.
2. Within one priority number, the left-most column goes first (the natural-priority order of section 1).
3. Within one work type, its work givers run in a fixed order (for example in Doctor: urgent tending, tending people, self-tend, feeding patients, operations, rescue, animals).
4. Within one work giver, the pawn takes the closest valid target it can reach. A few work givers rank targets by their own priority first and distance second.

The pawn takes the first work giver that has any valid target. It does not compare distance or importance across work givers: a far job in a higher work type beats a job next to the pawn in a lower one.

With manual priorities off (the Work tab's tick-box mode), every enabled work type counts as priority 3, so only column order decides. `set_work_priorities` with any value other than 0 or 3 turns manual priorities on.

### Emergency work

Three work givers are emergency work: fighting fires (`Firefighter`), going to bed for urgent treatment (`Patient`) and urgent tending such as bleeding (`Doctor`). They run before eating, sleeping and all normal work, but only if the pawn's priority number for that work type is equal to or better than the best number the pawn has on any type with normal work. A doctor with Doctor at 2 and Hauling at 1 treats bleeding as ordinary priority-2 work.

A right-click "prioritize" order from the player (and `order_pawn`) is treated the same way as emergency work, once.

## 3. Why a higher-priority job is skipped

The work giver had no valid target for that pawn. Causes, most common first:

| Cause | Detail | How to see it |
|---|---|---|
| Reserved by someone else | A pawn doing a job reserves its target (bench, item stack, patient, cell). Others skip a reserved target until that job ends or is interrupted. A bench with one interaction cell serves one worker. | `currentJob` of the other pawn in `list_work`; `get_bill` blockers |
| Forbidden | Forbidden items, and items behind a forbidden door, are invisible to work. Things dropped by raiders and by dying pawns start forbidden. | `find_things`, then `designate` unforbid |
| Outside the allowed area | A pawn never takes a target outside its allowed area, and walks back in if it is outside. | `list_pawns` include assignments; `list_zones` |
| Unreachable | No walkable path (walled in, locked behind another faction's door, across deep water). | `check_reachable` |
| Not in the home area | Cleaning, repair, fixing breakdowns and firefighting only happen inside the home area. A fire on a colonist is fought within 15 cells even outside it. | `list_zones`, `set_area` |
| Skill too low | A recipe's minimum skill, a building's Construction requirement, a plant's sowing skill, or a bill's allowed skill range. | `get_bill` `skillRange`; `get_def` |
| Missing ingredients | Not enough allowed, unforbidden, reachable ingredients inside the bill's search radius (measured from the bench). After a failed search the bill is not searched again by automatic work for 500 to 600 ticks. | `list_production` blocker `missingIngredients` |
| Bill not due | Suspended, repeat count at 0, target count met, or paused until the count falls. | `list_production` state |
| Wrong worker | Bill restricted to one pawn, to slaves, to mechs or to non-mechs; recipe needs a mechanitor. | `get_bill` worker |
| Bench unusable | No power, no fuel (a pawn with Hauling refuels first), broken down, or a required facility missing. | `list_production` blockers `needsFuel`, `workbenchUnusable` |
| Incapable or missing capacity | Work type disabled for the pawn, or a body capacity the work needs is at zero (no Manipulation, no Sight). | `get_pawn` |
| Needs come first | Hungry, tired or bored as in section 2; or the timetable slot ranks something above work. | `get_pawn` needs, schedule |
| Unfinished item belongs to another pawn | See section 5. | `get_bill` |
| Too soon | Filth is not cleaned in its first 600 ticks; an animal is not trained again within 15,000 ticks (6 h) of the last attempt. | |
| In labour, in bed for treatment, carrying something | A pawn that must stay in bed (Patient or PatientBedRest set, and hurt) does not work. Turning both off keeps a wounded pawn working (unverified). | `get_pawn` |

Reservation details beyond these (how a player order takes over another pawn's reservation, and when stale reservations are cleaned) are (unverified): assume a reservation lasts exactly as long as the job holding it.

## 4. Timetable, areas and drafting

Timetable assignment defNames (as `set_pawn_assignment` schedule takes them):

| defName | Shown as | Effect |
|---|---|---|
| `Anything` | anything | Works unless a need is low (thresholds in section 2). The default for all 24 hours. |
| `Work` | work | Never sleeps or seeks recreation by choice. |
| `Joy` | recreation | Seeks recreation until 95%, sleeps only when under 30% rest. |
| `Sleep` | sleep | Sleeps whenever it can. |
| `Meditate` (Royalty) | meditate | Meditates; no recreation; sleeps only under 16% rest. |

- Allowed area: limits where a pawn goes for work, food, recreation and sleep. Food or a bed outside it does not exist for that pawn. Drafted pawns ignore it.
- Home area: where cleaning, repair, breakdown fixes and firefighting happen. It grows automatically around new buildings by default (a play setting).
- Drafting clears the current job and stops all needs-seeking and work until undrafted. A drafted pawn can still collapse from exhaustion and can still have a mental break (unverified).

## 5. Bills

Fields are those of `get_bill` and `set_bill`.

| Setting | Rule |
|---|---|
| `repeatModeDefName` | `RepeatCount` (do X times; done at 0), `TargetCount` (do until you have X), `Forever`. A new bill does the recipe once unless told otherwise. |
| `targetCount` | Worked while the counted amount is below the target. Only recipes with exactly one product can use this mode. |
| `pauseWhenSatisfied`, `unpauseWhenYouHave` | When on, the bill pauses on reaching the target and stays paused until the count falls to the unpause number or below. Off: it resumes as soon as the count is below target. |
| What is counted | For plain stackable resources with no extra options: the colony resource count, which is items in stockpiles and storage buildings only, plus what pawns are carrying by hand. Otherwise every unfogged item of that def on the map, including minified ones and those in containers, filtered by hit-point range, quality range, tainted (worn by a corpse) and, if set, the allowed material. `countEquipped` adds what free colonists have equipped, worn or in inventory. `countZoneId` restricts the count to one stockpile. |
| `ingredientSearchRadius` | Ingredients must lie within this distance of the bench. Default 999 (whole map). |
| Ingredient filter | Which defs, materials, hit points and qualities may be used. A filter that excludes everything in stock produces `missingIngredients`. |
| `allowedSkillMin`, `allowedSkillMax` | Pawns outside the range do not start the bill. Default 0 to 20. This is on top of the recipe's own minimum skill. |
| `worker` | Anyone, one named pawn, slaves only, mechs only, or non-mechs only. |
| `storeModeDefName` | `DropOnFloor`, `BestStockpile`, or `SpecificStockpile` with `storeZoneId`. With `BestStockpile` and nowhere to put the product, the worker drops it at the bench (unverified). |
| `suspended` | A suspended bill is never worked. |
| Order | A worker at a bench takes the first bill in the list that is due and that it can do. Move important bills to position 0. |

Bill states in `list_production`: `active`, `suspended`, `done` (repeat count used up), `paused` (target reached and waiting for the unpause number), `targetReached`. Blockers on an active bill: `missingIngredients`, `noWorker`, `needsFuel`, `workbenchUnusable`. RimMCP counts reserved ingredients as available, so a bill can show no blocker while its ingredients are already claimed by another job.

Unfinished things:
- Long recipes (most weapons, apparel, sculptures, components) create an unfinished item when work starts. It is bound to the pawn who started it; only that pawn resumes it.
- While a bill has a bound unfinished item, other pawns skip that bill entirely, even if they could start a fresh one.
- If the creator cannot reach or reserve the item, or it is forbidden, the bill stalls. Deleting the bill or destroying the unfinished item frees it (most ingredients are refunded when an unfinished item is cancelled: (unverified)).
- An unbound unfinished item for the same recipe can be picked up by a matching bill, by its creator (unverified for other pawns).

A bill is "not being worked" when any row of section 3 applies. Check in this order: state, blockers, who has the work type on and at what priority, skill range, then whether those pawns are busy with something earlier in their `workOrder`.

## 6. Work speed and outcome stats

`get_pawn` returns stat values; these are the ones that change outcomes. Values per skill level come from the stat data; health capacities multiply them.

| Stat | Driven by | Values | Effect |
|---|---|---|---|
| `WorkSpeedGlobal` | Traits, mood-independent hediffs, lighting | 100% base | Multiplies almost all work. Darkness and some traits change it. |
| `GeneralLaborSpeed` | Manipulation, Sight | 100% base | Unskilled bench work (stonecutting, smelting, burning). |
| `ConstructionSpeed` | Construction | 30% at level 0, +8.75% per level | Building and repair speed. |
| `ConstructSuccessChance` | Construction | 75% at 0, 87.5% at 3, 100% at level 8 and above | See construction below. |
| `FixBrokenDownBuildingSuccessChance` | Construction | 75% at 0, 100% at 8 | A failed breakdown fix wastes the attempt. |
| `MiningSpeed` | Mining | 4% at 0, +12% per level | |
| `MiningYield` | Mining | 60% at 0, 100% at 8, 113% at 20 | Share of ore dropped per vein cell. |
| `PlantWorkSpeed` | Plants | 8% at 0, +11.5% per level | Sowing, cutting, harvesting speed. |
| `PlantHarvestYield` | Plants | 60% at 0, 100% at 8, 113% at 20 | Below 100%, each harvest fails outright with chance (1 - stat) and yields nothing. Blighted plants are exempt from the roll. |
| `AnimalGatherYield` | Animals | 60% at 0, 100% at 8 | Milk and wool; same idea as harvest. |
| `ButcheryFleshEfficiency` | Cooking | 75% at 0, +2.5% per level | Meat from butchering. |
| `FoodPoisonChance` | Cooking | 5% at 0, falling to 0.15% at 8 and 0.1% at 20 | Chance a cooked meal is poisoned; a dirty kitchen adds to it (unverified amount). |
| `MedicalTendQuality` | Medicine | 20% at 0, +10% per level | See medical.md. |
| `TameAnimalChance` | Animals | 4% at 0, +3% per level | Multiplied by a wildness factor: x2 at wildness 0, x1 at 50%, x0 at 100%. |
| `TrainAnimalChance` | Animals | 10% at 0, +5% per level | Multiplied by x1.5 at wildness 0 down to x0.5 at wildness 100%. |
| `ResearchSpeed` | Intellectual | | See research-trade-goodwill.md. |
| `NegotiationAbility`, `ArrestSuccessChance` | Social | 40% + 7.5% per level; 60% + 7.5% per level | See prisoners.md. |

Skill levels run 0 to 20. A passion multiplies learning speed, not work speed.

## 7. Rules by kind of work

Construction:
- A placed blueprint needs its materials delivered (Construction or Hauling), then becomes a frame that a constructor finishes. Buildings with a Construction skill requirement are skipped by pawns below it.
- Each work step on a frame rolls for failure with the builder's `ConstructSuccessChance`; over a whole build the chance of success is about that stat. On failure the frame is destroyed, half the materials are returned (at least 1 of each) and the blueprint is put back automatically. A message appears only for larger builds.
- Deconstructing returns 50% of the materials by default (some buildings set their own fraction). A building that is destroyed by damage leaves 25%.
- Repair restores hit points and costs no materials; it only happens in the home area.
- Roofs are built and removed by Construction inside the Build roof and No roof areas.

Hauling:
- Haulers move items that are not in storage, or that are in storage with a better-priority destination available. Destination choice and filters are in storage-and-rot.md.
- An item outside every stockpile filter stays where it is. An item is not hauled if forbidden or unreachable.
- Delivering materials to blueprints and frames is done by Construction and by Hauling.

Cleaning: only in the home area, only filth older than 600 ticks. Clearing snow needs the snow-clear area.

Firefighting: home area only, except a burning colonist within 15 cells. Pyromaniacs cannot firefight.

Hunting:
- The hunter needs a ranged weapon that does damage and is not explosive. Without one the Hunt designation is ignored (the game shows an alert; see feed-alerts.md).
- The hunter walks to range, shoots until the animal is down, finishes it and (if a stockpile accepts the corpse) hauls it.
- A hit animal may turn on the hunter (revenge chance per species); see combat-threats.md.

Doctoring: order inside the Doctor work type is urgent tending, tending people, tending self (only if the pawn's self-tend flag is on), feeding patients, operations on people, rescue, then animals. Medicine choice and quality are in medical.md.

Mining: yield per vein cell is scaled by `MiningYield`. Deep drills are Mining work.

Plant work:
- Sowing needs the crop's minimum Plants skill and a growing zone or planter set to that crop. Harvest of ripe crops in zones is Growing; a Harvest designation on anything else is PlantCutting.
- A pawn with harvest yield under 100% loses whole harvests at random (section 6). Keep low-skill pawns off Growing when food is short.
- Crop data and growing seasons are in temperature-and-growing.md.

Animals:
- Taming and training need the handler's Animals skill to be at least the animal's minimum handling skill.
- Each tame or train attempt feeds the animal food the handler carries (up to 15% of the animal's food capacity, at most 0.3 nutrition per feeding) and is rolled with the stats above. A failed tame can trigger revenge.
- Training is attempted at most once per 15,000 ticks (6 h) per animal.
- Tameness and learned skills decay unless maintained: one step every 12 days at wildness 0, shortening to 6 days at wildness 100%. Animals at wildness of about 10% or lower never lose tameness.
- A bonded animal is 4 times easier for its master to re-tame.

Mechanoids (Biotech): a colony mech does only the work types built into its kind and ignores priority numbers within them (unverified).

| Mech | Work types |
|---|---|
| `Mech_Lifter` | Hauling |
| `Mech_Cleansweeper` | Cleaning |
| `Mech_Constructoid` | Construction |
| `Mech_Agrihand` | Growing, PlantCutting |
| `Mech_Tunneler` | Mining |
| `Mech_Fabricor` | Crafting, Smithing, Tailoring, Cooking, Research |
| `Mech_Paramedic` | Doctor, Firefighter |

Mechs work with a fixed skill level set by their kind, obey bill worker restrictions (mechs only, non-mechs only) and skill ranges, and stop to recharge. Control groups and work modes are in biotech.md.

Children (Biotech): a child gains work types at the ages in section 1 (3: basic, hauling, cleaning; 7: most manual work; 10: doctor, warden, construction, art; 13: smithing and research). Work a child is too young for shows as unavailable.

Slaves (Ideology) cannot do some work types and prisoners do none; see prisoners.md.

## 8. Left out

- The full list of work givers per work type and their internal order: `list_work` with detail=normal names them per column.
- Recipe-by-recipe skill requirements, work amounts and products: `get_workshop` lists recipes; `get_def` on the RecipeDef gives the details.
- Carrying capacity and stack-size arithmetic for hauling trips.
- Quality roll tables for crafted items (see storage-and-rot.md for what quality changes).
- Caravan, ritual and other group jobs, which override normal work choice (see glossary-jobs.md for their names).
