# Alerts: how they work, and the Core alerts

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

An alert is one of the standing warnings on the right of the screen. In the feed its `alert` field is the game's class name (for example `Alert_ColonistNeedsRescuing`), `label` is what the player reads, and `culprits` are the pawns, things or places it points at. This file covers the rules and every Core alert. Alerts that need a DLC are in [feed-alerts-dlc.md](feed-alerts-dlc.md).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

## How alerts work

- The game has 133 alert classes: 126 that can show and 7 abstract bases that never appear by name (`Alert_ActionDelay`, `Alert_Analyzable`, `Alert_Critical`, `Alert_JoyBuildingNoChairs`, `Alert_Precept`, `Alert_Scenario`, `Alert_Thought`). One of the 126 (`Alert_HypothermicAnimals`) shows only in dev mode.
- An alert is a condition rechecked all the time, not an event. It is on while its condition holds and goes away by itself when the condition stops. Nothing has to be dismissed.
- Each ordinary alert is rechecked once every 24 frames. Quest, ideoligion-building, scenario and countdown alerts are rechecked every 20 frames. Because the check runs on frames, alerts update while the game is paused.
- No alert shows in the first 600 ticks (10 s) of a game. A storyteller def can switch all alerts off.
- A DLC alert exists only when its DLC is active.
- Three priorities: Medium, High, Critical. No class changes its own priority while showing. What looks like a change is one class clearing while another appears: `Alert_MinorBreakRisk` (High) gives way to `Alert_MajorOrExtremeBreakRisk` (Critical), and a quest alert swaps between `Alert_Custom` and `Alert_CustomCritical`.
- A High or Critical alert bounces and rings when it starts. Most Critical alerts also post an on-screen message "Critical alert: <label>" of type ThreatBig each time they start (see [feed-messages.md](feed-messages.md)).
- Several alerts check only the map on screen (noted as "current map" below), so they can clear when the player looks at another map.
- Many labels carry a count or a countdown ("x3", "in 2.5 hours"); the label changing is not a new alert.

### What RimMCP does with them

| Game priority | Feed `severity` |
|---|---|
| Medium | medium |
| High | high |
| Critical | critical |

- An alert is written as `appeared` only after it has shown without a break for the hold time (default 10 game minutes). Critical alerts skip the hold by default. An alert never written as appeared is never written as cleared; short showings are counted in `briefShowings` on its next line.
- An alert that clears and returns within the gap (default 60 game minutes) is written once as `flapping`, then as `steady` or `cleared` once it has stayed one way for the gap.
- One alert clearing while another appears for the same culprits is one line: `escalated`, `deescalated` or `moved`.
- `set_notifications` changes the hold, gap, minimum severity and raw mode. `get_events` lists the alerts showing now with culprits; `detail=normal` adds the game's explanation text.

