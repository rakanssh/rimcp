# Biotech: genes, hemogen, children, mechanitors and pollution

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Everything in this file is Biotech DLC. Tools: `get_pawn` (genes, needs, hediffs), `create_xenogerm`, `list_surgeries` / `set_surgery`, `choose_growth_moment`, `list_mech_groups` / `set_mech_group`, `get_def` and `search_defs` for any gene, hediff or mech not listed.

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

## 1. Xenotypes

"Inherited" means the genes are germline (endogenes) and pass to children. The others are xenogenes carried by an implanted xenogerm and do not pass on.

| Xenotype (defName) | Inherited | What it means for play |
|---|---|---|
| `Baseliner` | - | No genes. |
| `Dirtmole` | yes | Excellent miner, strong melee, fast healing, sees in the dark. Nearsighted, slow, hurt by sunlight (intense UV sensitivity); wants to live underground. |
| `Genie` | no | Excellent at Intellectual and Crafting, calm. Terrible Social, poor Animals and Plants, feels more pain, delicate (takes more damage). |
| `Hussar` | no | Combat specialist: excellent Shooting and Melee, very fast healing, reduced pain, keeps moving when hit, partly toxin resistant. Psychically deaf, terrible at Plants, Animals, Social and Artistic, very aggressive. **Dependent on go-juice** (see section 3). |
| `Sanguophage` | no | Needs hemogen and deathrest (sections 4 and 5). Ageless, cannot die of ordinary causes (deathless), immune to disease and toxins, very fast healing, strong melee, low sleep. Weak to fire and afraid of it, mild UV sensitivity. Carries archite genes. |
| `Neanderthal` | yes | Tough, strong melee, strong immunity, reduced pain. Slow, slow learner, poor Intellectual, Social and Shooting, aggressive. |
| `Pigskin` | yes | Reduced pain, strong immunity, strong stomach (eats poor food safely), efficient digestion. Nearsighted, poor Cooking, pig hands. |
| `Impid` | yes | Very fast mover, fire-spew ability, fire resistant, tolerates heat. Weak immunity, slow healing, weak melee, poor Plants and Animals, pessimist mood. |
| `Waster` | yes | Fully resistant to toxic environments, very strong immunity, gets a mood and speed rush from pollution, cannot be addicted to wake-up. Ugly, aggressive, poor Artistic and Cooking, terrible Animals. **Dependent on psychite** (see section 3). |
| `Yttakin` | yes | Fur (cold resistant), robust, strong melee, excellent Animals, animal warcall ability, faster when naked. Sleepy, slow healing, psychically dull, aggressive, terrible Mining. |
| `Highmate` | no | Beautiful, excellent Social, sanguine mood, psychic bonding with a partner, enhanced psychic sensitivity. **Incapable of violence**, delicate, terrible Mining and Plants. |

Odyssey adds its own xenotype; see odyssey.md. Any gene's exact effect: `get_def` with kind `GeneDef`.

## 2. Gene mechanics

- Every gene has three numbers: **complexity**, **metabolic efficiency** and **archites** (archite capsules needed).
- Total metabolic efficiency is limited to the range -5 to +5 and scales hunger:

| Metabolic efficiency | -5 | -3 | 0 | +3 | +5 |
|---|---|---|---|---|---|
| Hunger rate factor | x2.25 | x1.75 | x1 | x0.7 | x0.5 |

- **Gene extractor:** the subject spends 30,000 ticks (12 hours) inside. The result is a genepack holding a random selection of the subject's non-archite genes. The subject then has "genes regrowing" for 12 to 20 days. Extracting again while regrowing is dangerous; the hediff has a second stage for it (unverified: outcome and exact risk). If the extractor is unpowered for 60,000 ticks in total, it ejects the subject.
- **Gene bank** stores genepacks; an unpowered bank blocks assembly that uses its packs.
- **Gene assembler** (`create_xenogerm`): combines genepacks from connected gene banks into a xenogerm.
  - Maximum total complexity is 6, plus 2 for each connected and powered gene processor.
  - Metabolic efficiency of the combination must stay within -5 to +5.
  - Archite genes need the stated number of archite capsules delivered to the assembler.
  - Assembly is work done by a colonist at the assembler. Time by total complexity: 0 → 3 hours, 4 → 5, 8 → 8, 12 → 12, 16 → 17, 20 → 23 hours of work, before the worker's speed.
  - Assembly is paused and reports why when: archite capsules are missing, the assembler has no power, a gene bank holding a chosen pack is unpowered, or a gene processor lost power so the complexity limit fell below the total. If a chosen genepack disappears, the xenogerm is cancelled.
  - The genepacks are not consumed.
