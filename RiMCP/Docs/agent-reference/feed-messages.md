# On-screen messages

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

A message is the short line of text that appears at the top left of the screen for a few seconds. The feed writes one line per message with its `text`, its `messageType` (a MessageTypeDef name) and a `severity`. Messages carry no identifier other than their type, so an agent recognises one by its wording; the tables below give the gist of the wording, not the full string. Letters are in feed-letters.md, alerts in [feed-alerts.md](feed-alerts.md).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

## Message types

All twelve types are Core; the DLCs add none.

| `messageType` | Used for | Feed `severity` |
|---|---|---|
| `ThreatBig` | Immediate danger to the colony: an assault starting, sleepers waking, a predator hunting a colony animal, a critical alert starting. | critical |
| `ThreatSmall` | Lesser danger: a social fight, a prisoner escaping, a refused arrest, an animal starting to roam off. | high |
| `PawnDeath` | A death that does not get a letter (a pawn not of the colony), and a few death follow-ups. | high |
| `NegativeHealthEvent` | A health setback: overdose, miscarriage, a condition starting to grow. | medium |
| `NegativeEvent` | Something went wrong or was lost: failed construction, food poisoning, items rotted, an animal went wild. | medium |
| `NeutralEvent` | News with no judgement: visitors leaving, raiders giving up, a season starting. | low |
| `PositiveEvent` | Good news: fully healed, tamed, resistance broken. | low |
| `TaskCompletion` | Something the player asked for is done: bill complete, caravan arrived, pods loaded. | low |
| `SituationResolved` | A problem ended by itself: a social fight or binge is over. | low |
| `RejectInput` | The game refused an order, with the reason. | low |
| `CautionInput` | An order was accepted but has a catch. | low |
| `SilentInput` | A note with no sound. | low |

Things to know about severity:

- Severity follows the type only. Some decision-changing messages are `NeutralEvent` or `SilentInput` and so arrive as low: raiders switching to kidnapping or stealing, raiders leaving, a roof collapse that crushed nothing. Do not filter the feed above low if these matter.
- A message repeated while the same text for the same targets is still on screen is not shown twice by the game; it restarts its timer. RimMCP writes those as `repeat` lines with a `count`.
- Most messages about a pawn are sent only for pawns the player would care about (colony members, prisoners, and the like), so wild animals and passing strangers are mostly silent.

## What is not a message

- A colonist's or colony animal's death, a mental break, a raid arriving, a disease: these are letters.
- Botched construction on small jobs, a failed taming or training attempt, a botched harvest, a botched repair of a broken-down building: these show only as floating text over the pawn and never reach the feed. Check the result instead (the frame still there, the animal still wild, `get_building`).
- Standing problems (hunger, break risk, no doctor): these are alerts.

## Combat and threats

