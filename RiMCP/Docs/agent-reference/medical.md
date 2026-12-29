# Medical: tending, medicine, surgery, beds

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

RimMCP tools for this topic: `get_pawn` (health, queued operations, medical care), `list_surgeries` and `set_surgery` (the Operations tab: chances per surgeon, `cannotFail`, `whyNot`, `whyNotNow`), `set_pawn_assignment` (medical care, self-tend), `list_policies` / `set_policy` (default medical care per group), `order_pawn` (rescue, tend when drafted), `get_building` (a bed's stats).

Related files: downed rules, bleeding, infection, immunity and diseases are in health.md; drugs and addictions in drugs.md; ideoligion precepts in ideology.md (see the index).

## Tending

### Who gets tended, and where

- A humanlike patient must be lying in a bed before a doctor will tend it through normal work. An animal only needs to be lying down. A pawn tending itself needs no bed.
- A drafted colonist can be ordered to tend a patient anywhere; this uses only medicine the doctor carries in inventory (or none).
- A patient in an aggressive mental state is not tended (exception: an animal or pawn with scaria).
- Pawns with medical care `NoCare` are never tended by doctors.
- A doctor reserves the patient: only one doctor tends a patient at a time.
- One unit of medicine is used per tend action. A tend action treats the most urgent condition first; a few conditions are defined to be treated together in one action, and several wounds may be covered by one action (unverified for the exact count), so a badly hurt pawn needs several tends.

### Tend quality

    base   = doctor's Medical Tend Quality stat x medicine potency
    base  += bed's tend quality offset (hospital bed +0.10, each linked vitals monitor +0.07)
    base  *= 0.7 when the doctor is tending itself
    base   = clamp(base, 0, medicine's maximum quality)
    final  = clamp(base + random(-0.25 .. +0.25), 0, medicine's maximum quality)

- With no doctor at all (a quest or scripted tend) the stat counts as 0.75.
- With no medicine: potency 0.30, maximum quality 0.70.
- Medical Tend Quality stat: (0.20 + 0.10 per Medicine level) x capacity factors, then a diminishing-returns curve (1.0 stays 1.0, 2.0 becomes 1.5, 4.0 becomes 2.0). Capacity factors: Sight (weight 0.7, counts up to 140%) and Manipulation (weight 1.0, counts up to 140%). So a level 8 doctor is at 1.0, level 20 at 2.2 before the curve (about 1.55 after it).
- The random +/-0.25 is rolled separately for each tended condition, so two wounds in one tend can differ.
- Room cleanliness does not change tend quality. It changes the chance of a wound becoming infected (see health.md).

What quality changes: how fast the tended condition improves or how much it is slowed while the tend lasts, the infection chance of a wound, and the scar chance (unverified for scar chance). Any tend, at any quality, stops a wound's bleeding.

### Medicine

| Item (defName) | Potency | Max tend quality | Notes |
| --- | --- | --- | --- |
| none | 0.30 | 0.70 | Allowed at care level `NoMeds` and above |
| Herbal medicine (`MedicineHerbal`) | 0.60 | 0.70 | Rots after 150 days unrefrigerated; deterioration 6 |
| Medicine (`MedicineIndustrial`) | 1.00 | 1.00 | Deterioration 2 |
| Glitterworld medicine (`MedicineUltratech`) | 1.60 | 1.30 | Deterioration 2 |

### Medical care levels

`get_pawn` and `set_pawn_assignment` use these names.

| Level | Tended? | Medicine a doctor may use |
| --- | --- | --- |
| `NoCare` | No | none; the pawn also may not use a medical bed |
| `NoMeds` | Yes | none |
| `HerbalOrWorse` | Yes | potency up to herbal (0.60) |
| `NormalOrWorse` | Yes | potency up to industrial (1.00) |
| `Best` | Yes | any |

Defaults for a new game (changeable with `set_policy`): colonists `Best`; prisoners, slaves, tamed animals, friendly, neutral and hostile faction pawns, factionless pawns and wildlife `HerbalOrWorse`; Anomaly entities and ghouls `NoMeds`.

How a doctor picks medicine for a tend: the highest-potency medicine the patient's care level allows, among medicine that is not forbidden, is reachable and can be reserved. Medicine in the doctor's inventory is used when it is at least as potent as the best on the map. If there is none anywhere, a colonist doctor will take medicine from a colony pack animal's inventory. If nothing allowed is found the doctor tends without medicine. To keep glitterworld medicine for surgery, set the patient's care to `NormalOrWorse` or forbid the stack.

### Self-tend

- Off by default per pawn; turn on with `set_pawn_assignment`. The pawn must have Doctor work enabled.
- Quality is multiplied by 0.7.
- A downed pawn cannot tend itself.

## Surgery

### Requirements before anyone starts

- The patient must be lying in a bed (any bed or sleeping spot, not necessarily medical). Until then the game reports the patient as not ready for surgery. A colonist with a queued operation goes to bed by itself when a doctor is available (Patient work); a prisoner or downed pawn is carried.
- A pawn cannot operate on itself.
- The surgeon needs Doctor work enabled, Manipulation capacity, and every skill minimum of the recipe.
- All ingredients must be reachable, unforbidden and allowed by the patient's medical care level. If medicine exists but the care level forbids it, the game's reason is that no medicine matches the care category: raise the patient's care level.
- A failed ingredient search is not retried for 500-600 ticks, so a bill does not start the instant its ingredients arrive.
- An operation that counts as harmful to a guest of another faction is refused by surgeons of that same faction.
- Making a pawn a prisoner (or changing guest status) clears its queued operations.

Skill minimums (Medicine unless noted): install or remove an implant or artificial part 5; install a wooden or peg part 3; install a simple prosthetic 4; install a natural heart 8; excise carcinoma 10; Anomaly: bliss lobotomy 4, ghoul infusion 4, surgical inspection 3. Anesthetize, euthanize, amputate / remove organ and administering a drug have no minimum.

### Medicine in surgery

- Most operations need 1 medicine (amputation, euthanasia, anesthetize, implant removal) or 2 (installing a part or implant), plus the part itself.
- The surgeon takes the most potent medicine the patient's care level allows, nearest first among equals. Herbal medicine is accepted.
- For an operation that anesthetizes, one unit is consumed the moment work starts (with the anesthetic), so an interrupted operation loses one medicine. The other ingredients are used up when the operation completes (unverified).

### Success chance

    chance = surgeon's Surgery Success Chance stat
           x bed's Surgery Success Chance Factor (includes room cleanliness, light, outdoors, bed quality)
           x medicine factor
           x recipe factor
           x 2 if the surgeon has the surgery inspiration (the inspiration is then used up)
    chance = clamp(chance, 0, 0.98)

The 98% cap applies to every operation that can fail. `list_surgeries` reports the same factors per surgeon.

Surgeon stat by Medicine level (before capacities):

| Level | 0 | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10 | 11 | 12 | 13 | 14 | 15 | 16 | 17 | 18 | 19 | 20 |
| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |
| Stat | 0.10 | 0.20 | 0.30 | 0.40 | 0.50 | 0.60 | 0.70 | 0.75 | 0.80 | 0.85 | 0.90 | 0.92 | 0.94 | 0.96 | 0.98 | 1.00 | 1.02 | 1.04 | 1.06 | 1.08 | 1.10 |

It is multiplied by Manipulation (weight 1.0, no upper limit, so bionic arms help) and Sight (weight 0.4, only counts as a penalty; better-than-normal sight gives nothing).

Medicine factor: by the average potency of the medicine consumed: potency 0 gives 0.7, potency 1.0 gives 1.0, potency 2.0 gives 1.3, linear in between. Herbal (0.6) gives 0.88, glitterworld (1.6) gives 1.18.

Bed factor (the bed's Surgery Success Chance Factor):

| Where | Base |
| --- | --- |
| Sleeping spot, animal sleeping spot | 0.70 |
| Bed, double bed, royal bed, bedroll, animal bed, deathrest casket (Biotech) | 1.00 |
| Hospital bed | 1.10 |
| Each vitals monitor linked to the bed | +0.05 |
| Ancient bed (Odyssey ruins) | 0.62 |

The base is then multiplied by:

- Room cleanliness: -5 gives 0.60, 0 gives 1.00, +1 gives 1.10, +5 gives 1.15 (linear between). A bed with no room counts as 0.60.
- Light: fully dark 0.75, rising to 1.00 at 50% light or more.
- Outdoors 0.85, indoors 1.00.
- Bed quality: awful 0.90, poor 0.95, normal 1.00, good 1.05, excellent 1.10, masterwork 1.15, legendary 1.30.

Recipe factor (default 1.0): amputate / remove organ / harvest 1.2; anesthetize 2; terminate pregnancy 2 (Biotech); extract ovum and implant embryo 5 (Biotech); surgical inspection 1.5 (Anomaly); euthanize 5 (display only, see below).

### Operations that cannot fail

`list_surgeries` marks these with `cannotFail`.

| Operation | Why |
| --- | --- |
| Administer any drug (`Administer_<drug defName>`) | No outcome roll exists for it. Needs only the drug, no medicine, no anesthetic. |
| Administer healer mech serum (`AdministerMechSerumHealer`) | No outcome roll |
| Euthanize | No outcome roll; always kills |
| Anesthetize | No outcome roll; the anesthetic is applied when work starts |
| Blood transfusion, extract hemogen pack (Biotech) | No outcome roll |
| Implant xenogerm (Biotech) | Never fails; quality sets the coma length instead (see below) |
| Remove porcupine quill (Odyssey) | No outcome roll |
| Ghoul infusion, and installing ghoul plating, ghoul barbs, adrenal / corrosive / metalblood heart, revenant vertebrae (Anomaly); blood warmer (Odyssey with Anomaly) | No outcome roll |

A drug administered this way cannot fail, but a doctor may be forbidden to do it by ideoligion: with the drug-use precept set to prohibited no believer will administer any drug; with medical-only they refuse recreational drugs; with medical-or-social they refuse hard drugs. Believers with a chemical interest or fascination trait ignore the block. `list_surgeries` shows this per surgeon under `whyNot`. The same precept does not block ordinary surgery. Details are in ideology.md.

A patient who is a teetotaler gets a mood penalty from being given a recreational drug; a body purist gets one from being given luciferium.

### Failure outcomes

When the success roll fails, the outcomes are tried in this order:

| Outcome | Chance | Effect |
| --- | --- | --- |
| Death | the recipe's death chance | Patient dies. 25% for: install natural heart, install simple prosthetic heart, excise carcinoma. 10% for bliss lobotomy (Anomaly). 2% for terminate pregnancy (Biotech). 0% for everything else. Never happens to a pawn with the deathless gene (Biotech). |
| Catastrophic | 45% of what remains | 65 damage spread over the operated part, its parent and its children |
| Ridiculous | 5% of what remains | 65 damage spread over the whole body |
| Sterilized (Biotech) | 3% for IUD implant/removal, 5% for vasectomy and its reversal | 10 damage and permanent sterility |
| Minor | everything left (about 52% of failures for an ordinary recipe) | 20 damage near the operated part |

- Surgical inspection (Anomaly) can only fail in the minor way.
- Failure damage ignores armour, avoids destroying vital parts outright and will not take the brain below half health, but a weak patient can still die of it.
- The part or implant being installed is consumed on failure (unverified).
- The patient, if it survives, gets a botched-surgery mood memory against the surgeon. Every failure raises a negative letter naming surgeon and patient.

### Anesthesia

- Most operations anesthetize the patient when work starts. Exceptions (no anesthetic): administering a drug, extract hemogen pack, blood transfusion, ghoul infusion, remove porcupine quill.
- The `Anesthetic` condition starts at severity 1.0 and falls 0.8 per day. Unconscious (consciousness capped at 1%) until severity drops below 0.8, about 15,000 ticks (6 hours). Then groggy (consciousness capped at 70%, moving and manipulation -20%, frequent vomiting, a small chance of confused wandering) until severity drops below 0.6, about 30,000 ticks (12 hours) after the operation. Then a mild after-effect (consciousness capped at 90%) until the condition expires 45,000-120,000 ticks after it was given.
- Mechanoids and other non-flesh pawns are not anesthetized.
- The `Anesthetize` operation exists to knock a pawn out on purpose (for example to stop a mental break); it costs 1 medicine.

### Removing parts and harvesting

- Removing a healthy natural part that can be reused drops it as an item (harvest). Removing a damaged part is an amputation and drops nothing. Removing an installed artificial part returns the part.
- Harvesting from a living colonist or prisoner: the patient gets -30 mood for 8 days; other colonists -5 for 8 days (stacks up to 5); a bloodlust pawn gets +4 instead. If the harvest kills the patient, colonists get the organ-murder memory (-6) instead.
- Harvesting from a guest or prisoner whose home faction is not yours costs 70 goodwill with that faction. Installing a part on such a pawn only counts as harm when it replaces a healthy natural part with something not better than natural.
- Ideoligion precepts on organ use can make this acceptable or worse; see ideology.md.

### Euthanasia

- Costs 1 medicine, 500 work, cannot fail.
- On a pawn of another faction it costs 100 goodwill with that faction.
- Colonists get the euthanized memory (-3 for 6 days) for a humanlike; a guilty prisoner gives only -2.
- For animals the same operation is the humane way to kill a sick animal; slaughter is separate (Handling work).

### Artificial parts

Efficiency of the part itself (100% is a healthy natural part):

| Part | Efficiency |
| --- | --- |
| Peg leg, wooden hand | 60% |
| Wooden foot, denture | 80% |
| Simple prosthetic arm | 50% |
| Simple prosthetic leg | 85% |
| Simple prosthetic heart | 80% |
| Cochlear implant | 65% |
| Power claw | 100% (adds a melee attack) |
| Bionic eye, arm, leg, heart, stomach, ear, jaw | 125% |
| Bionic tongue | 100% |
| Archotech eye, arm, leg | 150% |
| Detoxifier lung, detoxifier kidney (Biotech) | 110% |

Installing a part on a limb replaces everything below it (a bionic arm replaces hand and fingers). Body-purist pawns and some ideoligions dislike artificial parts; transhumanists like them.

## Beds, rooms and rest

| Bed | Rest effectiveness | Immunity gain factor | Tend offset | Surgery factor |
| --- | --- | --- | --- | --- |
| Sleeping spot | 0.8 (default) | none | 0 | 0.70 |
| Bedroll | 0.95 | 1.05 | 0 | 1.00 (unverified, inherited value) |
| Bed, double bed | 1.00 | 1.07 | 0 | 1.00 |
| Royal bed | 1.05 | 1.07 | 0 | 1.00 |
| Hospital bed | 1.00 | 1.11 | +0.10 | 1.10 |
| Animal sleeping box | 0.93 | 1.05 | 0 | 1.00 |
| Animal bed | 1.00 | 1.07 | 0 | 1.00 |
| Vitals monitor (per linked bed) | | +0.02 | +0.07 | +0.05 |

- Bed quality scales rest effectiveness (awful 0.86 up to legendary 1.6) and the surgery factor (see above).
- A vitals monitor links to one bed at a time and must be adjacent to it and powered (adjacency and power: unverified detail; the one-bed limit is verified).
- Hospital beds are medical by default. Any bed can be toggled medical with `set_building_toggle`.

Medical bed rules:

- A medical bed has no owner. It is used only by a pawn that currently needs medical rest: downed, has something to tend, has an operation queued with a doctor available, has a tended injury still healing, or has a disease it is not yet immune to. A healthy pawn will not sleep in one.
- A bed is for colonists, for prisoners or for slaves, never a mix. A prisoner medical bed must be inside a prison cell; marking a bed for prisoners turns its whole room into a cell.
- A pawn with care level `NoCare` will not use a medical bed.
- Guests of other factions that you rescue use colonist medical beds.
- Animals use animal beds or sleeping spots; mark one medical for sick animals. A humanlike bed is never used by an animal.
- A forbidden bed is not used by a colonist walking to it, but a downed colonist can still be carried there (unverified for the carried case).

When a patient gets up: a pawn stays in bed for medical rest while any of the conditions above holds. Bed rest for healing (the `PatientBedRest` work type) can be turned down or off per pawn in the work tab if a lightly wounded colonist should keep working; emergency treatment (the `Patient` work type) should stay at priority 1.

Feeding patients: a pawn lying in a bed that needs medical rest and cannot or should not get up is fed by doctors (Doctor work: feed humanlike patients, priority below tending). Prisoners in the same state are fed by wardens. A hungry patient nobody feeds will starve in bed, so keep at least one colonist with Doctor work enabled.

## Rescue and capture

- Rescue: carries a downed colonist, guest or friendly pawn to a free colonist medical bed. Needs a bed the pawn may use; with none, the order is unavailable.
- Capture: carries a downed pawn to a free prisoner bed and makes it a prisoner. Capturing a member of a non-hostile faction makes that faction hostile. See prisoners.md.
- A rescued pawn with no faction (or from a faction whose members may join) decides when it can first stand up again: 50% chance to join the colony, 100% if the outdoor temperature is outside its safe range or toxic fallout (or Biotech's noxious haze) is active; otherwise it leaves. A letter announces a join; a message announces a refusal.
- Tending a guest of another faction is counted; each tend (up to 10) adds 1 goodwill when that guest leaves the map, plus 12 if it leaves healthy and not in a mental state.

## Animals

- Same tend formula. Default care for tamed animals is `HerbalOrWorse`.
- Installing parts and implants is for humans only (those recipes are limited to humans and, with Anomaly, creepjoiners). Drugs can be administered to any flesh animal. Which of the other basic operations each animal offers is best read from `list_surgeries` (the usual set is anesthetize, euthanize, amputate; unverified per species).
- Tending an animal gives a 0.4% chance of bonding; a doctor who bonds with a wild or other-faction animal this way tames it.
- Sick animals in a colony bed are fed by handlers (Handling work).

## DLC operations in one line each

Biotech:

- Extract hemogen pack: cannot fail; gives the patient blood loss at 45% severity and one hemogen pack. Not available while blood loss is already 45% or more. On another faction's member it costs 1 goodwill. A prisoner set to hemogen farm has this queued automatically about every 15,000 ticks when safe.
- Blood transfusion: cannot fail; each hemogen pack removes 35% blood loss severity. Only offered to a pawn that has blood loss.
- Implant xenogerm: always succeeds; the patient then lies in a xenogermination coma for 1 day at full quality up to 3 days at zero quality. Quality uses the surgeon stat, bed, medicine and inspiration as above, falls with xenogerm complexity (x0.6 at complexity 20) and patient age (x0.5 at age 60, full at 20 or younger). Counts as harmful to other factions' members.
- Tubal ligation, vasectomy, reverse vasectomy, implant / remove IUD: ordinary surgery with the extra sterilized failure above.
- Extract ovum, implant embryo: recipe factor 5, so close to the cap with any competent doctor.
- Terminate pregnancy: recipe factor 2, 2% death chance on failure.
- Growth vats, gene extractors and subcore scanners are buildings a pawn enters, not operations.

Royalty:

- Psylink neuroformers and other one-use items are used by the pawn directly, not queued as surgery (unverified).
- Imperial implants install like other implants (Medicine 5, 2 medicine).

Anomaly:

- Ghoul infusion: cannot fail, Medicine 4, adults only, not on a pawn that is already a mutant; turns the patient into a ghoul permanently. On another faction's member it costs 50 goodwill.
- Bliss lobotomy: Medicine 4, 10% death chance on failure; makes prison breaks and slave rebellions 10 times rarer for that pawn.
- Surgical inspection: Medicine 3, recipe factor 1.5, only minor failures; reveals hidden conditions such as a metalhorror infection.
- A surgeon who is secretly infected by a metalhorror has a 50% chance to infect the patient during any completed operation on a flesh pawn.

Odyssey:

- Remove porcupine quill: cannot fail, no anesthetic.

## Left out

- Per-disease treatment numbers, infection chance, immunity race and blood loss timing: see health.md.
- The full list of implants and their stat offsets: use `search_defs` for the implant and `get_def` on its hediff.
- Mechanoid repair and mech operations (Biotech): see work-and-bills.md for mech repair work; mech "operations" use the Crafting work type, not Doctor.
