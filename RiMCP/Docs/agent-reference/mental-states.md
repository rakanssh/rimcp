# Mental breaks, mental states and inspirations

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

What this covers: every `MentalBreakDef` (33) and every `MentalStateDef` (46) in Core and the five DLCs, plus the two Biotech baby fits and the eight inspirations. RimMCP reports the state as `mentalState` (the MentalStateDef defName) in `get_pawn`, `list_pawns`, `list_threats` and watch fields. Mood thresholds and the mood need itself: see needs-mood.md. Manhunter packs as a combat threat: see combat-threats.md. Prisoners and arrest aftermath: see the prisoners topic in the index.

Time units: 60 ticks = 1 second at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 game day.

Counts per DLC (concrete defs, abstract bases left out):

| DLC | MentalStateDefs | MentalBreakDefs |
|---|---|---|
| Core | 29 | 21 |
| Royalty | 0 | 1 |
| Ideology | 3 | 2 |
| Biotech | 4 (2 are baby fits) | 1 (plus 2 MentalFitDefs) |
| Anomaly | 9 | 8 |
| Odyssey | 1 | 0 |

## Break versus state

- A mental break (`MentalBreakDef`) is the event the mood system picks. Most breaks start a mental state of the same name. Three do not leave the pawn in a lasting state of their own: `Catatonic` (adds a hediff), `RunWild` (the pawn leaves the faction) and `WildDecree` (a decree quest plus a wander state).
- A mental state (`MentalStateDef`) is what the pawn is in. States also start without a break: from drugs and withdrawal, illnesses, traits, psycasts, abilities, animal events and entities.
- `mentalState` is null for a catatonic pawn (look for hediff `CatatonicBreakdown`) and for a pawn that ran wild (it is now a factionless wild man).
- Several defs share a label: `Berserk`, `BerserkPermanent` and `BerserkShort` all read "berserk"; `Manhunter`, `ManhunterPermanent` and `ManhunterBloodRain` all read "manhunter". Use the defName to tell them apart.

## How a mood break is chosen

- Three thresholds come from the pawn's `MentalBreakThreshold` stat: minor = the stat, major = 4/7 of it, extreme = 1/7 of it. Values and modifiers: see needs-mood.md.
- Mood must stay below a threshold for 2,000 ticks before that intensity can fire. After that the game rolls every 150 ticks with a mean time of 4 days (minor), 0.8 days (major) or 0.5 days (extreme). The lowest threshold the mood is under decides the intensity.
- No break can start while the pawn is downed, asleep, already in a mental state, or within 15,000 awake ticks (6 hours) of recovering from the last state.
- Hediff stages that block breaks stop all of this. In the data only the Anomaly `MindNumbSerum` hediff does so.
- Pawns that are not the player's (guests, prisoners) only ever get extreme breaks from mood.
- Within the intensity, one break is drawn by weight (`baseCommonality`, table below) from those that can occur. If none at that intensity can occur, the next lower intensity is used.
- Trait limits: a Pyromaniac's extreme break is always the fire spree when it can occur; a Gourmand's minor break is always the food binge; a pawn with the void fascination trait always gets entity liberator at extreme. Teetotalers never get drug binges.
- Biotech genes scale the weight of aggro-category breaks: `Aggression_DeadCalm` x0, `Aggression_Aggressive` x2, `Aggression_HyperAggressive` x999.
- Anomaly: with the DLC active each mood break has a chance to be drawn from the Anomaly list instead, set by monolith level (5%, 20%, 40%, 60%, 60%, 20%, 0% in the order the levels are defined). Creepjoiners always draw from the Anomaly list. If no Anomaly break of that intensity can occur, a normal one is used.
- Anomaly + Ideology: while a pawn's ideoligion has the `Inhumanizing_Required` precept and the pawn is not yet inhumanized, every mood break is a `HumanityBreak`, whatever the intensity.
- Blood rain and frenzy field (Anomaly): a pawn with hediff `BloodRage`, or with `FrenzyField` past its first stage, turns any mood break into `Berserk`.

## What ends a state

Checked every 30 ticks, in this order:

1. Age reaches `maxTicksBeforeRecovery`, or a forced limit set by the ability that caused it.
2. Age is past `minTicksBeforeRecovery` and a random roll succeeds (mean time `recoveryMtbDays`).
3. The state has "ends on sleep" and the pawn is asleep.

Other ways out:

