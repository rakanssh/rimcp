# Prisoners, guests and slaves

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

RimMCP tools for this topic: `get_pawn` (a prisoner's block gives `mode`, `resistance`, `will`, `recruitable`, `talksToday`, `nextTalk`, `resistanceReducedPerTalk`, `talksNeeded`, the `wardens` who may talk and `whyNotNow`), `set_pawn_assignment` (prisonerInteraction or slaveInteraction mode, medical care), `order_pawn` (arrest, capture, rescue), `assign_owner` and `set_building_toggle` (prisoner beds), `list_pawns`.

Related files: mental breaks of prisoners are in mental-states.md; ideoligion precepts on slavery, execution and conversion in ideology.md; name colours in ui-cues.md.

## Taking prisoners

### Capture (downed pawn)

- A downed humanlike can be carried to a free prisoner bed, which makes it a prisoner. A prisoner bed must exist, be reachable and be inside a room.
- Capturing a member of any other faction notifies that faction: if it was not already hostile, goodwill drops straight to the hostile threshold. Capturing raiders of a hostile faction costs nothing further.
- On becoming a prisoner the pawn drops everything it carries (the items are forbidden), loses its draft state and has its queued operations cleared.

### Arrest (standing pawn)

A colonist can try to arrest a humanlike that is not hostile to the colony: your own colonists (including ones in a non-aggressive mental break), guests, visitors, traders, wanderers.

Cannot be arrested: non-humanlikes, babies, anyone hostile to the colony, a pawn in an aggressive mental state that is hostile to the arrester, a prisoner already inside its cell, a pawn under a revenant's hypnosis (Anomaly), subhuman mutants (Anomaly).

Chance the target submits:

    chance = arrester's Arrest Success Chance stat x target kind's factor (1.0 for almost every kind)

- The stat is (0.60 + 0.075 per Social level) scaled by Manipulation, limited to the range 60%-100%. Social 6 or more reaches 100% with healthy hands. An arrester incapable of social work counts as 40%.
- Always submits: a downed pawn, a pawn incapable of violence, a guilty colonist, a pawn whose genes rule out aggressive mental breaks (Biotech).
- On refusal: a message of the small-threat type appears, the arrest job ends, and the target goes berserk if it has no faction or is not hostile to the arrester. Arresting a visitor from another faction turns that faction hostile whether or not the arrest succeeds.
- An arrested colonist stays a member of the colony's faction while held; releasing it returns it to duty (unverified for the exact release path).

### Prison cells and beds

- Marking a bed "for prisoners" turns the entire room into a prison cell. Every other bed in that room becomes a prisoner bed too; a colonist's bed cannot share the room.
- A prisoner bed that is not inside an enclosed room does not work as a prisoner bed.
- Prisoners only use prisoner beds, colonists only colonist beds, slaves only slave beds.
- Wardens bring prisoners that are out of their cell back to a bed, feed prisoners who cannot feed themselves, and deliver food to a cell that has none.
- Doors: a prisoner cannot open colony doors, so a cell needs only an ordinary door (unverified in code; standard behaviour). Each door that leads out of the cell makes prison breaks more frequent (see below).

## Interaction modes

Set with `set_pawn_assignment`. `get_pawn` shows the mode's defName.

| defName | DLC | What wardens do |
| --- | --- | --- |
| `MaintainOnly` | Core | Feed and house only. No talks. |
| `AttemptRecruit` | Core | Talk to lower resistance; once resistance is 0 the next talk recruits. Hidden for a prisoner that cannot be recruited. Not offered for a wild man. |
| `ReduceResistance` | Core | Talk to lower resistance and stop at 0, without recruiting. |
| `Release` | Core | Escort the prisoner out of the cell; it then walks off the map. |
| `Execution` | Core | A warden kills the prisoner by cutting. Works on a sleeping prisoner. |
| `Enslave` | Ideology | Talk to lower will; at will 0 the next talk enslaves. Not offered for a wild man. |
| `ReduceWill` | Ideology | Lower will and stop at 0. |
| `Convert` | Ideology | Wardens of the chosen ideoligion talk to lower the prisoner's certainty. Not available in classic (no-ideoligion) mode. |
| `Bloodfeed` | Biotech | Lets the colony's bloodfeeders feed on the prisoner. Shown only when the colony has a bloodfeeder; not for hemogenic prisoners. Can be combined with another mode. Works on a sleeping prisoner. |
| `HemogenFarm` | Biotech | Queues a hemogen pack extraction automatically whenever it is safe (checked every 15,000 ticks). Not for hemogenic prisoners. Can be combined with another mode. |
| `Study` | Anomaly | Researchers study the prisoner. Only shown for a prisoner that can be studied. |
| `Interrogate` | Anomaly | Shown only after the grey-flesh event chain has begun; wardens question the prisoner about hidden metalhorrors. |

Slaves have their own modes (Ideology): `NoInteraction`, `Suppress` (default), `Imprison` (make the slave a prisoner again), `Emancipate` (free the slave; a mood bonus of +15 for the freed pawn), `Execute`.

## Warden talks

- A prisoner can be talked to at most 2 times per day, and not within 10,000 ticks (4 hours) of the previous talk being assigned. The daily count resets at the prisoner's local midnight. This is why a warden "does nothing" for hours: `get_pawn` reports `talksToday`, `nextTalk` and `whyNotNow`.
- Recruit, reduce-resistance and convert talks all check this same limit and count toward it. Enslave talks are assumed to as well (unverified).
- The prisoner must be awake, not in a mental state, and either able to stand or lying in a bed. The warden must be able to talk, reach the prisoner and reserve it.
- Wardens never visit a prisoner that is in an aggressive mental state, is escaping, has been released, is forbidden, or is not "secure".
- Chat is the lowest-priority warden job (60). Execution, release, taking to bed, feeding, converting and delivering food all come first.
- Warden work is not available to slaves, and children under 10 cannot do it (Biotech).

### Resistance (recruiting)

Each talk while resistance is above 0:

    resistance falls by: warden's Negotiation Ability x mood factor x opinion factor

- Negotiation Ability: (0.40 + 0.075 per Social level) scaled by Talking and Hearing, minimum 0.4. Social 8 gives 1.0; Social 20 gives 1.9.
- Mood factor, from the prisoner's current mood: 0% mood gives 0.2, 50% gives 1.0, 100% gives 1.5 (linear between).
- Opinion factor, from the prisoner's opinion of the warden: -100 gives 0.5, 0 gives 1.0, +100 gives 1.5.
- The floating text flags low mood (below 40%) and low opinion (below 0).
- When resistance reaches 0 a positive message says the prisoner's resistance is broken.

At resistance 0 in `AttemptRecruit` mode, the next talk recruits with certainty. There is no percentage roll in 1.7. A warden with the recruitment inspiration recruits on the next talk regardless of remaining resistance, provided the mode is `AttemptRecruit`.

`talksNeeded` in `get_pawn` is resistance divided by the best warden's reduction per talk; at 2 talks per day, days needed is about half of it.

Starting resistance is rolled from the pawn kind's range when the pawn becomes a prisoner (and re-rolled if it is imprisoned again), plus an offset for a royal title (Royalty). Typical ranges:

| Kind | Resistance | Will (Ideology) |
| --- | --- | --- |
| Man in black, space refugee (clothed), ancient soldier | 0-3 | 0 |
| Tribal warrior, drifter, pirate, villager, town councilman, imperial laborer | 5-17 | 0-5 |
| Colonist kind, tribesperson, refugees, most town and outlander kinds | 8-24 | 0-4 |
| Tribal archers and heavies, scavengers, mercenaries, imperial troopers and elites | 13-30 | 1-7 |
| Wild man | 28-44 | 2-4 |
| Tribal chief, imperial nobles and royals | 25-58 | 5-19 |

Read the actual number from `get_pawn`; use `get_def` on the pawn kind for its exact range.

### Unwaveringly loyal prisoners

- With the storyteller's unwavering-prisoners setting on (unverified which difficulty presets enable it; `get_game_settings` shows it), each generated pawn has a chance to be non-recruitable. The chance follows the storyteller's population intent (positive means it wants the colony to grow): 40% at intent -1, 25% at 0, 13% at 1, 10% at 2, 5% at 8.
- `get_pawn` reports `recruitable: false`. Such a prisoner cannot be recruited by talking; it can still be enslaved, converted, released, ransomed, sold or used otherwise.
- Always recruitable: anyone who has ever been a colonist, wild men, and slaves offered by a trade caravan.

### Will (enslaving, Ideology)

- Each talk lowers will by the warden's Negotiation Ability. Mood and opinion do not matter for will.
- At will 0 in `Enslave` mode the next talk enslaves. The recruitment inspiration also enslaves at once.
- A pawn that has been a slave before always starts at will 2.5 when imprisoned again.
- An ideoligion can forbid its believers from enslaving; such a warden will not do it.

### Conversion (Ideology)

- Each convert talk lowers the prisoner's certainty by:

      0.06 x warden's Conversion Power x prisoner's Certainty Loss Factor x meme-versus-trait factor x relic factor x difficulty factor x the factor of the prisoner's own ideoligion role, if it has one

- At certainty 0 the prisoner adopts the warden's ideoligion and restarts at 50% certainty.
- Only wardens who follow the ideoligion chosen for the conversion do these talks; with no such warden nothing happens.
- Converting first is often the cheapest way to raise a prisoner's later mood as a colonist; it is independent of resistance.
- Babies cannot be converted.

## Prison breaks

Each awake, non-downed prisoner standing in a prison cell is checked every 2,500 ticks. Its mean time between break attempts:

    MTB days = kind's base (60 for almost every kind)
               / Moving capacity (clamped 1%-100%)
               x gene factor (Biotech; some genes prevent breaks entirely)
               / number of doors leading out of the cell
               x 1.1 if every such door is a security door (Anomaly)
               x 10 if the prisoner has a bliss lobotomy (Anomaly)
               x recent-break factor: 20 right after a break, 1.5 after 5 days, 1.0 after 10 days

- One healthy prisoner behind one door: one attempt per 60 days on average. Ten such prisoners: one somewhere every 6 days. Two exits halve the time. A prisoner with crippled movement almost never starts one.
- No breaks happen in vacuum (Odyssey space maps) or on pocket maps that forbid escape.
- When one starts: the initiator's cell joins, and every other prison cell within 20 cells joins with 50% chance each. Half of the time the initiator acts as a sapper who can dig through walls.
- A big-threat letter lists the escapees. They gather, then jog for the map edge; if they cannot reach an edge they dig out. They take combat drugs if they have any, pick fights only to defend each other, and scatter to leave individually once one of them is harmed or lost.
- Ending it: down each escapee and capture it again, or arrest it (the arrest roll applies). An escapee that reaches the edge is gone. Recaptured prisoners keep their resistance value (unverified).
- Prisoners are not "secure" during a break, so wardens ignore them.

## Keeping prisoners

- Mood works as for colonists (room impressiveness of the cell, food quality, pain, cold, darkness). Higher mood speeds recruiting through the mood factor. Prisoners also have mental breaks; see mental-states.md.
- A prisoner eats from its cell if food is there; otherwise a warden delivers it (job priority 70) or hand-feeds a prisoner who cannot get up (80). With Warden work disabled everywhere, prisoners starve.
- Default medical care for prisoners is `HerbalOrWorse`.
- Prisoners count toward colony wealth and raid size less than colonists (unverified).
- Recreation: prisoners have no recreation need (unverified).

## Releasing, selling, executing

| Action | Effect |
| --- | --- |
| Release | When the prisoner leaves the map: +12 goodwill with its faction if it is not bleeding and not in a mental state, +40 more if it is the faction leader, +1 per time the colony tended it (up to 10). Colonists get a "prisoner released" mood memory of +2 for 6 days. |
| Release while bleeding | Only the per-tend points count; no healthy-release bonus. |
| Sell to a slaver or trader | Silver, and each colonist gets "prisoner sold" -3 for 4 days (stacks up to 5). Ideoligions that accept slavery remove or invert this (Ideology). |
| Execute | Colonists who learn of it get -5 for 6 days ("someone was executed"); only -2 if the prisoner was guilty ("justified execution"). Bloodlust and psychopath pawns are unaffected or pleased (unverified for the exact values). Ideoligion precepts on execution can forbid a warden from doing it or change the mood (Ideology). |
| Prisoner dies innocent in custody | -5 for 6 days ("innocent prisoner died"). |
| Harvest an organ | -5 for 8 days for colonists, -30 for the prisoner, and -70 goodwill with its faction. See medical.md. |
| Ransom | A ransom letter can offer silver for a prisoner; accepting removes the prisoner as a release (unverified detail). |

Execution by warden cuts the prisoner's throat; it leaves a corpse and blood but cannot fail. Euthanasia by a doctor is the gentler variant (-3 mood, costs medicine, -100 goodwill on another faction's member; see medical.md).

