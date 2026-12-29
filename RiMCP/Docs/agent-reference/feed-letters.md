# Letters in the event feed

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

A letter is the envelope the game stacks along the screen's right edge. RimMCP writes one feed line per letter (`letterDef`, `label`, `text`, `tick`, `faction`, `quest`, `targets`, and `waiting` when it was still on the stack as the line was written) and `get_events` lists the ones still waiting with their options. This file explains what each `letterDef` means and what the common labels are telling you. Letters raised by storyteller incidents are in feed-incidents.md; this file covers the defs and the letters the game raises from its own code.

Time: 60 ticks = 1 second at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

## How letters behave

- Every letter that arrives is also added to the History archive, so a letter that has left the stack can still be read with `get_events`.
- Pausing is decided by the player's "automatic pause" setting compared with the letter def's pause mode. The setting's levels are Never < MajorThreat < AnyThreat < AnyLetter and the default is MajorThreat. A letter pauses the game when the setting is at or above the def's mode. With the default setting only the ThreatBig family pauses.
- A def that sets no pause mode has the mode AnyLetter: it pauses only if the player chose "any letter".
- A letter can arrive late: the game can queue one with a delay, and letters from things falling from the sky (meteorites, obelisks) arrive on impact, not when the incident fires.
- A letter with a time limit shows the remaining hours after its label, opens itself on its last tick, and then leaves the stack. Answer these before the limit.
- Feed severity is RimMCP's own mapping (see the table). `set_notifications minSeverity` drops lines below the chosen level, except a letter that expires (it has `expiresAtTick`: joiners, visitors, quest offers and other timed choices), which is written whatever its severity. The game-over letter is critical.

## Every LetterDef

Pause column: the def's pause mode. "Any letter" means it pauses only under the player's most eager setting.

| letterDef | DLC | Carries | Pause mode | Feed severity | Waits for an answer |
|---|---|---|---|---|---|
| ThreatBig | Core | A major threat: raids, sieges, infestations, manhunter packs, prison breaks, mech clusters, most Anomaly attacks | MajorThreat | critical | No |
| ThreatSmall | Core | A lesser threat: one mad animal, a dangerous mental break, toxic fallout, cold snap, heat wave, flashstorm, beavers | AnyThreat | high | No |
| NegativeEvent | Core | Bad news that is not an attack: disease, eclipse, solar flare, short circuit, blight, non-violent mental breaks, kidnapping, failed surgery | Any letter | medium | No |
| NeutralEvent | Core | Information: visitors, wild man, migration, faction leader change, area revealed | Any letter | low | No |
| PositiveEvent | Core | Good news: traders, joiners, cargo pods, recruit success, inspirations, masterwork crafted | Any letter | low | No |
| Death | Core | A colony pawn died. Label is "Death: <name>" | Any letter | medium | No |
| NewQuest | Core | A quest became available or was accepted automatically | Any letter | low | No (accept with `respond_to_quest`) |
| NewQuest_ThreatBig | Core | A quest that is itself a major threat (Royalty problem causer) | MajorThreat | critical | No (quest) |
| RitualOutcomePositive | Core | A ritual or ceremony ended well | Any letter | low | No |
| RitualOutcomeNegative | Core | A ritual ended badly | Any letter | medium | No |
| BundleLetter | Core | The stack's overflow envelope: when more letters wait than fit on screen the oldest are folded into it. Not news in itself | Any letter | low | No |
| RansomDemand | Core | A faction offers a kidnapped colonist back for silver | Any letter | medium | Yes, 60,000 ticks (1 day) |
| ChoosePawn | Core | A quest asks which colonist receives something (for example honor) | Any letter | low | Yes |
| AcceptVisitors | Core | People ask to join or stay (quest join offers, charity cases) | Any letter | low | Yes: accept, reject, postpone |
| AcceptJoiner | Core | A single wanderer asks to join | Any letter | low | Yes: accept, reject, postpone |
| BetrayVisitors | Core | A quest's guests can be betrayed; the letter stays while that is possible | Any letter | medium | Offers only viewing options and close |
| GameEnded | Core | No colonist is left. Options: keep watching, start new wanderers, main menu | Any letter | critical | Yes |
| RelicHuntInstallationFound | Ideology | A relic-hunt quest step revealed a site | Any letter | low | No |
| BabyBirth | Biotech | A baby was born (or came out of a vat). Offers naming | Any letter | low | Optional: name before the naming deadline, 60,000 ticks (1 day) after birth |
| BabyToChild | Biotech | A baby aged into a child. For a slave-born child it asks whether the child is a colonist or a slave | Any letter | low | Yes, 30,000 ticks (12 hours) |
| ChildBirthday | Biotech | A growth moment: choose passions and a trait | Any letter | low | Yes, 120,000 ticks (2 days); use `choose_growth_moment` |
| ChildToAdult | Biotech | The last growth moment, at adulthood. Same choice dialog | Any letter | low | Yes, 120,000 ticks (2 days) |
| HumanPregnancy | Biotech | A colonist is pregnant | Any letter | low | No |
| Bossgroup | Biotech | A summoned mechanoid boss group has arrived | MajorThreat | critical | No |
| AcceptCreepJoiner | Anomaly | A strange joiner asks to come in. Options: accept, capture, reject | Any letter | low | Yes |
| EntityDiscovered | Anomaly | A new entity was seen; research on it is now possible | Any letter | low | No (view-only options) |