## Colonist health and safety (Core)

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_ColonistNeedsRescuing` | Colonist needs rescue | Critical | A free colonist (or a colony ghoul) is downed, not in a bed, not being carried, would accept rescue, and has no queued job it can start. A baby being played with is skipped. | Pawn is carried to a bed or gets up. Order a rescue with `order_pawn`, or make sure a free bed exists and someone has Doctor or hauling work. Colonists will not auto-rescue while an enemy is within 25 cells. |
| `Alert_LifeThreateningHediff` | Medical emergency | Critical | A colonist or prisoner has a health condition whose current stage is life-threatening and is not fully immune to it. With a deathless gene, only conditions that can destroy the brain count. | Condition is treated, immunity is reached, or the stage drops. Tend at once with the best medicine and bed rest; if the condition sits on a limb the explanation suggests amputation. See health.md. |
| `Alert_ColonistNeedsTend` | Medical treatment needed | High | A free colonist has an untended condition and is not in a medical bed (and is not already covered by the rescue alert). | Pawn is tended or lies in a medical bed. Check a doctor is free and medicine is allowed; drafted or working pawns do not go to bed by themselves. |
| `Alert_NeedDoctor` | Need doctor | High | On a home map no standing colonist has Doctor work enabled, and some colonist needs tending or lies downed in bed and hungry. | Enable Doctor on someone with `set_pawn_work_priority`. |
| `Alert_AwaitingMedicalOperation` | N patients await medical operation | Medium | A colony pawn or prisoner is in bed with a queued operation that can be done now and a doctor is available. | Operation done, cancelled or suspended. It is normal while the surgeon walks over; if it stays, check medicine and the surgeon's work (`list_surgeries`). |
| `Alert_Hypothermia` | Hypothermia | Critical | A free colonist has hypothermia at stage "serious" or worse (severity 0.35 or more) and the air around them is outside their safe range. | Pawn reaches a safe temperature or the condition drops below serious. Move them indoors, heat the room, give warmer apparel. |
| `Alert_Heatstroke` | Heatstroke | High | Any non-animal pawn of the colony has visible heatstroke, at any stage. | Heatstroke heals. Move the pawn somewhere cooler; remove heavy apparel. |
| `Alert_StarvationColonists` | Starvation | High | A free colonist's food need is at the starving stage. | Pawn eats. Check food exists, is allowed by their food policy and area, and is reachable. |
| `Alert_Exhaustion` | Exhaustion | High | A free colonist's rest need is in the exhausted category. | Pawn sleeps. Check schedule, bed ownership and whether they are drafted. |
| `Alert_MajorOrExtremeBreakRisk` | Major break risk / Extreme break risk (xN) | Critical | A free colonist who is not downed and not already in a mental state has mood below the major threshold (4/7 of their break threshold; 20% at the default 35%) or the extreme threshold (1/7; 5%). The label names the worst level present. | Mood rises above the major threshold, or the pawn breaks or is downed. See mental-states.md. |
| `Alert_MinorBreakRisk` | Minor break risk (xN) | High | Some colonist is below their break threshold (35% by default) and nobody is at major or extreme risk. | Mood rises, or it is replaced by the major/extreme alert. |
| `Alert_Boredom` | Boredom | Medium | On a home map, a colonist with recreation below 24% (or currently scheduled for recreation) is bored of every recreation kind the map offers. | Build a recreation source of a different kind, or let tolerance recover. |
| `Alert_TatteredApparel` | Tattered apparel (xN) | Medium | A free colonist has the mood thought for wearing badly worn apparel and nothing cancels it. | Replace the apparel (below 50% hit points causes the thought). |
| `Alert_UnhappyNudity` | Unhappy nudity (xN) | Medium | A free colonist has the mood thought for being naked. | Give them apparel covering legs (and torso where required). |
| `Alert_NeedWarmClothes` | Need warm clothes | High | Home map, not in vacuum. The lowest of the current outdoor temperature and the average temperatures of the current and next three 5-day periods is below 5 C and below a bare human's comfortable minimum, and more colonists lack apparel for that temperature than there are spare warm sets in storage. Babies, nudists, ghouls and pawns with locked apparel are not counted. | Enough warm apparel is worn or stored. Make parkas and tuques; check apparel policy with `set_policy`. |
| `Alert_ColonistLeftUnburied` | Colonist left unburied | High | A colonist's corpse lies on a map that has free colonists (slaves and quest lodgers are not counted). | Bury or cremate it: build a grave or sarcophagus that accepts it. |
| `Alert_FireInHomeArea` | Fire! | Critical | Any fire burns in an unfogged home-area cell. | Fire is out. Colonists with Firefighter work put out home-area fires by themselves; draft others away. |

## Colony supplies and facilities (Core)

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_LowFood` | Low food | High | After the first 150,000 ticks (2.5 days): a home map's human-edible nutrition in storage is below 4 per free colonist. | More food is stored. Only food in storage zones or shelves is counted. |
| `Alert_LowMedicine` | Low medicine | High | After 2.5 days: a home map has fewer than 2 medicine items per free colonist in storage. | Buy, craft or gather medicine (herbal counts). |
| `Alert_NeedColonistBeds` | Need colonist beds | High | Only during the first 30 days: a home map has fewer non-medical colonist bed places than colonists, counting couples as needing a double bed or two singles. | Build beds. After day 30 this alert never shows again, even if beds are short. |
| `Alert_NeedMealSource` | Need meal source | Medium | From day 2: a home map with colonists has no building that makes meals (stove, campfire, nutrient paste dispenser and the like). | Build one. |
| `Alert_PasteDispenserNeedsHopper` | Need food hopper | High | A nutrient paste dispenser has no hopper on a side cell. | Build a hopper adjacent to it. |
| `Alert_NeedDefenses` | Need defenses | High | Only on days 2 to 5: a home map has no turret, trap, sandbags or barricade. | Build any of them. It stops by itself after day 5. |
| `Alert_NeedBatteries` | Need batteries | Medium | A home map has a solar generator or wind turbine, no battery, and no geothermal or watermill generator. | Build a battery. See power.md. |
| `Alert_NeedJoySources` | Need recreation variety | Medium | A home map with colonists offers fewer recreation kinds than the colony's current expectation level asks for. | Build a recreation source of a missing kind; the explanation lists the kinds present and missing. |
| `Alert_NeedResearchProject` | Need research project | Medium | A home map has a research bench, no project is selected, and some project is available. | `set_research_project`. |
| `Alert_NeedResearchBench` | Need research bench | Medium | A project is selected and no map has the bench it requires (a simple bench if it names none). Not shown while on a gravship. | Build the bench the explanation names. |
| `Alert_NeedMiner` | Need miner | High | A home map has cells marked for mining and no standing colonist with Mining priority above zero (and no mining-capable controlled mech). | Enable Mining on someone, or cancel the designations. |
| `Alert_NeedWarden` | Need warden | High | A home map holds a prisoner and no standing colonist has Warden priority above zero. | Enable Warden on someone. Prisoners are not fed or talked to without one. |
| `Alert_ColonistsIdle` | N colonist(s) idle | Medium | From day 1: on a home map a free colonist's last job search ended in idling. Quest lodgers and nobles whose title suppresses it are skipped. | The pawn finds work. Check `list_work`, allowed areas, and whether every job is reserved or blocked. |
| `Alert_CannotBeUsedRoofed` | Building unusable due to roof | Medium | A colony building of a kind that must be open to the sky has a roofed cell over it. | Remove the roof with a no-roof area, or move the building. |
| `Alert_BilliardsTableOnWall` | Billiards needs space | Medium | A colony billiards table lacks standable space on every side. | Clear a one-cell border around it. |
| `Alert_ChessTableNoChairs` | Chess table needs chairs | Medium | A colony chess table has no seat on a side cell. | Put a chair or stool next to it. |
| `Alert_PokerTableNoChairs` | Poker table needs chairs | Medium | Same, for a poker table. | Same. |