## Guests versus prisoners

- A guest belongs to another faction and is only hosted: rescued allies, quest lodgers, visitors. Guests cannot be given interaction modes; they leave when healthy or when their quest ends.
- Tending and rescuing guests earns goodwill when they leave (see Release above). Harming or arresting them angers their faction.
- Quest lodgers have extra rules: several operations are unavailable on them, and arresting one usually fails the quest.

## Slaves (Ideology)

- A slave is a member of the colony that works but can rebel. It is controlled like a colonist but cannot be assigned: Warden, Hunting, Art, Research, and Dark Study (Anomaly). Fishing (Odyssey) is allowed.
- Global work speed of a slave is multiplied by 0.85.
- Slaves need slave beds, do not need recreation (unverified), and have lower expectations (unverified).

### Suppression

- Suppression is a need from 0% to 100%. It falls per day by: 20% while above 30%, 10% between 15% and 30%, 5% below 15%. Slave collars and body straps slow the fall; terror from nearby terror sources (skull spikes, gibbet cages and similar) slows it too. Age matters with Biotech.
- A warden in `Suppress` mode suppresses a slave at most once per 60,000 ticks (1 day), only while suppression is below 70%, and only if the slave is awake and not downed. Each session raises suppression by the warden's Suppression Power times a factor that is 2.0 at 0% suppression, 1.0 at 50%, 0.5 at 100%.
- Hitting a slave in melee also raises suppression (2% x 0.2 x damage dealt, with the same factor).
- The alert `Alert_SlavesUnsuppressed` appears when a slave's suppression is low.