- **Implanting a xenogerm** is an operation (`ImplantXenogerm`). The recipient falls into a xenogermination coma: consciousness capped at 10% for a base 120,000 ticks (2 days); the surgery outcome can change that length. A new xenogerm replaces the pawn's existing xenogenes (unverified); germline genes stay.
- **Chemical dependency genes** (go-juice for hussars, psychite for wasters): see section 3.

## 3. Chemical dependency genes

A pawn with a dependency gene must take the drug regularly. Counting from the last dose:

| Days without | Effect |
|---|---|
| 5 | Deficiency: mood and capacity penalties (see the hediff with `get_def`) |
| 30 | Coma |
| 60 | Death |

A dose resets the clock. The dependency is not an addiction and cannot be cured by waiting. Any drug of that chemical counts for psychite (unverified: which items satisfy it). Drug effects themselves: drugs.md.

## 4. Hemogen and bloodfeeding

- Hemogen is a resource from 0 to 1 (shown as 0 to 100) on pawns with the `Hemogenic` gene. Children under 3 do not use it.
- Drain: 0.02 per day from `Hemogenic`, plus 0.08 per day with the `HemogenDrain` gene (sanguophages have both: 0.10 per day, so a full store lasts 10 days). Hemogen-powered abilities cost extra.
- Sources:

| Source | Hemogen | Notes |
|---|---|---|
| Hemogen pack (item) | +0.2 | Does not spoil. The pawn takes them by itself according to its allowed level, or on order. |
| Bloodfeed on a person | +0.2 | Usually on a prisoner (interaction mode in prisoners.md) or by ability. The victim gains blood loss, gets a bad memory and a worse opinion of the feeder, and a prisoner gains +1 resistance. The game warns when the bite would be lethal. Blood loss amount per bite: unverified. |
| Deathrest | +0.08 per day | While deathresting. |
| Human meat when cannibalism is done | small, per nutrition eaten | 0.0375 per nutrition. |

- **Extract hemogen pack** is an operation on a prisoner, slave or colonist: gives one pack and blood loss of severity 0.45. It cannot be done on a patient who already has blood loss at 0.45 or more. Blood loss recovery: health.md.
- **Blood transfusion** is an operation that uses a hemogen pack to reduce a patient's blood loss.
- At zero hemogen the pawn gets hemogen craving, which grows in three stages: consciousness capped at 90%, then 80% (severity 0.35), then 50% (severity 0.7), with pain. It ends when hemogen is restored.

## 5. Deathrest

| Rule | Value |
|---|---|
| Need fall | 1/30 per day: a full need lasts 30 days |
| Need gain while deathresting | 0.2 per day |
| Alert threshold | need at 10% |
| Minimum time for a clean wake | 240,000 ticks (4 days) of deathrest |
| Woken early | "Interrupted deathrest" for 300,000 ticks (5 days): consciousness x0.8 and two other capacities x0.9 |
| Need reaches zero | Deathrest exhaustion: consciousness capped at 50%, psychic sensitivity -1, until the pawn deathrests |

- Deathrest needs a bed or, better, a deathrest casket. Sunlight on a deathresting pawn is checked and matters (unverified effect).
- Support buildings are bound to one pawn and give a bonus only if they were connected for at least 75% of the deathrest:

| Building | Limit | Effect |
|---|---|---|
| Deathrest casket | 1 | Deathrest 10% more effective (shorter) |
| Deathrest accelerator | 2 | Deathrest 20% more effective each |
| Hemopump | - | +0.25 hemogen capacity (unverified: which building carries this offset) |
| Hemogen amplifier | - | "Hemogen amplified" bonus until the next deathrest |
| Glucosoid pump | 4 | "Glucosoid rush" bonus |
| Psychofluid pump | 4 | "Psychofluid rush" bonus |

- A pawn starts able to bind 1 support building; more capacity comes from a consumable serum (unverified). Buildings with a stated limit of their own do not all count against it.
- Deathless pawns that take lethal damage enter a long forced regeneration instead of dying, unless the brain is destroyed (unverified detail).

## 6. Pregnancy, babies and children

### Fertility and pregnancy

- Chance of pregnancy per lovin': 5% x both partners' fertility x the couple's setting. Setting factors: avoid pregnancy x0.25, normal x1, try for baby x4. Fertility falls with age; males are fertile from 14.
- Operations: `TubalLigation`, `Vasectomy` (sterilise), `ReverseVasectomy`, `ImplantIUD` / `RemoveIUD` (reversible contraception), `TerminatePregnancy`, `ExtractOvum`, `ImplantEmbryo`. An implanted embryo takes with a chance of twice the surrogate's fertility, capped at 100%.
- Human pregnancy lasts 18 days in three stages:

| Stage | From | Hunger | Moving | Manipulation |
|---|---|---|---|---|
| First trimester | start | +10% | - | - |
| Second trimester | 1/3 | +30% | -10% | -5% |
| Third trimester | 2/3 | +50% | -50% | -10% |