## Gear mismatches (Core)

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_BrawlerHasRangedWeapon` | Brawler has ranged weapon | Medium | A colonist with the Brawler trait holds a ranged weapon as primary. | Give a melee weapon or none (`order_pawn`, `drop_gear`). |
| `Alert_ShieldUserHasRangedWeapon` | Shield user has ranged weapon | Medium | A colonist wears a shield that blocks ranged fire and holds a projectile weapon; the shield stops them shooting. | Remove one of the two. |
| `Alert_HunterHasShieldAndRangedWeapon` | Hunter has shield and ranged weapon | Medium | A colonist with Hunting enabled has that same shield-plus-gun combination; they will not hunt. | Remove the shield or disable Hunting. |

## Animals (Core)

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_StarvationAnimals` | Animal starvation | Medium | A colony animal has been starving for more than 30,000 ticks (12 hours), or a visibly pregnant one for more than 5,000 ticks (2 hours). | The animal eats. Provide grazing, hay or kibble inside its allowed area or pen. |
| `Alert_AnimalPenNeeded` | Pen needed | Medium | On a home map a roaming-type colony animal is outside any pen, can reach the map edge, and either no suitable pen or hitching spot exists or no colonist has Handling enabled. | Build a pen marker inside a fenced area (`set_pen`) and enable Handling on someone. |
| `Alert_AnimalPenNotEnclosed` | Pen not enclosed | Medium | A pen marker that is not forbidden sits in an area open to the outside. | Close the gap in the fence, or add a gate or door. |
| `Alert_AnimalRoaming` | Animal wandering away | Medium | A colony animal is in the Roaming mental state. | A handler ropes it back, or it leaves the map and is lost. Needs a handler and an enclosed pen. |
| `Alert_PennedAnimalHungry` | Hungry pen animals | Medium | A roaming-type animal inside an enclosed pen has been starving for more than 2,500 ticks (1 hour). | Put food in the pen (a shelf or stockpile inside it) or enlarge the grazing area. |
| `Alert_HitchedAnimalHungryNoFood` | Hungry hitched animal | Medium | An animal roped to a hitching spot has been starving for more than 2,500 ticks (1 hour). | Bring food to it or finish forming the caravan. |
| `Alert_PredatorInPen` | <animal> in animal pen | Medium | A wild predator stands inside an enclosed pen on a home map. | It leaves or is killed. It may hunt the penned animals; draft and shoot it. See combat-threats.md. |
| `Alert_AnimalFilth` | Animal filth | Medium | A colony animal with a filth rate of 4 or more stands in the home area inside a roofed, enclosed room on a floor that shows filth. | Keep such animals out with an allowed area or a pen. |
| `Alert_HypothermicAnimals` | Hypothermic wild animals (debug) | Medium | Dev mode only: a wild animal has hypothermia. | Not seen in normal play. |