- Downed: every state ends when the pawn is downed (pain, blood loss, anesthesia, being beaten down), except `ManhunterPermanent`, `ManhunterBloodRain`, `Roaming`, `HumanityBreak`, `Crying` and `Giggling`.
- Collapse from exhaustion ends every state except the same list plus `BerserkTrance`.
- Being made a prisoner (a successful arrest or capture) clears the state for every def.
- Royalty psycast `WordOfSerenity` ends any state on a non-animal except `Jailbreaker`, and removes a catatonic breakdown. Psyfocus cost is 30% for a minor break, 50% major, 70% extreme.
- State-specific ends are listed per state below (target dead, nothing left to do, hit cap and so on).

Defaults when a def gives no value: minimum 10,000 ticks (4 hours), mean recovery time 0.3 days after the minimum, no maximum, sleep does not end it.

## Catharsis

- Thought `Catharsis`: +40 mood for 3 days, stacks up to 5. Given when a state that was caused by mood ends, by any route including being downed. Every Core mood state and `IdeoChange` grants it.
- Thought `VoidCatharsis` (Anomaly): +30 mood for 3 days, stacks up to 5. Given instead by the five Anomaly mood states (`DarkVisions`, `InsaneRamblings`, `EntityKiller`, `EntityLiberator`, `TerrifyingHallucinations`).
- A state not caused by mood (drug, illness, psycast, trait timer, arrest refusal) gives no catharsis.
- `Catatonic` gives `Catharsis` when the hediff wears off. `RunWild` gives it at once.
- Whether an arrest (as opposed to downing) grants the thought is (unverified).

## What the player can and cannot do