- Birth is a ritual-like event with a doctor and optional helpers; its quality decides the outcome for mother and baby (factors: doctor's skill, bed, the mother's condition; values unverified). The feed shows labor as letters.

### Growth vat

| Rule | Value |
|---|---|
| Embryo gestation | 540,000 ticks (9 days), nutrition use 6 per day, birth quality fixed at 0.7 |
| Child in vat | ages 20 times faster, nutrition use 3 per day |
| Growth points in vat | flat 2 per day, far below a well-taught child |
| No power or no food | biostarvation rises 0.5 per day; falls 0.1 per day once restored |
| Upper age | ejected at 18 |

A vat-grown child reaches working age quickly but gets low growth tiers: fewer passions and trait choices.

### Babies

- Life stages: baby 0 to 3, child 3 to 9, preteen 9 to 13, then teenager; adult stage follows (ages for the last two from the race data: 13 and 18, the 18 unverified).
- A baby needs about 2 full feeds a day; a feed session lasts up to 5,000 ticks. Food is breast milk (a lactating parent), baby food or insect jelly per the baby's feeding settings.
- Babies have a play need instead of recreation; adults with Childcare work play with them. Low play makes a baby cry, which bothers nearby pawns (mental-states.md for crying and giggling).
- Babies are moved to a safe-temperature place by childcare work.

### Children and growth moments

- Growth moments are at ages **7, 10 and 13**. Each sends a choice letter answered with `choose_growth_moment` (see feed-letters.md for the time limit).
- Growth points gained per day = learning need level (0 to 1) x 0.75 if under age 7 x the child ageing rate set in the storyteller options. The points collected since the last moment set the tier:

| Tier | Points needed | Passions to choose | Passion options offered | Trait options offered |
|---|---|---|---|---|
| 0 | 0 | 0 | 0 | 1 |
| 1 | 30 | 0 | 0 | 2 |
| 2 | 55 | 0 | 0 | 3 |
| 3 | 80 | 0 | 0 | 4 |
| 4 | 100 | 1 | 1 | 4 |
| 5 | 120 | 1 | 2 | 4 |
| 6 | 135 | 1 | 3 | 4 |
| 7 | 150 | 2 | 4 | 4 |
| 8 | 162 | 3 or 4 | 6 | 6 |

  One trait is gained at every moment; the tier widens the choice.
- Learning need: falls 3E-06 per tick (0.18 per day). Thresholds: empty 0.01, low 0.15, satisfied 0.3, high 0.7, very high 0.85. Learning activities (lessons at a school desk, nature running, sky dreaming, floor drawing, work watching, radio talking) refill it; a pawn stops starting them at 0.9. Each blackboard near a school desk adds 20% lesson speed, up to 3.
- Minimum ages for work types (younger pawns cannot be assigned):

| Age | Work types |
|---|---|
| 3 | Hauling, Cleaning, BasicWorker |
| 7 | Firefighter, Handling, Cooking, Hunting, Growing, Mining, PlantCutting, Tailoring, Crafting |
| 10 | Doctor, Warden, Construction, Art |
| 13 | Smithing, Research |

- Children are small: body size x0.35 as a child, x0.58 as a preteen. That lowers carrying capacity, melee damage and health scale, and they wear child-sized apparel.

## 7. Mechanitors and mechs

### Bandwidth and control

- A pawn becomes a mechanitor by installing a mechlink. The mechlink gives 6 bandwidth and 2 control groups.
- More bandwidth: each band node tuned to the mechanitor +1 (300 W each); mechanitor apparel +3 to +12 depending on the piece; implants add control groups and mech work speed (levels listed under the hediff with `get_def`).
- Every controlled mech uses bandwidth (table below). Over the limit, mechs go uncontrolled (unverified: which ones first). `list_mech_groups` shows `uncontrolledMechs`.
- Drafted mechs can be ordered only within 24.9 cells of their mechanitor.
- Taking control of a mech takes the mech's control-taking time: 12 s for light and medium, 18 to 30 s for the heavier ones.

### Control groups and work modes (`set_mech_group`)

| Work mode (defName) | What the group's mechs do |
|---|---|
| `Work` | Do their work types by themselves, like colonists with those jobs. |
| `Escort` | Follow and defend the mechanitor. |
| `Recharge` | Go to a charger and stay charged; ignores the group's charge limits. |
| `SelfShutdown` | Lie dormant and slowly regain energy without a charger. Shown as "dormant self-charge". |

`rechargeBelow` and `rechargeUntil` (0 to 1) set when the group's mechs leave work for a charger and when they return.

### Energy