| Gist of the text | Type | Cause | What to do |
|---|---|---|---|
| Critical alert: <label> | ThreatBig | A Critical alert just started (see [feed-alerts.md](feed-alerts.md)). A few Anomaly alerts skip it. | Handle the alert named. |
| <raiders> are beginning their assault | ThreatBig | A raid that was waiting at the map edge, or a boss group, starts attacking. | Draft and take positions. |
| Sieging <raiders> are assaulting the colony | ThreatBig | A siege gives up shelling and charges. | Same. |
| <group> have woken up | ThreatBig | A sleeping hostile group (ancient danger, mech cluster, site guards) woke. | Fight or retreat; see combat-threats.md. |
| <raiders> have given up and are leaving / are satisfied and leaving / are leaving | NeutralEvent | The raid's lord changed to leaving the map. | Stop chasing unless you want prisoners; fleeing raiders still fight back if cornered (unverified). |
| <raiders> decided to kidnap / steal (kidnap or steal what they can) | NeutralEvent | The raid switched to grabbing downed colonists or items and leaving. | Rescue downed colonists first; shoot carriers. |
| <fighters> are fleeing | NeutralEvent | A hostile group broke after losses. | As above. |
| <predator> is hunting <animal> for food | ThreatBig | A wild predator chose a colony animal as prey. | Shoot the predator or move the animal indoors. A predator choosing a colonist is a letter instead. |
| <pawn> is being attacked by <predator> | ThreatSmall | The predator reached its prey. | Same, now. |
| <pawn> has been eaten by <predator> | NegativeEvent | The prey died and was eaten. | Nothing to save. |
| <trap> was triggered | NegativeEvent | A trap sprang. | Check who or what set it off; rearming rules are in combat-threats.md. |
| <turret> found no nearby unreserved shells / fuel | NegativeEvent | A mortar or fuelled building could not be reloaded: none in reach, or all reserved or forbidden. | Stock and unforbid shells or fuel near it. |
| A bug hive has reproduced itself | NegativeEvent | An insect hive spawned another hive. | Destroy hives before they multiply; see combat-threats.md. |
| Mech cluster buildings have been defeated | PositiveEvent | The cluster's threat buildings are all destroyed. | Clean up remaining mechs. |
| Mech drop beacon has summoned reinforcements | (type unverified) | A cluster's beacon called more mechs in drop pods. | Destroy beacons early. |
| <thing> has triggered a proximity activator | ThreatBig | Royalty. A pawn walked into a mech cluster's sensor range. | The cluster wakes; fight or pull back. |
| A fuel node has been ignited / was disturbed and might explode | ThreatBig / NegativeEvent | Ideology. A fuel node in an ancient complex was set off. | Move away; see the countdown alert. |
| A hostile duplicate of <pawn> has appeared; a sightstealer has appeared; a hidden revenant has been revealed | ThreatBig / ThreatBig / ThreatSmall | Anomaly entity events. | See combat-threats.md for each entity. |
| Something in the darkness has attacked <pawn> | ThreatSmall | Anomaly. A pawn was hit while in unnatural darkness. | Get pawns into lit areas. |

## Prisoners, arrests and social trouble

| Gist of the text | Type | Cause | What to do |
|---|---|---|---|
| <pawn> has refused to be arrested | ThreatSmall | An arrest attempt failed and the target resists (what it does next: see mental-states.md). | Down them by force. See mental-states.md for arrest rules. |
| Prisoner <pawn> is escaping | ThreatSmall | A prisoner started heading for the map edge. | Draft and recapture: order an arrest, or down them. |
| Prisoner's resistance has been broken by <warden> | PositiveEvent | Resistance reached zero. A second line says recruitment attempts begin. | Nothing; recruiting follows. |
| Prisoner's will has been broken by <warden> | PositiveEvent | Ideology. Will reached zero; enslavement follows. | Nothing. |
| <pawn> has been enslaved / emancipated | NeutralEvent | Ideology. Status changed. | Set work and beds for the new status. |
| You have no <ideoligion> wardens to convert <prisoner> | NeutralEvent | Ideology. The convert interaction needs a warden of the target ideoligion; the mode is reset. | Enable Warden on a believer, or pick another mode. |
| <pawn> tried to convert <pawn> | NeutralEvent | Ideology. A failed conversion attempt; a variant says it led to a social fight. | None needed. |
| <pawn> started a social fight with <pawn> | ThreatSmall | An insult or slight escalated; both fight with fists. | Usually leave it; draft one of them to stop it if someone is hurt or weak. |
| <pawns> are no longer social fighting | SituationResolved | The fight ended. | Tend injuries. |
| <pawn> is no longer binging on <drug> / on an insulting spree | SituationResolved | That mental state ended. | None. |
| <pawn> has decided to redirect their anger at <pawn>; couldn't reach <pawn> so redirected | NegativeEvent | A targeted mental state (murderous rage, tantrum, insulting spree) picked a new target. | Protect the new target. |

## Health