### Rebellion

Each awake, non-downed slave not in a mental state is checked every 2,500 ticks. Mean time between rebellions for one slave:

    MTB days = 45
               / moving factor (1.0 at full Moving, 0.5 at 50%, near 0 when immobile)
               / suppression factor (5 at 0%, 1.5 at 33%, 1.0 at 50%, 0.25 at 100%)
               / slave-count factor (1.0 with 1 slave, 0.75 with 2, 0.5 with 5, 0.3 with 10, 0.2 with 20)
               / mood factor (1.5 at 0% mood, 1.0 at 50%, 0.8 at 100%)
               / 1.7 if the slave's room touches the map edge
               / 4 if the slave carries a usable weapon or one lies in the same room
               / 20 if no colonist is present on the map
               x 10 if the slave has a bliss lobotomy (Anomaly)

- Fully suppressed (100%), one slave, no weapons nearby: about 180 days. At 0% suppression: 9 days. Leaving slaves alone on a map with no colonists makes a rebellion almost immediate.
- A rebellion can be one slave, the slaves near the initiator (within 35 cells), or all slaves on the map. Half of rebellions are aggressive (the slaves attack) and half are escapes; half include a sapper.
- No rebellions happen in vacuum or on pocket maps that forbid escape.
- Ending it: down the rebels and capture or re-enslave them. Slaves that leave the map are lost.

## Left out

- Exact resistance and will ranges for every pawn kind (over 100 kinds): use `get_def` on the kind.
- Royalty's prisoner-related quest rules and bestowing ceremonies: see royalty.md.
- Anomaly's entity holding platforms and containment: see anomaly.md. Human prisoners and contained entities are different systems.
- Ideoligion precept lists for slavery, execution, organ use and conversion: see ideology.md.