Notes on the choice letters:

- RansomDemand: the fee is the pawn's market value times 1.2 to 2.2. Paying needs that much silver the colony can launch (silver near a powered orbital trade beacon). The incident only fires when the colony has a powered comms console.
- AcceptVisitors, AcceptJoiner, ChoosePawn, BetrayVisitors, AcceptCreepJoiner and GameEnded cannot be dismissed with a right click; they stay until answered, until their quest ends, or until they time out. How long each quest keeps its offer open was not read (unverified).
- AcceptJoiner's accept option is disabled when the pawn would have no map to arrive on.
- Growth moments: what the game does with a growth moment nobody answered inside the 2 days was not confirmed (unverified). Answer it.
- BabyBirth opens by itself for a stillbirth or when the mother died (unverified: exact conditions).

## Letters raised by game code

Label column shows the label as the feed gives it; `<...>` is filled in by the game. "Def" is the `letterDef` you will see.

### Deaths and health

| Label | Def | DLC | Meaning | What to do |
|---|---|---|---|---|
| Death: <name> | Death | Core | A pawn of the player's faction died: colonist, slave, or a named colony animal (the animal's kind follows in brackets; a bonded animal adds a bonded suffix). Deaths of other pawns the player cares about come as an on-screen message, not a letter | Check `text` for the cause. Deal with the corpse (mood) and with whatever killed the pawn. A dead bonded animal upsets its master |
| Birthday | NegativeEvent | Core | A pawn had a birthday and gained one or more age-related conditions, listed in the text | Read the listed conditions with `get_pawn`; some can be treated or replaced with implants |
| <pawn>: <condition> (random health event) | NegativeEvent | Core | A pawn developed a condition from age or chance (heart attack, cataracts, and so on), or a condition led to a complication | A heart attack needs a doctor at once. See health.md |
| Disease: <name> | NegativeEvent | Core | A pawn with a disease-prone trait caught a disease (the storyteller's disease letters use the same label, see feed-incidents.md) | Bed rest and tending. See health.md |
| <drug> addiction | NegativeEvent | Core | A pawn has just become addicted | See health.md for the drug's need interval and withdrawal |
| <drug> binge | ThreatSmall | Core | A pawn started a drug binge mental state | See mental-states.md |
| (surgery failure labels) | NegativeEvent | Core | An operation failed, in a minor, catastrophic or fatal way; the text names surgeon, patient and operation | Tend the patient at once. See medical.md for failure outcomes |
| <pawn> hit by friendly trap (label varies) | NegativeEvent | Core | A colony pawn walked onto one of the colony's own traps | Tend. Keep traps off paths colonists use |
| Zzztt... | NegativeEvent | Core | A short circuit: either a conduit fault (batteries on that net discharged into an explosion, or a fire started if little was stored) or a powered device or charged battery left in the rain | Put out fires, repair, and see power.md |
| Roof collapse | NegativeEvent | Core | Roof cells with no support within range fell | Rescue anyone hit; add support walls or columns before roofing or mining wide spans |

### Mental breaks and inspirations

| Label | Def | DLC | Meaning | What to do |
|---|---|---|---|---|
| <state label>: <name> | Depends on the state | Core + DLC | A pawn entered a mental state. The label is the state's own short label (for example "daze", "sad wander", "hide in room", "food binge", "gave up", "jailbreaker", "rebel", "confusion") | See mental-states.md for what the pawn will do and how it ends |
| <break label>: <name> | NegativeEvent | Core | A break with no ongoing state: run wild, or catatonic breakdown | Run wild: the pawn becomes a wild person and must be tamed or captured again. Catatonic: the pawn is down for days. See mental-states.md |
| <inspiration label> (work frenzy, go frenzy, shoot frenzy, inspired trade, recruitment, taming, surgery, creativity) | PositiveEvent | Core | A pawn is inspired. Each inspiration lasts up to 8 days (480,000 ticks) and the one-use kinds end when used | Use it: give the inspired pawn the matching task (the trade, the recruit attempt, the taming, the surgery, the crafting job) before it runs out |

Which def a mental-state letter uses (so you can tell danger from the severity alone):

| Def (feed severity) | States |
|---|---|
| ThreatSmall (high) | Berserk, FireStartingSpree, Jailbreaker, Slaughterer, MurderousRage, SadisticRage (Core); Rebellion (Ideology); EntityKiller, EntityLiberator (Anomaly) |
| NeutralEvent (low) | IdeoChange (Ideology); CubeSculpting (Anomaly) |
| NegativeEvent (medium) | Every other state that sends a letter: GiveUpExit, Wander_Psychotic, Wander_Sad, Wander_OwnRoom, WanderConfused, Tantrum, TargetedTantrum, BedroomTantrum, CorpseObsession, Binging_Food, InsultingSpree, TargetedInsultingSpree, PanicFlee, Manhunter (Core); PanicFleeFire, BerserkWarcall (Biotech); DarkVisions, InsaneRamblings, TerrifyingHallucinations, HumanityBreak (Anomaly); Terror (Odyssey) |
| No letter of their own | BerserkPermanent, Binging_DrugMajor and Binging_DrugExtreme (these send the "<drug> binge" letter above), Wander_Psychotic_Short, ManhunterPermanent, SocialFighting, Roaming, BerserkMechanoid, CocoonDisturbed (Core); BerserkTrance (Ideology); Crying, Giggling (Biotech); BerserkShort, ManhunterBloodRain (Anomaly) |

A mental-state letter is sent only for pawns the game notifies the player about; the exact filter was not read (unverified). The break's stated reason, when there is one, is appended to the text.

### Animals

| Label | Def | DLC | Meaning | What to do |
|---|---|---|---|---|
| <animal> revenge | ThreatSmall for one animal, ThreatBig when packmates within 24 cells join | Core | An animal turned manhunter because a pawn harmed it or failed to tame it. With big threats allowed there is a chance (half, scaled by the instigator when it was damage) that its nearby packmates turn too | Treat as manhunters. See combat-threats.md |
| <predator> hunting <prey> | ThreatBig | Core | A wild predator within 60 cells has picked a colonist as prey. Repeats at most once per 2,500 ticks per predator | Draft and shoot it, or get the pawn indoors. A tame animal being hunted gets a message instead |
| Mad <animal> / Mad <animals> | ThreatSmall / ThreatBig | Core | Storyteller animal insanity. See feed-incidents.md | |

### Prisoners, slaves, recruits

| Label | Def | DLC | Meaning | What to do |
|---|---|---|---|---|
| Prison break | ThreatBig | Core | One or more prisoners are escaping; the text lists them | Draft and recapture: arrest or down them. See prisoners.md |
| New recruit: <name> | PositiveEvent | Core | A recruit attempt succeeded; the prisoner is now a colonist | Assign a bed, work and outfit |
| <name> joins / Rescuee joins | PositiveEvent | Core | A rescued or tended guest chose to join | Same |
| Unwavering prisoner | NeutralEvent | Core | A captured pawn can never be recruited. The text says so and, with Ideology, mentions enslaving | Do not spend warden time on recruiting: release, enslave, convert or use otherwise |
| <name> kidnapped | NegativeEvent | Core | Raiders carried a colonist off the map. A ransom demand may follow later | Down or kill carriers before they reach the edge next time |
| Enslaved: <name> | PositiveEvent | Ideology | An enslave attempt succeeded | |
| Conversion | PositiveEvent | Ideology | A conversion attempt changed someone's ideoligion | |
| Slave rebellion: <name> / Slave escape: <name> / Local slave rebellion / Local slave escape / Grand slave rebellion / Grand slave escape | ThreatBig | Ideology | Slaves are fighting or running; "local" is the slaves near the instigator, "grand" is all of them. Rebellion means they attack; escape means they head for the edge | Draft and subdue. Suppression lowers the chance (see prisoners.md) |

### Relationships and social

| Label | Def | DLC | Meaning |
|---|---|---|---|
| New lovers | PositiveEvent | Core | Two pawns became lovers. They want a shared double bed |
| Affair | NegativeEvent | Core | A romance attempt succeeded while one of them had a partner; expect a mood hit for the partner |
| Breakup | NegativeEvent | Core | Lovers or spouses split; mood hit, and they need separate beds |
| Marriage is on! | PositiveEvent | Core | A proposal was accepted; a ceremony will be organised later |
| Rejected proposal | NegativeEvent | Core | A proposal was turned down; mood hit |
| Relationship | NeutralEvent (varies) | Core | An arriving pawn (raider, visitor, refugee) is related to a colonist. Killing or harming a relative costs mood |
| Psychic bond | PositiveEvent | Biotech | A psychic bond formed between lovers |
| (gathering titles: party, marriage ceremony and similar) | PositiveEvent | Core | A colonist started a gathering at a spot. Attendees get recreation and a mood bonus; it interrupts work |

### Factions, traders and visitors

| Label | Def | DLC | Meaning | What to do |
|---|---|---|---|---|
| Hostile: <faction> | NegativeEvent | Core | Goodwill fell far enough that the faction is now an enemy | Expect raids from it. See research-trade-goodwill.md |
| Allied: <faction> | PositiveEvent | Core | The faction is now an ally | Allies can be called for military aid |
| Enemy now neutral: <faction> | PositiveEvent | Core | Hostilities ended | |
| Ally now neutral: <faction> | NeutralEvent | Core | The alliance lapsed | |
| (faction leader changed / died) | NeutralEvent | Core | A faction has a new leader | |
| Faction base proximity | NegativeEvent | Core | A settlement of yours is close to another faction's base and goodwill with it is dropping over time | |
| Gift from <faction> | PositiveEvent | Core | Visitors left a gift | Haul it in |
| <trader kind> from <faction> | PositiveEvent | Core | A trader caravan arrived. See feed-incidents.md | |
| Caravan request, Peace talks success / triumph / flounder / backfire / disaster | varies | Core | World quest results | See the letter text |
| (law violation detected) | NegativeEvent | Royalty | A titled pawn's faction saw a forbidden act, costing goodwill | |

### Quests

| Label | Def | DLC | Meaning | What to do |
|---|---|---|---|---|
| Quest available: <name> | NewQuest (or the quest's own def) | Core | A quest offer; the feed line carries `quest.id` | Read it with `list_quests`, answer with `respond_to_quest` before it expires |
| Quest active: <name> | NewQuest | Core | A quest that was accepted automatically | Read what it demands |
| Quest failed / Quest completed / Quest no longer available | varies | Core | A quest ended | |
| Pods arrived, People arrived, People join | varies | Core | A quest delivered things or people | Haul or house them |
| Caravan detected | ThreatBig | Core | An enemy site noticed your caravan's map; a raid on that map is on a countdown given in the text | Finish and leave before it runs out |
| Area revealed | NeutralEvent, or ThreatBig when mechanoids were inside | Core | A hidden room was opened | With mechanoids: they wake and fight. Be ready before opening ancient structures |
| Ancient danger | (unverified) | Core | A colonist came near a sealed ancient shrine | Leave it sealed until the colony can fight what is inside |

### Royalty, Ideology, Biotech

| Label | Def | DLC | Meaning |
|---|---|---|---|
| <title> title gained: <pawn> | PositiveEvent | Royalty | A pawn was given a title. A "Title rewards" letter lists what comes with it. See royalty.md for what the title now demands |
| <title> title lost: <pawn>, Heir lost, <pawn>'s title changed | varies | Royalty | Title changes |
| Bestowing ceremony expired | (unverified) | Royalty | The bestower left without holding the ceremony |
| Psylink gained | PositiveEvent | Royalty | A pawn's psylink level rose and a new psycast may be available |
| Persona bond: <pawn> | PositiveEvent | Royalty | A persona weapon bonded to a pawn; no other pawn may use it while the bond lasts |
| <pawn> issues decree | NewQuest-style | Royalty | A titled pawn demands something; refusing costs mood |
| Royal tribute collector | PositiveEvent | Royalty | See feed-incidents.md |
| <role> role activated / deactivated, <pawn>'s <role> role lost | NeutralEvent | Ideology | The number of believers crossed the count a role needs, or a role holder was unassigned |
| <outcome> <ritual> | RitualOutcomePositive or RitualOutcomeNegative | Ideology, Royalty | A ritual finished with the named outcome. See ideology.md |
| Relic found / lost / destroyed, Relics collected | varies | Ideology | Relic quest progress |
| Connected <tree> destroyed, <tree> connection | varies | Ideology | Gauranlen tree connection changes |
| Primary ideoligion changed, Reform ideoligion | varies | Ideology | Colony belief changes; reform becomes available at enough development points |
| <name>'s baby prep | PositiveEvent | Biotech | A pregnancy entered its third trimester: prepare a bed, a doctor and a crib |
| <name> in labor! | NeutralEvent | Biotech | Labor started; a birth ritual can be held now. A doctor should be free |
| <name> became a child | BabyToChild or PositiveEvent | Biotech | A baby grew up; the choice version appears for slave-born children |
| <name> became an adult | ChildToAdult | Biotech | Final growth moment |
| <name> adopted | BabyBirth | Biotech | A child was adopted |
| Mech(s) gone feral | ThreatBig | Biotech | Mechanoids lost their overseer for too long and turned hostile |
| Mechlink available / installed, Mechanitor casket found | PositiveEvent | Biotech | Mechanitor quest progress |
| <boss> arrived / summoned | Bossgroup / varies | Biotech | A called boss group is coming or has arrived |
| Involuntary deathrest, Regeneration coma | (unverified) | Biotech | A sanguophage-type pawn collapsed into deathrest or a coma; it is out for days |

### Anomaly and Odyssey

One line each; the behaviour of entities is in anomaly.md.

| Label | Def | DLC | Meaning |
|---|---|---|---|
| New research available | EntityDiscovered | Anomaly | First sight of an entity type |
| Entity escape | ThreatBig | Anomaly | Entities broke out of holding platforms |
| (metalhorror emerging) | ThreatBig | Anomaly | Metalhorrors burst out of infected colonists |
| Revenant attack, Revenant emergence, Revenant killed, Revenant smear discovered | varies | Anomaly | Stages of a revenant hunt |
| Sightstealer shrieks / howling / revealed | varies | Anomaly | Invisible attackers are near or were exposed |
| <pawn> hypnotized | NegativeEvent | Anomaly | A revenant put a colonist into a coma-like state |
| Obelisk activation / mutation / duplicate / failure, Hostile obelisk duplicate, Colonists disappearing, <pawn> reappeared | varies | Anomaly | Results of studying or triggering an obelisk |
| Darkness soon / wavering / lifting | varies | Anomaly | Stages of the unnatural darkness quest |
| Death pall clearing | NeutralEvent | Anomaly | The death pall ended |
| Pit gate closing, Undercave unstable, Colonists returned | varies | Anomaly | Pit gate and labyrinth events; an unstable undercave must be left before it collapses |
| Cube coma: <pawn>, Corpse appearance / disappearance, Floor etchings, Embrace the void | varies | Anomaly | Golden cube, unnatural corpse and void storyline events |
| Ghoul betrayal | ThreatBig | Anomaly | A ghoul turned on the colony |
| Lava flow, Lava emergence, Seasonal flooding | ThreatSmall | Odyssey | See feed-incidents.md |
| Attack begun | NegativeEvent (unverified for the pod and gravship variants) | Core, Odyssey | Your caravan, pods or gravship entered an enemy base |
| Incoming mechanoids, Mechanoid assault, Defense response, Relay defense response, Mechhive signal | varies | Odyssey | Mechhive storyline threats |
| Rare catch | PositiveEvent | Odyssey | A fishing pawn caught something unusual |
| Surveying scanner | NeutralEvent | Odyssey | A quest scanner arrived |

### Other one-off letters

| Label | Def | DLC | Meaning |
|---|---|---|---|
| Masterwork / legendary crafted (label varies) | PositiveEvent | Core | A crafter made a masterwork or legendary item |
| Scanned underground: <resource> | PositiveEvent | Core | The ground-penetrating scanner found a deposit; place a deep drill on it |
| Distant resource scanned | PositiveEvent | Core | The long-range mineral scanner found a site (a quest) |
| Reactor ready | PositiveEvent | Core | The ship reactor finished starting up |
| Summer | NeutralEvent | Core | A one-time warning before the first summer on a hot map |
| Caravan destroyed / Caravan lost / Inhabitants abandoned | NegativeEvent | Core | Pawns were lost with a caravan or a closed map |
| Caravan arrived at <place> | NeutralEvent | Core | A caravan entered a map |
| (research discovered title) | NeutralEvent | Core | Finishing a project revealed another |
| (techprint applied) | PositiveEvent | Royalty | A techprint was used toward a project |

## What was left out

- Around 390 places in the game raise letters. This file covers the ones that change what an agent should do; quest-internal letters (each quest script writes its own labels and text), psychic ritual results, gravship landing outcomes, and most Anomaly study letters are grouped or omitted.
- Letter texts are not reproduced. The feed's `text` field and `get_events detail=normal` give the game's own wording for the letter in front of you.
- For a label not listed here: the `letterDef` still tells you the class of news, `targets` tells you where to look, and `quest` ties it to `list_quests`.
