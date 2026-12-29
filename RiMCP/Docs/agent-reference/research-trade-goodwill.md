# Research, trade and goodwill

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day.

RimMCP tools: `get_research`, `set_research_project`; `get_trade`, `trade` (buy, sell, gift, with a priced preview); `list_world` (factions, goodwill, settlements); `list_pawns` with guests (visitor groups and their trade goods); `list_quests`; `use_permit` (Royalty). Comms-console requests (call a trader, military aid) go through the console's own dialog: `list_pawn_actions` / `choose_pawn_action` on a colonist to use the console, then `answer_dialog`.

Related files: Empire titles, honor and permits are in biotech.md; Anomaly study and containment in anomaly.md; raids that follow hostility in combat-threats.md; `gravship.md` for gravtech.

## Part 1: Research

### How progress is made

- A colonist with Research work enabled works at a research bench on the one selected project. `get_research` names what stops it: `noProject`, `missingResearchBench` or `noResearcher`.
- Points per tick = 0.00825 x the pawn's research speed x the bench's research speed factor x the difficulty factor, divided by the tech-level cost factor. At 100% everything that is 20.6 points per game hour of work.

| Factor | Values |
|---|---|
| Pawn research speed | 8% at Intellectual 0, +11.5% per level (100% at level 8, 238% at level 20); scaled by Manipulation and Sight (each half weight, capped at 110%) and by global work speed |
| Bench | Simple research bench 75%; hi-tech research bench 100% (250 W); multi-analyzer linked to a hi-tech bench +10% (one per bench, 200 W) |
| Room cleanliness | 75% at cleanliness -5, 85% at -2.5, 100% at 0, 115% at +1 or cleaner. A bench outdoors gets 75% instead |
| Bench temperature | 70% when the bench's cell is below 9 or above 35 degrees C |
| Difficulty | 120% on the two easiest settings, 100% on the middle two, 95% and 90% on the two hardest |
| Tech level | If the colony's faction tech level is below the project's, cost is +50% per level of gap. Projects above Industrial count as Industrial for this. A tribal (Neolithic) colony pays 150% for Medieval projects and 200% for Industrial and Spacer projects; an Industrial (crashlanded) colony pays 100% for everything |

- A darker room also slows the researcher through global work speed (see health.mds).

### What can block a project

`get_research` lists projects with prerequisites and whether each can start now. A project cannot start until all of these hold:

| Requirement | Meaning |
|---|---|
| Prerequisites | Every listed project finished (some projects also have hidden prerequisites the tree does not draw) |
| Bench | Some projects need the hi-tech research bench, and some also a multi-analyzer linked to it. The colony must own such a bench; the bench must be powered to work on it |
| Techprints (Royalty) | A few Empire projects (for example cataphract armor and the jump pack) need techprint items applied first, bought from the Empire or earned from quests. Each techprint applied also gives Intellectual experience |
| Mechanitor (Biotech) | Mechtech projects need a colonist who is a mechanitor. Standard, high and ultra mechtech (and the wastepack atomizer) also need a chip analysed first: signal chip, powerfocus chip, nanostructuring chip, each dropped by a summoned boss mechanoid |
| Grav engine inspected (Odyssey) | Basic gravtech needs a colonist to have inspected a grav engine. Standard gravtech needs basic gravtech and microelectronics; advanced gravtech needs standard gravtech and fabrication |
| Anomaly knowledge (Anomaly) | Anomaly projects are not researched at a bench. They are paid in knowledge points of two categories (basic and advanced), gained by studying captured entities and anomalous objects. See anomaly.md |

Counts in 1.7 data: 78 Core projects, 21 Royalty, 3 Ideology, 15 Biotech, 42 Anomaly, 9 Odyssey. Costs and unlocks per project come from `get_research` or `get_def`.

## Part 2: Trade

### Who trades and how they arrive

| Trader | How it comes | Notes |
|---|---|---|
| Faction trade caravan | Random arrival event from a non-hostile outlander or tribal faction; or requested at the comms console | Walks in, waits on the map for some hours (roughly half a day: unverified), then leaves. Trade by sending a colonist to its trader (`trade` handles this). Kinds: bulk goods, combat supplier, exotic goods, and slaver/pirate merchant for outlanders; bulk goods, war merchant, shaman merchant and slaver for tribes |
| Visitors | Random visitor group | One of them may carry a small stock to trade |
| Orbital trade ship | Random arrival; stays 40,000 ticks (16 hours); at most 5 in orbit | Needs a powered comms console to contact, and powered orbital trade beacons to trade goods (below). Kinds: bulk goods, combat supplier, exotic goods, pirate merchant; an Empire ship with Royalty |
| Faction settlement | Send a caravan or transport pods to it | Stock regenerates every 30 days. Prices are 2% better for the player than with caravans or ships |
| Empire traders (Royalty) | Caravan, orbital ship, settlements | Each needs the matching royal permit on the negotiator (trade caravan, trade orbital, trade settlement) |
| Empire tribute collector (Royalty) | Caravan | Pays in honor (royal favor) instead of silver, mostly for prisoners and gold (stock list: unverified) |