| Gist of the text | Type | Cause | What to do |
|---|---|---|---|
| <pawn> has died (cause) | PawnDeath | A pawn that is not of the colony died: a prisoner, guest, raider the player is told about. Colony deaths are letters. | Deal with the corpse; a guest's death can cost goodwill. |
| <pawn>'s corpse picked up by the caravan | PawnDeath | A caravan member died on the road. | The corpse is heavy and can immobilise the caravan; drop it if so. |
| You have failed to rescue <pawn> | PawnDeath | A colonist's relative the game asked you to rescue died. | The relative gets a mood penalty. |
| <pawn> has gotten food poisoning from <food>, cause <reason> | NegativeEvent | The pawn ate something that poisoned them; the text names the food and the cause. | Fix the cause named (cook, kitchen or the food itself). |
| <pawn> has collapsed due to extreme exhaustion | NegativeEvent | Rest hit zero and the pawn fell asleep on the spot. | Let them sleep; fix the schedule. |
| <pawn> has accidentally overdosed while consuming <drug> | NegativeHealthEvent | A random overdose on taking a hard drug. | Tend and bed rest; see health.md. |
| <pawn>'s <condition> is now growing / stable / in remission | NegativeHealthEvent / NeutralEvent / PositiveEvent | A condition with growth phases changed phase. | Growing: consider surgery to remove it. |
| <pawn> has miscarried (poor health or starvation) | NegativeHealthEvent | Pregnancy lost. | Fix the cause named. |
| <pawn> has lost an implant level / suffered brain damage due to <condition> | NegativeEvent | A harmful condition ran its course. | See health.md for the condition. |
| <pawn> exceeded the neural heat limit | NegativeEvent | Royalty. A psycaster went over the heat limit, which has harmful effects while it lasts. | Stop casting; let heat fall. |
| <pawn> is fully healed | PositiveEvent | No conditions left needing tending and no need for medical rest. | They return to work by themselves. |
| <pawn> is no longer incapable of walking | PositiveEvent | A downed pawn can stand again. | None. |
| <pawn>'s <scar or part> has healed; health condition healed; body part restored | PositiveEvent / (type unverified) | A permanent wound healed by a special effect, or a healing item was used. | None. |
| <pawn> has been brought back to life | PositiveEvent | A resurrection. | Expect resurrection sickness; see health.md. |
| <pawn> is being burned by superheated air | ThreatSmall | A pawn stands in a room hot enough to burn. | Move them out; vent the room. |

## Construction, work and bills

| Gist of the text | Type | Cause | What to do |
|---|---|---|---|
| <pawn> failed while constructing <thing>; resources wasted | NegativeEvent | A construction check failed on a frame needing more than 1,400 work. Smaller frames fail silently with floating text only. | It is rebuilt by itself; use a more skilled builder for costly things. |
| Bill complete: <bill> | TaskCompletion | A bill with a fixed count finished. | Add or edit bills with `set_bill`. |
| <bench>'s <bill> can no longer count items in / deliver to deleted or unavailable stockpile | NegativeEvent | A bill pointed at a zone, building or storage group that was removed or became unusable; the bill's setting was reset. | Re-point the bill. |
| <pawn> can no longer work on <bill>; the restriction has been removed | NegativeEvent | The bill was restricted to a pawn who is gone or can no longer do it. | Restrict it again if wanted. |
| <item> has rotted away in storage | NegativeEvent | Stored food or a corpse rotted to nothing. | Freeze or cool storage; see storage docs. |
| <item> has deteriorated away in storage | NegativeEvent | A stored item lost all hit points to weather or time. At most one such message a day. | Roof the stockpile or move it indoors. |
| <apparel> worn by <pawn> deteriorated away | NegativeEvent | Worn apparel hit zero hit points. | Give a replacement. |
| <plant> has died because of cold / blight / poison / pollution / rot / being left unharvested / light | NegativeEvent | A crop or special plant died; the cause is in the text. | Cold: the growing season ended or a cold snap came. Unharvested: enable Plant cutting or Growing. See growing docs. |
| We have struck <resource> | PositiveEvent | Mining exposed a vein. | Designate it. |
| Deep drill resources exhausted | TaskCompletion | The drill's deposit ran out; with rock left to mine instead, the drill is forbidden. | Move the drill, or unforbid to drill stone. |
| A roof has collapsed (too far from support) | SilentInput | A roofed cell was more than the allowed distance from a wall or column and fell, crushing nothing. If something was crushed a letter is sent instead. | Leave supports when mining and when removing walls; see `get_map_view` roofs. |
| <bed> assigned to <pawn> was destroyed; <pawn> is no longer assigned to <bed> | CautionInput | A bed was removed or reassigned. | Assign a bed with `assign_owner`. |
| <pawn> refuses to do this because of their ideoligion | RejectInput | Ideology. A forced order conflicts with a precept. | Order someone of another ideoligion. |