| Rule | Value |
|---|---|
| Fall while active | 10 per day (energy runs 0 to 100), times the mech's energy usage factor |
| Fall while idle | 3 per day |
| Gain in self-shutdown | 1 per day |
| Charger | 50 per day |
| Wastepacks | A full recharge produces 5 x the mech's bandwidth cost in toxic wastepacks, pro rata. The charger must be emptied by haulers. |

A mech at zero energy shuts down until charged (unverified: threshold of 15 named in the code as the level it holds shutdown to).

### Making and repairing mechs

- Mechs are built at a mech gestator from a bill, by the mechanitor, in gestation cycles: light 1 cycle, medium 2 (some 4), heavy 4, 6 or 12, superheavy 12. Each cycle is started by the mechanitor and then runs by itself.
- A dead mech's corpse can be resurrected at a gestator with a resurrection bill, cheaper than a new one.
- Mechs do not heal; the mechanitor (or a mech with repair ability) repairs them, which costs the mech energy.
- Mech "operations" and gestation use Crafting-type work by the mechanitor, not Doctor.

### Mech kinds a mechanitor can control

| Mech | Class | Bandwidth | Role |
|---|---|---|---|
| Militor | Light | 1 | Cheap short-range fighter |
| Lifter | Light | 1 | Hauling |
| Constructoid | Light | 1 | Construction |
| Fabricor | Light | 1 | Crafting, Smithing, Tailoring, Cooking, Research |
| Agrihand | Light | 1 | Growing, PlantCutting |
| Cleansweeper | Light | 1 | Cleaning |
| Paramedic | Light | 1 | Doctor, Firefighter |
| War urchin | Light | 1 | Small ranged fighter |
| Scorcher | Medium | 1 | Flame attacker |
| Termite | Medium | 1 | Breaches walls |
| Scyther | Medium | 2 | Fast melee |
| Pikeman | Medium | 2 | Long-range shooter |
| Legionary | Medium | 2 | Shooter with a projectile shield |
| Lancer | Medium | 3 | Sniper |
| Tesseron | Medium | 3 | Beam shooter |
| Tunneler | Heavy | 3 | Mining; tough melee |
| Centurion | UltraHeavy | 5 | Large shield carrier with turret |
| Diabolus | UltraHeavy | 5 | Boss class; heavy weapon and fire blast |
| War queen | UltraHeavy | 5 | Boss class; produces war urchins |
| Apocriton | UltraHeavy | 2 | Boss class; resurrects mechs (listed with a bandwidth cost but not a normal build, unverified) |

Work mechs work at a fixed skill level and never tire, eat or have mood. Weapons, ranges and combat behaviour: combat-threats.md.

### Boss summons

Three boss groups exist: `Diabolus`, `Warqueen`, `Apocriton`. A mechanitor calls one deliberately at a mechband device; the boss arrives with escorts as a hostile raid, announced by its own letter type (feed-letters.md). Killing the boss yields the item that gates the next tier of mechanitor research (unverified: which chip gates which tier). Repeated calls bring larger escorts.

## 8. Pollution and toxic wastepacks

| Rule | Value |
|---|---|
| Stack size | 5 packs |
| Dissolving | An exposed pack dissolves after 8 days. Indoors it takes twice as long (16 days). Rain halves the time. |
| Frozen | At 0 C or below a pack does not dissolve at all. A freezer is a permanent store. |
| Each pack that dissolves | Pollutes 6 nearby cells and adds 0.0005 to the world tile's pollution (x8 on a water tile). |
| Damaged or burned packs | Release tox gas. |
| Dumped on other factions | Packs that dissolve on someone else's map, or are sent there by pod, cost goodwill. |

- Removing waste: freeze it, send it away by caravan or pod (goodwill cost if it lands on a faction), or destroy it in a wastepack atomizer (one pack per 30,000 ticks = 12 hours, holds 10, late-game research).
- **Pollution pump:** every 15,000 ticks (6 hours) it clears polluted cells within 10.9 cells and turns them into wastepacks. It moves pollution into packs; it does not destroy it.
- Polluted terrain: ordinary plants on it take steady damage and die; a few plants only grow on it. Pawns on polluted ground gain toxic buildup unless resistant (rates unverified; toxic buildup stages are in health.md). Wasters and pawns with total toxic environment resistance are unaffected.
- **Acidic smog** is a map condition caused by pollution on nearby world tiles (it can start once nearby pollution reaches 5%); it slows plant growth. See feed-incidents.md.
- High map pollution also brings insect cocoon infestations from waste; see combat-threats.md.

## Left out

- The full gene list (over a hundred genes) and exact stat numbers per gene: `search_defs` kind `GeneDef`, then `get_def`.
- Mechanitor implants, mech weapon stats and mechanitor research costs: `get_def`, `get_research`.
- Birth ritual quality numbers and outcome tables.
- Xenotype faction behaviour and trader stock of genepacks.
- Sanguophage abilities (coagulate, longjump, piercing spine) beyond naming them.