**Drafting and orders.** Starting any mental state undrafts the pawn (and a mechanitor's mechs). A colonist in a mental state is not player-controlled: no draft toggle, no orders, no work. `set_pawn_drafted` and `order_pawn` cannot apply until the state ends.

**Arrest.** Offered on a humanlike that is not a baby when all of these hold:
- the arrester is drafted, can use its hands and can reach the target;
- a prisoner bed is free;
- the target is not hostile to the player, and is not both in an aggro state and hostile to the arrester. In practice the berserk family cannot be arrested, because those states make the pawn hostile to everyone.

Chance that the target accepts:
- 100% if the target is downed, incapable of violence, has the dead calm gene, or is a colonist who counts as guilty. A colonist in any aggro-category state except `BerserkTrance` counts as guilty while the state lasts, so tantrums, sadistic rage, murderous rage, slaughterer, entity slayer and social fights are arrested at 100%.
- Otherwise the arrester's `ArrestSuccessChance` stat: 60% plus 7.5% per Social level, capped at 100% (reached at Social 6), reduced by poor Manipulation, never below 60%; 40% if the stat is disabled for the arrester. The target's pawn kind can scale it.
- On refusal the target goes `Berserk` (not caused by mood, so no catharsis) unless it belongs to a faction already hostile to the arrester.

A successful arrest ends the state and makes the pawn a prisoner of the colony with fresh resistance and will; it drops and forbids its gear. Arresting a member of another faction counts as capturing them for that faction's relations.

**Downing.** Beating the pawn down with blunt melee, or anesthetising it if an operation can be queued, ends the state (exceptions above) and grants catharsis for mood breaks. Risk: injury or death.

**Doors.** Whether forbidding a door keeps a pawn in a mental state from using it is (unverified); do not rely on it. Which states break doors down:

| Behaviour | States |
|---|---|
| Bashes doors to reach targets | `Berserk` family (`Berserk`, `BerserkPermanent`, `BerserkShort`, `BerserkTrance`, `BerserkMechanoid`, `BerserkWarcall`), `MurderousRage`, `PanicFlee` (to leave the map) |
| Does not path through closed doors it cannot open; waits near the door | `Manhunter` family |
| Only goes where it can already walk | all tantrums, insulting sprees, slaughterer, jailbreaker, corpse obsession, fire spree, wander states |

**Fires.** Pawns in most colonist mood states still beat out fires next to them. Pawns in `Berserk`, `FireStartingSpree`, `Wander_Psychotic`, `WanderConfused`, `PanicFlee`, the manhunter states and `SocialFighting` do not.

**Caravans.** Only these states can start on a caravan member off-map: berserk family, `FireStartingSpree`, `Wander_Psychotic`, `Wander_Sad`, `WanderConfused`, `PanicFlee`, manhunter family, `SocialFighting`, the Anomaly rambling states, `HumanityBreak`, baby fits. An extreme one raises a ThreatSmall message.

## Colonist mood breaks (Core)

All are Core. "Sleep ends" means the state ends as soon as the pawn falls asleep; pawns in most of these states still go to bed when rest drops under 15% and eat when food drops under 5%, so sleep is the usual natural end.

### Extreme

| Break / state defName | Label | Weight | Duration (ticks) | Sleep ends | Category |
|---|---|---|---|---|---|
| `Berserk` | berserk | 1 | 40,000 to 60,000; mean 0.166 d after min | yes | Aggro |
| `FireStartingSpree` | fire starting spree | 1, Pyromaniac only | 6,000 to 10,000; mean 0.033 d after min | yes | Malicious |
| `Binging_DrugExtreme` | binging on drug (hard) | 1 | 40,000 to 60,000; mean 0.133 d after min | yes | Misc |
| `Catatonic` | catatonic | 1 | hediff lasts 100,000 to 300,000 | n/a | no state |
| `Jailbreaker` | inducing prisoner to escape | 1 | exactly 60,000 | yes | Malicious |
| `Slaughterer` | slaughterer | 0.75 | 8,000 to 12,000; mean 0.033 d after min | yes | Aggro |
| `MurderousRage` | murderous rage | 1, scaled by colony size | exactly 100,000 unless the target dies | yes | Aggro |
| `RunWild` | run wild | 0.5, scaled by colony size | permanent | n/a | no state |
| `GiveUpExit` | giving up and leaving | 1, scaled by colony size | min 10,000; mean 0.3 d after min; no max | no | Misc |

- **Berserk.** Attacks any standing, visible pawn within 40 cells that it can reach: colonists, prisoners, animals, visitors, enemies. Melee only, one attack per job, even if it holds a gun. Bashes doors. Hostile to everyone, so colonists and turrets shoot back and it cannot be arrested. Half the time it stands for 90 ticks between attacks. Respond by keeping others away behind distance, or down it with blunt weapons.
- **FireStartingSpree.** Needs the Pyromaniac trait; colonists only, not prisoners. Each cycle: 75% chance to ignite a random flammable building, item or plant in the nearest region that is not entirely forbidden, then a short wait. Does not attack pawns. Also starts by itself for Pyromaniacs at a mean of once per 50 days regardless of mood. Respond with firefighters following it, or arrest it.
- **Binging_DrugExtreme.** Colonists only, not prisoners; needs a drug it can reach and binge on. Picks a chemical it is addicted to first, otherwise a hard drug, otherwise any. Takes a dose roughly every 600 ticks (slower as drunkenness or overdose rises, up to x4 and x5), ignores forbidding and its drug policy, and skips doses that would push overdose severity to 0.786 or more. Raises a ThreatSmall letter naming the drug. Weight x1.4 per addiction it can binge on; x2.5 with chemical interest, x5 with chemical fascination. Leftovers: highs, tolerance, possible new addiction and overdose. Respond by arresting, or by removing reach to the drug before the break (forbidding does not help once it starts).
- **Catatonic.** Colonists on the map only. Adds hediff `CatatonicBreakdown` for 100,000 to 300,000 ticks (1.7 to 5 days); the hediff cuts the pawn's capacities for that time (how far is (unverified); expect it to need a bed and feeding). `mentalState` stays null. Catharsis follows.
- **Jailbreaker.** Colonists only; needs Talking and a reachable, awake, secure prisoner able to join a break. Walks to a random such prisoner and talks to it; on success a prison break starts at once and the colonist switches silently to `Wander_OwnRoom` (or `Wander_Sad`). Ends early if no eligible prisoner remains. Prison break itself is not a mental state: it is a group behaviour of the prisoners. Respond by arresting the colonist (non-aggro, so stat chance), downing it, or locking it away from the prison. Word of Serenity does not work on it.
- **Slaughterer.** Colonists only; needs a reachable colony animal. Kills up to 4 colony animals with the slaughter job, at least 3,750 ticks apart, ignoring designations; bonded and valuable animals are not spared. Cannot recover by chance before its first kill; ends at 12,000 ticks, after the fourth kill, or when no animal is reachable. Respond by arresting (100%) or by keeping animals behind doors it cannot open.
- **MurderousRage.** Colonists only. Picks one random humanlike of its own faction, or a prisoner of it, that it can reach, and attacks it in melee until it is dead, finishing it off when downed. Bashes doors. Uses its equipped melee weapon. If the target becomes unreachable it picks another (a message says so); if none, it recovers. Ends when the target dies. Weight x0.1 with 2 or fewer colonists, rising to x1 at 7. Respond at once: arrest (100%, it is not hostile to the arrester) or down it.
- **RunWild.** The colonist becomes a factionless wild man and stops being a colonist; a NegativeEvent letter arrives. Not possible when downed, for quest lodgers, for unrecruitable pawns, during toxic fallout or noxious haze, or when the season is too cold or hot for the pawn. Weight x0.1 at 2 or fewer colonists to x1 at 7. Getting the pawn back means taming or arresting the wild man.
- **GiveUpExit.** Not for prisoners, slaves or quest lodgers; surface maps only; weight 0 at 7 or fewer colonists rising to 1 at 12. Walks to a map edge and leaves. Whether a colonist that exits this way is lost for good is (unverified); treat it as lost. Respond by arresting before it reaches the edge (non-aggro: stat chance, failure means berserk).

### Major

| Break / state defName | Label | Weight | Duration (ticks) | Sleep ends | Category |
|---|---|---|---|---|---|
| `Binging_DrugMajor` | binging on drug (social) | 1 | 40,000 to 60,000; mean 0.133 d after min | yes | Misc |
| `Wander_Psychotic` | wandering in psychosis (letter: daze) | 1 | 70,000 to 90,000; mean 0.166 d after min | no | Misc |
| `Tantrum` | tantrum | 0.333 | 8,000 to 12,000; mean 0.033 d after min | yes | Aggro |
| `TargetedTantrum` | tantrum | 0.333 | 40,000 to 60,000; mean 0.166 d after min | yes | Aggro |
| `BedroomTantrum` | tantrum | 0.333 | 8,000 to 12,000; mean 0.033 d after min | yes | Aggro |
| `SadisticRage` | sadistic rage | 1 | 8,000 to 30,000; mean 0.033 d after min | yes | Aggro |
| `CorpseObsession` | corpse obsession | 0.4 | 50,000 to 70,000; mean 0.166 d after min | yes | Misc |

- **Binging_DrugMajor.** As the extreme binge but prefers social drugs. Same weights and limits.
- **Wander_Psychotic (daze).** Wanders anywhere on the map, harmless to others. Eats under 5% food, sleeps under 15% rest, and sleep does not end it. The danger is where it walks: into fire, cold, or enemies. Can affect any pawn, not only colonists. Arrest is possible but refusal means berserk; usually best left alone unless a threat is on the map.
- **Tantrum.** Colonists only; needs at least 2 smashable things within 40 cells. Smashes buildings of its own faction and item stacks worth 75 or more, picking nearer ones more often and switching target after a hit or after 1,250 ticks. Does not attack pawns. Uses its equipped melee weapon on objects.
- **TargetedTantrum.** Picks one building or item stack worth 300 or more, weighted by value, and attacks it until it is destroyed. If the target is gone or unreachable it picks another (message) or recovers. The letter names the target. Respond by arresting (100%) when the target matters.
- **BedroomTantrum.** As Tantrum but limited to things in the pawn's own bedroom (or within 8 cells of its bed if the bed is effectively outdoors). Needs an owned bed.
- **SadisticRage.** Colonists only; needs a standing prisoner of the colony within 40 cells that it can reach. Beats prisoners with bare-body attacks (fists, head), not its weapon, one attack at a time, switching target as in a tantrum. Stops after 7 attacks in total, at 30,000 ticks, or when asleep; a downed prisoner is no longer a target. Usually survivable for a healthy prisoner; tend the prisoner afterwards.
- **CorpseObsession.** Colonists only, not prisoners; needs Manipulation and a humanlike corpse in a reachable grave (Anomaly: an unnatural corpse haunting the pawn is taken first). Digs the corpse up and carries it to a public place, where colonists see it. Ends if no valid corpse remains. Whether it ends immediately after the delivery is (unverified).

### Minor

| Break / state defName | Label | Weight | Duration (ticks) | Sleep ends | Category |
|---|---|---|---|---|---|
| `Binging_Food` | binging on food | 0.8 | 25,000 to 45,000; mean 0.166 d after min | yes | Misc |
| `Wander_Sad` | sad wandering | 0.5 | 40,000 to 60,000; mean 0.166 d after min | yes | Misc |
| `Wander_OwnRoom` | sitting alone (letter: hide in room) | 0.5 | 40,000 to 60,000; mean 0.166 d after min | yes | Misc |
| `InsultingSpree` | insulting spree | 0.5 | 25,000 to 45,000; mean 0.166 d after min | yes | Malicious |
| `TargetedInsultingSpree` | insulting spree | 0.5 | 25,000 to 45,000; mean 0.166 d after min | yes | Malicious |

- **Binging_Food.** Colonists only, not prisoners; the colony must hold more than 10 nutrition of human-edible food. Eats a meal's worth about every 1,100 ticks beyond fullness, ignoring forbidding, allowing corpses and food restrictions. Cost: food stock. Gourmands also start it by themselves at a mean of once per 50 days.
- **Wander_Sad.** Colonists only. Wanders, does no work, harmless.
- **Wander_OwnRoom.** Colonists only; needs an owned bed in an enclosed room. Stays in that room. Harmless. Also the follow-up state of `Jailbreaker`, `IdeoChange` and `WildDecree`.
- **InsultingSpree.** Colonists only; needs Talking and at least 2 valid listeners within 40 cells. Follows a colonist or prisoner and insults it, changing target after an insult or 1,250 ticks. Each insult leaves an `Insulted` memory on the listener for 20 days. Targets must be awake, standing and not recently harmed.
- **TargetedInsultingSpree.** One target, a colonist (not a prisoner). Cannot recover by chance before the first insult lands. Ends if the target is no longer valid and no other is found; a message names a new target.

## Other Core states (not mood breaks)

| defName | Label | Who | Starts from | Duration and end | Category |
|---|---|---|---|---|---|
| `BerserkPermanent` | berserk | humanlike | hediff `Scaria` | never by itself; ends if scaria is cured; the pawn dies after 300,000 ticks (5 days) in the state | Aggro |
| `Wander_Psychotic_Short` | wandering in psychosis | any | no user found in the 1.7 data or code | min 2,500, max 90,000 | Misc |
| `WanderConfused` | confused wandering | any | `Dementia`, `Alzheimers`, `Anesthetic` wearing off | 3,500 to 120,000; mean 0.2 d after min | Misc |
| `PanicFlee` | panic fleeing | non-player humanlikes | damage below a health threshold; a raid group giving up | min 10,000; mean 0.3 d after min; or leaves the map | Misc |
| `Manhunter` | manhunter | animals, wild men | see below | min 10,000; mean 0.3 d after min; no max | Aggro |
| `ManhunterPermanent` | manhunter | animals | manhunter pack events, scaria | never by itself | Aggro |
| `SocialFighting` | social fighting | humanlikes | an insult or slight | min 420; mean 0.02 d (1,200 ticks) after min | Aggro |
| `Roaming` | roaming | colony roamer animals | unpenned roamer | until roped, penned, or it leaves the map | Misc |
| `BerserkMechanoid` | aggression judgement scramble | mechanoids | berserk psycasts on mechs; a mech charger destroyed while charging a mech | 40,000 to 60,000; mean 0.166 d after min | Aggro |
| `CocoonDisturbed` | cocoon disturbed | insects from a disturbed cocoon | cocoon wake-up (Core and Odyssey buildings) | never by itself | Aggro |

Other Core triggers for states listed earlier:

| Trigger | State | Rate |
|---|---|---|
| `LuciferiumAddiction`, need unmet | `Berserk` | mean once per 0.4 days |
| `GoJuiceAddiction`, `WakeUpAddiction`, `PsychiteAddiction` withdrawal | `Binging_DrugExtreme` / `Wander_Psychotic` | mean 40 days / 10 days |
| `SmokeleafAddiction` withdrawal | `Binging_Food` / `Binging_DrugMajor` | mean 30 days / 50 days |
| `AlcoholAddiction` withdrawal | `Binging_DrugMajor` | mean 40 days |
| `Dementia` | `WanderConfused` | mean 5 days |
| `Alzheimers` (by stage) | `WanderConfused` | mean 12, 9, 7, 4 days |
| `Anesthetic` wearing off / woozy | `WanderConfused` | mean 50 days / 5 days |
| Death of a bonded human | the bonded animal goes `Wander_Sad`, `Wander_Psychotic`, `Berserk` or `Manhunter`, 25% each | once |
| Refusing an arrest | `Berserk` | once |
| Single-use target-effect items (the berserk and manhunter target effects; item names (unverified)) | `Berserk` or `Manhunter` on the target | once |

Hediff stages can also cause a random mental break of allowed intensities; for an animal or wild man that always means `Manhunter`.

### Manhunter family

- **Targets.** Any pawn of tool-user intelligence or above (humans, and by that rule mechanoids) anywhere on the map that counts as an active threat. Downed pawns do not count, so a manhunter leaves a downed colonist alone. Dormant and invisible pawns and the colony's own non-fighting roamer animals do not count either. Other wild animals are ignored.
- **Hostility.** Hostile to every humanlike faction, to mechanoids, to Anomaly entities and to factionless humans. Colonists and turrets treat it as an enemy.
- **Turrets.** If no pawn is reachable it attacks a turret within 70 cells that it can see and reach.
- **Doors.** It only charges a target it can reach without opening a door. If the target is behind a door it walks to the last cell before the door and mills about within a few regions of it. One exception: if it was already chasing and its path fails with the blocking door within 6 cells, it hits that door 2 to 5 times before giving up. Do not open doors while it waits outside; shoot from behind walls or wait it out.
- **Needs.** It only eats when starving. It does not go to sleep to end the state.
- **End.** `Manhunter` ends by chance after 10,000 ticks (mean a further 0.3 days), or when downed. `ManhunterPermanent` never ends by time, sleep, downing or exhaustion: kill it, or with scaria it dies 5 days after turning. Whether every animal in a manhunter pack event carries scaria is (unverified).
- **Causes of `Manhunter`.** Revenge when harmed (chance = the animal's revenge-on-harm value x the difficulty factor, +50 points with scaria, x3 at point-blank falling to x1 at 30 cells, reduced by the attacker's hunting stealth); a failed taming attempt on some species; the mass animal insanity event; psychic animal pulsers; Royalty `ManhunterPulse`; hediff breaks; bonded-master death. When one animal turns in revenge there is a 50% chance (if big threats are allowed) that same-kind animals within 24 cells in the same area turn too. An animal with scaria gets `ManhunterPermanent` instead.
- A faction does not blame the player when a `ManhunterPermanent` animal kills its member on the player's map.

### PanicFlee

- A non-player, non-guest humanlike that takes violent damage flees when its health falls below a personal threshold (drawn per pawn from the pawn kind's range; many pawns never flee). A raid group that gives up puts its members in this state too.
- The pawn runs for the map edge and bashes doors in its way. It no longer counts as an active threat. It does not flee while already in an aggro state.

### SocialFighting

- Starts from an insult or slight between two humanlikes (base chance 0.5% for one interaction and 4% for the other; which is which is (unverified)). Chance is multiplied up to x4 at opinion -100 and down to x0.6 at +100, scaled by Manipulation and Moving, and by trait and hediff factors. Impossible if either is downed or the would-be attacker is incapable of violence.
- Both pawns fight with bare-body attacks, one at a time. Ends for both when either is downed, dead or gone, when one stops, or by chance after 420 ticks (mean 1,200 more). Usually ends in bruises; with strong natural weapons or bionics it can maim.
- Afterwards each gets, at 50% each, a memory about the other for 20 days: `HadCatharticFight` or `HadAngeringFight`.
- A pawn in a social fight still counts as attending a Royalty bestowing ceremony; any other state removes it.

### Roaming

- Only colony animals flagged as roamers, on a home map, from day 5 of the game, when not roped or penned and with a path to the map edge. A ThreatSmall message announces it and alert `Alert_AnimalRoaming` shows.
- The animal ambles toward an exit, waits 7,000 to 8,000 ticks near it, and leaves after that or after 60,000 ticks in the state. It ends when a handler ropes it or it enters a pen. Handlers can still interact with it.

## Royalty

| defName | Kind | Detail |
|---|---|---|
| `WildDecree` | break, Major | Titled colonists only. Weight comes from the pawn's highest title. Issues a decree quest, then puts the pawn in `Wander_OwnRoom` (or `Wander_Sad`). No own state. |
| psycast `Berserk` (level 5) | gives `Berserk` / `BerserkMechanoid` | 15 s x target's psychic sensitivity (900 ticks at 100%), range 19.9. |
| psycast `BerserkPulse` (level 6) | gives `Berserk` / `BerserkMechanoid` | 10 s x sensitivity (600 ticks), radius 2.9, range 14.9. |
| psycast `ManhunterPulse` (level 6) | gives `Manhunter` to animals | 60 s x sensitivity (3,600 ticks), radius 27.9, range 34.9. |
| psycast `WordOfSerenity` (level 4) | ends a state | See "What ends a state". |
| psycast neuroquake | gives `Berserk` / `BerserkMechanoid` map-wide outside its safe radius | Duration (unverified). |

Psycast-caused states end at the forced limit, are not caused by mood, and cannot be cast on a pawn already in a mental state.

## Ideology

| defName | Kind | Detail |
|---|---|---|
| `IdeoChange` | break, Extreme, weight 1; state "crisis of belief" | Not in classic mode. On start the pawn makes one conversion attempt toward a random ideoligion that takes 50 points off its certainty (if that empties certainty it converts and loses its role), then switches silently to `Wander_OwnRoom` or `Wander_Sad`. The letter says whether it converted. Catharsis follows. |
| `Rebellion` | break, Extreme, weight 1; state "rebelling" | Slaves only; needs Talking and another slave able to rebel. Exactly 60,000 ticks, sleep ends it. The slave walks to another slave and incites it; ends early if none is left. The slave rebellion event itself is a group behaviour, like a prison break: see the prisoners and slaves topic. |
| `BerserkTrance` | state from the role ability of the same name | Self-cast, 126 s (7,560 ticks). Aggro category but the pawn is not counted as guilty and gets no forced hostility, so it melee-charges only pawns already hostile to it within 40 cells (inferred from the state having no hostility override). Not ended by sleep or exhaustion. |

A ritual pattern `TrialMentalState` exists for putting a pawn on trial over a mental state; it is a ritual, not a state. Slaves in a mental state other than `Rebellion` are flagged when assigned to rituals.

## Biotech

| defName | Kind | Detail |
|---|---|---|
| `FireTerror` -> `PanicFleeFire` | break, Minor; state "panic-fleeing fire" | Needs the `FireTerror` gene and a fire nearby. The pawn runs from large fires (flees fires within 20 cells, about 24 cells away). Ends 60 ticks after it last was near fire; no random recovery before that. |
| `BerserkWarcall` | state from ability `AnimalWarcall` | Cast on an animal not owned by an NPC faction, range 49.9, 500 s (30,000 ticks), cooldown 15 days. The animal attacks whatever is hostile to the caster's faction within 65 cells, including buildings, and bashes doors. Sleep ends it. |
| `Crying` | baby fit | Babies only. Exactly 1,200 ticks. Mean time between fits by mood: 0.083 d at 0%, 0.166 d at 25%, 1 d at 50%, 4 d at 75%, 8 d at 100%. Pawns within 9.9 cells get a crying-baby memory (a separate one for the parents). Does not interrupt the baby's job; not ended by sleep or downing. |
| `Giggling` | baby fit | As crying but pleasant: mean 8 d at 0% mood down to 0.25 d at 100%. Hearers get a giggling-baby memory. |

Children get ordinary mood breaks once their life stage allows random breaks; there is no separate child tantrum def. Mechanoids only ever get `BerserkMechanoid`.

## Anomaly

| defName | Kind | Detail |
|---|---|---|
| `DarkVisions` | break, Minor; state | Colonists only. Sad-wander behaviour plus a rambling outburst every 1,200 to 3,600 ticks. 30,000 to 45,000 ticks; sleep ends it. |
| `InsaneRamblings` | break, Major; state | As above, outburst every 600 to 900 ticks. 40,000 to 60,000 ticks. |
| `TerrifyingHallucinations` | break, Extreme; state | Runs from every hostile or humanlike pawn it can see; outburst every 600 to 1,800 ticks. 40,000 to 60,000 ticks; sleep ends it. Also forced by ability `VoidTerror` (range 31.9). |
| `EntityKiller` | break, Major; state "entity slayer" | Colonists only, not prisoners; needs an entity on a holding platform. Executes up to 5 held entities, at least 625 ticks apart, with a 50% chance to stop after each. 8,000 to 12,000 ticks. Aggro, so arrest is 100%. |
| `EntityLiberator` | break, Extreme; state | Colonists only; needs a releasable held entity. Releases one, then recovers. 40,000 to 60,000 ticks otherwise. Also starts by itself for void-fascinated pawns at a mean of once per 60 days. Arrest is by stat chance. |
| `HumanityBreak` | break, Major (see precept rule above); state | Adds hediff `Inhumanized` for good. The pawn stays in its room and rambles every 1,200 to 6,000 ticks. Lasts 10,000 to 20,000 awake ticks; not ended by downing or exhaustion. Can happen in a caravan or while downed. |
| `BerserkShort` | break (weight 0, never from mood); state | Berserk for 10,000 to 15,000 ticks. Given to humanlikes whose `BloodRage` reaches full severity under blood rain. |
| `ManhunterBloodRain` | state | Animals under blood rain. 15,000 to 30,000 ticks; not ended by sleep, downing or exhaustion. Behaves as `Manhunter`. |
| `CubeSculpting` | break (weight 0); state, letter "cube obsession" | Golden cube victims. The pawn builds one cube sculpture on open ground and recovers when it is finished. 20,000 to 35,000 ticks otherwise; sleep does not end it. The trigger schedule is (unverified). |

- Outbursts in the three rambling states give every pawn within 9.9 cells a `HeardInhumanRambling` memory (1 day, stacks to 20, up to 4 from the same speaker).
- Hediff `CubeRage` at full severity forces `Berserk` (mean 0.04 days) with its own letter; destroying the golden cube turns every pawn with cube interest berserk at once.
- Blood rain raises `BloodRage` while a pawn is exposed and lowers it under a roof; Wimp and Kind traits halve the rise, and low psychic sensitivity slows it.

## Odyssey

| defName | Kind | Detail |
|---|---|---|
| `Terror` | state, letter "fleeing in terror" | From ability `TerrorRoar` (radius 23.9, cooldown 7,500 ticks). The pawn runs 50 to 75 cells from the caster. 240 to 600 ticks. Which creature has the ability is (unverified). |

`CocoonDisturbed` also applies to an Odyssey cocoon building. `GiveUpExit` cannot occur off the planet surface (for example in orbit).

## Inspirations

All Core. They arrive as a letter and show as `inspiration` on the pawn. A pawn with mood at or above 50% gets a random available one at a mean of once per 210 days at 50% mood, improving linearly to once per 10 days at 100%. Each lasts 8 days unless used up first.

| defName | Label | Effect | Needs | Ends when |
|---|---|---|---|---|
| `Frenzy_Work` | work frenzy | global work speed x1.8 | age 10+, able to work | 8 days |
| `Frenzy_Go` | go frenzy | move speed x1.4 | Moving, not downed | 8 days |
| `Frenzy_Shoot` | shoot frenzy | +8 to personal shooting accuracy | age 8+, able to shoot | 8 days |
| `Inspired_Trade` | inspired trade | +18 points of trade price improvement | age 6+, Social 3 | after one completed trade |
| `Inspired_Recruitment` | inspired recruitment | the next recruit (or enslave) attempt succeeds outright | age 10+, Social 3, Warden work, Talking | on that success |
| `Inspired_Taming` | inspired taming | the next tame attempt succeeds | Animals 3, Handling work, Talking | on that attempt |
| `Inspired_Surgery` | inspired surgery | surgery success chance x2 for the next operation | age 13+, Medicine 3, Doctor work, Manipulation | whether one operation uses it up is (unverified) |
| `Inspired_Creativity` | inspired creativity | the next quality item made is of higher quality | age 13+, Construction, Artistic or Crafting 3, Manipulation | on that item; also granted by eating a psilocap (unverified which DLC item) |

Play: give an inspired recruiter the hardest prisoner, an inspired tamer the most valuable wild animal, an inspired creator the most expensive item bill, and send an inspired trader to do the next large trade.

## Reading RimMCP output

- `mentalState` holds the defName from this file. `breakRisk` (watch field) is none, minor, major or extreme and maps to the three thresholds above.
- `advance_time` stops on "mentalBreak" when a tracked pawn's state goes from none to any state. That includes states that are not mood breaks, such as `SocialFighting` or `WanderConfused`.
- Letters for states: most use the state's letter label followed by the pawn's name. Drug binges send a ThreatSmall letter; `Catatonic` and `RunWild` send NegativeEvent letters; targeted states name the target in the text.
- When a state ends by itself a "situation resolved" message is usually shown.

## Left out

- Exact opinion and mood values of the fight, insult and baby memories (look them up with `get_def` on the ThoughtDef).
- Per-species revenge and tame-fail chances (on the animal's race def; `get_def` shows them).
- The internals of prison breaks and slave rebellions, which are group behaviours rather than mental states.