## Animals

| Gist of the text | Type | Cause | What to do |
|---|---|---|---|
| <handler> successfully tamed <animal> | PositiveEvent | A taming attempt worked; a variant gives the animal's new name. | Assign an area or pen. |
| Warning: <animal> may attack upon failed taming attempts | CautionInput | The tame order was given on a species with a revenge chance, shown in the text. | Weigh the risk; keep fighters near. |
| No handler capable of taming <animal> | CautionInput | Nobody has the Animals skill the species needs. | Cancel, or train a handler. |
| No suitable animal pen for <animal> | NeutralEvent | A roaming-type animal was tamed or bought and no pen fits it. | Build a pen (`set_pen`). |
| <animal> has started to roam away | ThreatSmall | A roamer outside a pen began walking to the map edge. | A handler must rope it back; needs Handling work and a pen. |
| <animal> returned to the wild (lack of taming maintenance) | NegativeEvent | Tameness decayed to zero with no handler keeping it up. | Keep Handling enabled; fewer animals per handler. |
| <animal> has lost a skill | NegativeEvent | Training decayed. | Same. |
| <animal> is pregnant; <pawn> and <animal> have formed a bond | (type unverified) / PositiveEvent | Herd and bond news. | A bonded animal's death upsets its master. |
| <animal> had a mental break over <master>'s death | ThreatSmall | A bonded animal went manhunter or similar when its master died. | Treat as a hostile animal; see combat-threats.md. |
| <animal> found <item> while foraging | PositiveEvent | A trained animal dug something up. | Haul it. |

## Trade, visitors and factions

| Gist of the text | Type | Cause | What to do |
|---|---|---|---|
| Relations with <faction> have changed from A to B (reason) | (type varies, unverified) | A goodwill change. | Watch for crossing into hostile; see trade docs. |
| The trade caravan from <faction> is leaving | NeutralEvent | The caravan's stay ended. | Trade before this; `get_trade`. |
| <ship> has left comms range | SituationResolved | An orbital trader is gone. | None. |
| <visitors> are leaving (dangerous temperature, weather, conditions) | NeutralEvent | Guests or traders left early because the map is unsafe. | None. |
| <visitors> are taking a wounded guest | (type unverified) | Guests carry away one of their own who was downed. | Do not block them. |
| <faction> accept your gift but do not appreciate it | NegativeEvent | A gift gave no goodwill. | Give something of more value. |
| While talking with <trader>, <pawn> learned of a new quest | PositiveEvent | A quest was added. | `list_quests`. |

## Caravans, pods and shuttles