- A trade needs a negotiator who is capable of Social work. A solar flare makes the comms console unusable.
- Calling for a caravan at the comms console: only from an allied faction, costs 15 goodwill, arrives after 2 days, at most once per 4 days per faction, and not when the season's temperature is outside what that faction tolerates.
- Calling for an orbital trader: only from an allied faction that offers it, costs 30 goodwill, arrives in 1 to 2 hours, and any ships already in orbit leave first.

### Orbital trade beacons

- Selling to a ship: only items standing within radius 7.9 of a powered orbital trade beacon (`OrbitalTradeBeacon`, 40 W) and in the same room area (the reach does not pass through doors) are offered. Silver to pay with must also be in beacon range. Beacons work indoors.
- Bought goods arrive by drop pod near a beacon.
- A typical setup is a stockpile for silver and trade goods around one beacon; the beacon has a button that makes a matching stockpile.

### Prices

- Buy price = market value x 1.4 x trader's price-type factor x (1 + difficulty loss) x (1 - negotiator's trade price improvement - settlement bonus). Minimum 0.5 silver.
- Sell price = market value x 0.6 x trader's price-type factor x the item's sell price factor x (1 - difficulty loss) x (1 + negotiator's trade price improvement + settlement bonus + special bonuses). Minimum 0.01 silver.
- A sell price is never allowed to exceed the buy price of the same thing.
- Prices above 99.5 silver are rounded to whole silver.

| Term | Values |
|---|---|
| Trader's price type | Per item category and trader kind: very cheap 0.4, cheap 0.7, normal 1, expensive 2, exorbitant 5 |
| Trade price improvement (negotiator) | 1.5% per Social level (30% at level 20), scaled by Talking and Hearing; +2% if the negotiator is the colony's leader |
| Settlement bonus | 2% at a faction settlement, 0 for caravans and ships |
| Difficulty loss | 0 on the four easier settings, 10% on the second hardest, 20% on the hardest |
| Item sell price factor | Weapons 20%; buildings (minified furniture and the like) 70%; art 110%; everything else 100% |
| Humans (Ideology active) | Sold people fetch 60% |
| Special bonuses | A drug-selling stat adds to non-medical drug sales and an animal-products stat to leather, meat and wool sales (Ideology precepts and roles feed these) |

- Market value already includes quality, hit points and material, so a damaged or poor item is cheap before any of these factors.
- `get_trade` returns the actual buy and sell price for the chosen negotiator, and `trade` with a preview prices a whole deal. Use those numbers; the formulas explain why a price is what it is (for example, why guns sell for almost nothing).
- Selling goods improves relations: goodwill with the trader's faction rises by 1 per 600 silver of market value the player hands over.

### Gifts

- Giving items (the gift mode of `trade`, or transport pods to a settlement) raises goodwill by the items' sell value / 40 per point, before a relations factor: full effect at goodwill 0 or below, falling to a quarter at goodwill 75 and above.
- A prisoner of the receiving faction given back as a gift counts double.
- Gifts are the usual way to bring a hostile non-permanent faction back to neutral: goodwill must reach 0 for hostility to end.

## Part 3: Goodwill

### Scale and relation kinds

- Goodwill with each faction runs from -100 to 100.
- Relation changes are sticky: neutral becomes hostile at -75 or lower; hostile returns to neutral only at 0 or higher; neutral becomes ally at 75 or higher; ally falls back to neutral at 0 or lower.
- Hostile factions raid. Allies can be asked for trade caravans, orbital traders and military aid, and their visitors sometimes leave gifts.
- Permanent enemies (pirates, mechanoids, insects, and Anomaly and other special factions) have no goodwill and can never be befriended. `list_world` shows each faction's goodwill and relation.

### Natural goodwill

- Each faction has a natural goodwill level toward the colony, 0 by default, shifted by standing situations. With Ideology, shared or opposed memes shift it by +10 to -50 (for example +10 for sharing the ideoligion; -50 against a Supremacist or Raider ideoligion). "Natural enemy" factions sit at -130.
- If actual goodwill is more than 50 away from the natural level, it steps back toward that band by up to 10 every 50 days. Inside the band nothing drifts. So goodwill above natural + 50 slowly erodes, and a faction far below is slowly forgiven.
- Settling close to a faction's settlement costs goodwill every quadrum: -30 within 2 tiles, -20 at 3, -10 at 4, nothing from 5 tiles. `find_starting_sites` can avoid such tiles.

### Events that change goodwill

| Event | Change |
|---|---|
| Damaging a member of a non-hostile faction | -1.3 per point of damage (each hit capped at 100 damage) |
| Damaging their building | -1 per point of damage |
| Killing a member outright (not in a fair fight they started), capturing one, or selling one | Drops to the hostile threshold at once |
| Attacking their settlement or caravan | Drops to the hostile threshold; -50 for a settlement attack; while attacking a settlement goodwill cannot rise above -80 |
| Stripping a downed or living member | -40 |
| Harvesting an organ or removing a body part from a member | -70 |
| Euthanizing a member | -100 |
| Extracting a hemogen pack (Biotech), surgical inspection (Anomaly) | -1 each |
| Absorbing or forcing a xenogerm on a member (Biotech) | -50 |
| A member dies on the colony's map from other causes | -5 (person), -3 (animal) |
| A member is crushed by something the colony did (for example a dropped roof or pod) | -25 (person), -15 (animal) |
| Using a member as a psychic ritual target (Anomaly) | -25 |
| Carrying a member away on a launching gravship (Odyssey) | -10 each |
| Using something the Empire forbids for the pawn's rank (Royalty) | -4 |
| Harmful psycasts or items used on members (Royalty) | Per ability or item; neuroquake hits every faction |
| Requesting a trade caravan / orbital trader / military aid | -15 / -30 / -25 |
| A healthy released prisoner or rescued guest leaves the map | +12; +40 more if it was the faction's leader; +1 per time the colony tended them (up to 10) |
| A tended visitor leaves (not a prisoner) | +1 per tending, counted only if it reaches 4 or more |
| Trading | +1 per 600 silver of goods handed over |
| Gifts | Value / 40, reduced at high goodwill (above) |
| Completing a trade-request quest at a settlement | +12 |
| Other quest rewards | As the quest states (`list_quests`) |
| Destroying a base of a mutual enemy | +20 with every faction hostile to that enemy |
| Peace talks (world site) | Disaster -50 to -40; backfire -20 to -10; success +60 to +70; triumph +100 to +110 |
| Destroying the mechhive (Odyssey) or the void monolith (Anomaly) | +50 with every faction |
| Ritual with a goodwill outcome (Ideology) | As the ritual's outcome states |

- A released prisoner must be able to walk off the map and not be bleeding to count as healthy; one in a mental state does not count.
- Harm done while the victim is in an aggressive mental state, during a prison break or slave rebellion, or as crossfire between two sides that are both fighting a common enemy is not penalised.
- Guests and quest lodgers of a faction count as members: arresting one of them drops that faction to hostile.

### What allies give

| Request (comms console) | Cost | Limits |
|---|---|---|
| Military aid | 25 goodwill | Ally only; once per day per faction; not in temperatures the faction avoids. A squad arrives by drop pod or walks in and fights the colony's enemies (arrival delay and size: unverified) |
| Trade caravan | 15 goodwill | Ally only; once per 4 days; arrives in 2 days |
| Orbital trader | 30 goodwill | Ally only; only factions that offer it |
| AI persona core quest (toward the ship ending) | 1,500 silver in beacon range | Needs goodwill 40 or more |

- Because each request costs goodwill and ally status is lost only at 0, an ally at 75 can afford several calls, but the drift rule above pulls anything over natural + 50 down over time.

### Harming visitors and traders

- Visitors, traders and their animals belong to their faction: any damage follows the table above. A stray shot or a turret hitting them costs goodwill per damage point, and a kill can make the whole faction hostile, which also turns the rest of the group on the map hostile at once.
- If traders or visitors are hurt by a raid on the colony's map and die untended, the colony still loses the small "died on your map" amount. Rescuing and tending them gains goodwill when they leave.
- Empire (Royalty): hostility also strips access to permits and titles' benefits; see biotech.md.

## Not covered here

- Each trader kind's full stock lists and price-type table per item category: read the live stock with `get_trade`.
- Per-project research costs and unlocks: `get_research` and `get_def`.
- Ransom, prisoner sale and slave trade rules: see prisoners.md.