## Caravans, quests and the world (Core)

| Class | Label | Priority | Raised when | Clears when / usual fix |
|---|---|---|---|---|
| `Alert_CaravanIdle` | Caravan idle | Medium | A player caravan on the world map is not moving and is able to move. | Give it a destination with `order_caravan`, or settle or enter a site. |
| `Alert_ImmobileCaravan` | Immobile caravan | Critical | A player caravan (not a shuttle) carries more mass than it can move. | Drop or split cargo. A downed member or a corpse picked up on the road often causes it. |
| `Alert_QuestExpiresSoon` | Quest expires in <time> | High | An offered quest not yet accepted, not dismissed, has under 60,000 ticks (1 day) left. Shows the one closest to expiry. | Accept or dismiss it with `respond_to_quest`, or let it lapse. |
| `Alert_TimedRaidsArriving` | Raids arriving in <time> | Medium | The colony has pawns on a site whose presence has been detected, the countdown to enemy reinforcements is running, and none have been sent yet. | The first wave arrives, or the map is left. Finish and reform the caravan before the timer ends. |
| `Alert_TimedMakeFactionHostile` | Faction turns hostile if you stay (countdown) | Medium | A world site has a countdown after which its owning faction turns hostile if the colony's pawns are still there. | Leave the map before the time in the explanation. |
| `Alert_Custom` | (set by a quest) | Medium | A quest part is active and asks for an alert. Seen labels include a delay countdown and others listed in feed-alerts-dlc.md. Identify it by `label`, not by class. | The quest part ends. Read the quest with `list_quests`. |
| `Alert_CustomCritical` | (set by a quest) | Critical | The same, when the quest part marks its alert critical, often once a countdown falls below a set time. | Same. |

## Reading an alert line in practice

- Act on Critical first: rescue, medical emergency, hypothermia, fire, break risk, immobile caravan.
- A High alert that names pawns (`culprits`) is usually fixed by one order or one priority change on those pawns.
- "Need ..." alerts about the early game (beds, defenses) stop by day count, not because the need was met; do not read their absence later as proof of beds or defenses.
- Supply alerts (food, medicine) count stored items only. Items lying outside a stockpile or storage building, food that has started to rot, and items in fogged cells do not count. The count is refreshed every 204 ticks.