| Gist of the text | Type | Cause | What to do |
|---|---|---|---|
| <caravan> has run out of food | ThreatBig | A travelling caravan has nothing edible left. | Forage, trade, hunt at a stop, or turn back. |
| <enemies> have arrived and are attacking; more on the way | ThreatBig | Reinforcements reached a site the colony is on. | Finish and leave. |
| <caravan> has arrived at its destination | TaskCompletion | Travel done. | Next order with `order_caravan`. |
| <caravan> couldn't reach its destination | NegativeEvent | The planned arrival action is no longer possible. | Give a new order. |
| Area now safe; caravan can be reformed | NeutralEvent / SituationResolved | All enemies on a temporary map are gone; a variant says rooms remain unexplored. | Reform from the world map when done. |
| Reform the caravan now (map closing) | NeutralEvent | A temporary map is about to close. | Reform at once; anyone left is lost. |
| Transport pod loading complete; shuttle is loaded and can launch | TaskCompletion | Loading finished. | Launch with `launch_transporters`. |
| The loading process has been canceled (pod, launcher or shuttle destroyed) | NegativeEvent | Part of the launch group was destroyed. | Rebuild and reload. |
| Your transport pods have arrived | TaskCompletion | Pods landed; a variant says the contents were lost because no colonist was aboard and nothing was there to receive them. | None. |
| <pawn> has been removed from the caravan; formation terminated or paused | (type unverified) | A pawn forming a caravan was downed, broke or left; a mental break pauses formation. | Re-form once the pawn recovers. |

## Biotech, Anomaly and Odyssey extras

| Gist of the text | Type | DLC | Meaning |
|---|---|---|---|
| <pawn> ejected from a biosculpter pod / gene extractor (no power) | NegativeEvent | Ideology / Biotech | The occupant came out early because power was lost. |
| Embryo destroyed in a growth vat (biostarvation); occupant ejected | NegativeEvent / NeutralEvent | Biotech | The vat ran without power or nutrition too long. |
| <pawn>'s labor reached its final stages; gave birth | PositiveEvent | Biotech | Birth is close or done. |
| <mechanitor> has lost control of a mech / disconnected | NeutralEvent | Biotech | The mech has no overseer; see the uncontrolled-mechs alert. |
| A mech charger was destroyed while <mech> was charging | NegativeEvent | Biotech | That mech goes berserk. |
| <pawn> woken from deathrest by sunlight | NegativeEvent | Biotech | Deathrest was interrupted by sunlight on the sleeper. |
| Pollution has increased at <tile> | NegativeEvent | Biotech | World pollution spread. |
| Warning: <entity> is below minimum containment strength; no rooms have enough | ThreatSmall | Anomaly | The captured entity may escape; strengthen the room. |
| <entity> has died on a holding platform | NegativeEvent | Anomaly | Lost a study subject. |
| The hate chanting has increased; cultists are in a trance | ThreatSmall / NeutralEvent | Anomaly | A cult ritual is progressing; see combat-threats.md. |
| <pawn> intrigued by the golden cube; obsession intensified; cube withdrawal | NeutralEvent | Anomaly | Stages of the cube's hold on a pawn. |
| The blood rain has driven <pawn> berserk / manhunting | NeutralEvent | Anomaly | Blood rain pushed a pawn or animal into that state; see mental-states.md. |
| Gravship launch called off; <ship> is ready to launch again | NegativeEvent / NeutralEvent | Odyssey | Launch state changes; see gravship docs. |
| <pawn> cannot board / exit <ship> | NegativeEvent | Odyssey | A pawn could not path to or from the gravship. |

## Order refusals

About 180 of the game's message call sites are `RejectInput`: the reason an order was refused ("cannot be placed on ...", "need more fertile terrain", "must be placed within range of ...", "<pawn> is incapable of manipulation", "you do not have enough silver"). When RimMCP gives the order, the same refusal comes back in the tool's reply, so the feed line is a duplicate. When the player gives the order, the feed line tells the agent what the player just tried.

## Left out, and how to find the rest

- The code has about 760 places that show a message, with about 480 distinct fixed texts found; the tables cover the ones that change what an agent should do. Left out: order refusals in detail, ritual role-picker notes, clipboard, storage-link, screenshot, mod and developer messages, one-off quest texts, and most Anomaly flavour lines.
- Messages have no defName. To act on one not listed here, read its `text` and `targets`, then look at the target with `get_pawn`, `get_building` or `find_things`.
- Rows tagged "type unverified" are messages whose text was confirmed in the game's language files but whose type could not be confirmed from the code that sends them.
