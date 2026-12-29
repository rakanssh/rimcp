# Storage, rot, deterioration and item condition

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

Time units: 60 ticks = 1 s at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day. Temperatures are in Celsius.

RimMCP tools for this topic: `list_zones`, `get_zone`, `set_zone` (stockpile zones), `list_buildings`, `get_building` (shelves and other storage buildings), `set_storage` (priority and filter), `list_resources` and `find_things` (what is where), `designate` (forbid, unforbid, haul). Related files: `temperature-and-growing.md` (coolers and room temperature), `work-and-bills.md` (hauling work and bill counting), `needs-mood.md` (food), `health.md` (food poisoning), `biotech.md` (pollution).

## 1. Where an item goes: priority and filters

Every stockpile zone and storage building has a priority and a filter.

| Priority (lowest to highest) | Notes |
|---|---|
| Unstored | Not a setting: the state of an item lying outside any storage that accepts it |
| Low | |
| Normal | Default for a new stockpile zone |
| Preferred | Default for a shelf |
| Important | Default for a small shelf |
| Critical | |

How a hauler picks the destination:

1. Only storage whose filter accepts the item counts (thing type, hit point range, quality range, and the special filters such as rotten, fresh, tainted).
2. Among those, only storage with a strictly higher priority than where the item is now counts. An item already in valid storage is never moved to storage of the same priority.
3. The highest priority that has a free, reachable, unreserved cell wins.
4. Within that priority, the cell closest to the item is chosen.

Consequences:

- To move goods from one store to another, raise the target's priority above the source's, or remove the item from the source's filter. Equal priority does nothing.
- An item in storage that no longer accepts it counts as unstored and is hauled to any accepting storage, even a Low one.
- Haulers do not top up a far store from a near one of the same priority, and do not consolidate half stacks across cells of the same store (unverified).
- A cell that is reserved by another hauler, forbidden, outside the hauler's allowed area, or unreachable is skipped; the item stays where it is until a hauler has a valid cell.
- Storage settings only pull items in. Nothing pushes an item out except a better-priority store that accepts it, or the item no longer matching the filter.
- Hauling to storage is done by the Hauling work type; if nobody hauls, items stay where they dropped. See `work-and-bills.md`.

### Filters

| Filter part | What it does |
|---|---|
| Thing and category list | Which item types are accepted. `set_storage` takes category or thing names |
| Hit points range | Accepts only items whose hit points percentage is in the range |
| Quality range | Accepts only items in the quality range; items without quality ignore it |
| Special filters | Switches for conditions rather than types: rotten or fresh food and corpses, tainted or clean apparel, smeltable or not, biocoded or not, and similar. `get_zone` reports the ones turned off |

A "dumping" stockpile is just a stockpile whose filter allows chunks, corpses or rubbish, usually set to Low priority and placed away from the base. There is no separate dump zone type.

### Cells, stacks and shelves

- A stockpile zone cell holds one stack of one item type.
- A shelf (`Shelf`, 2 cells) and a small shelf (`ShelfSmall`, 1 cell) hold up to 3 stacks per cell. Bookcases hold up to 5 books per cell.
- Items on a shelf do not count toward the room's beauty; items on a stockpile floor do.
- Each item type has a stack limit (150 for drugs is in the data; 75 for most raw resources and food, 10 for meals and 1 for weapons and apparel are typical but unverified here; check `get_def`).
- Shelves stop deterioration of what is on them (section 3). They do not change temperature, so they do not stop rot.

## 2. Rot

Only items with a rot timer rot: raw food, meals, corpses, a few plant products. The timer is "days until rot starts" at full rot speed.

### Temperature and rot speed

The rot speed depends only on the air temperature of the cell the item is in:

| Temperature | Rot speed | Inspect text says |
|---|---|---|
| Below 0 C | 0: frozen, the timer does not move | frozen |
| 0 C up to 10 C | Rises in a straight line from 0 at 0 C to full at 10 C (5 C is half speed, 1 C is a tenth) | refrigerated |
| 10 C and above | Full speed | not refrigerated |

- Exactly 0 C is not frozen in the strict sense: the rate is zero at 0 and anything below, but any fraction above 0 rots slowly. Aim a freezer at -5 C or lower so door openings do not lift it above 0. Cooler behaviour is in `temperature-and-growing.md`.
- Freezing does not undo progress. A meal that used half its timer and is then frozen still has half left when thawed.
- When stacks merge, the timer of the merged stack is the weighted average of the two.
- A roof, a shelf or a container does not change rot. Only temperature does.

### Days to rot at full speed

| Item | Days | What happens at the end |
|---|---|---|
| Nutrient paste meal (`MealNutrientPaste`) | 0.75 | Destroyed |
| Raw meat (all kinds), fish (Odyssey) | 2 | Destroyed |
| Corpses | 2.5 to start rotting, 5 to dessicated | See below; not destroyed by rot alone |
| Cooked meals: simple, fine, lavish and their variants | 4 | Destroyed |
| Wort | 5 | Destroyed |
| Milk, berries, baby food (Biotech) | 14 | Destroyed |
| Eggs | 15 | Destroyed |
| Agave | 25 | Destroyed |
| Potatoes, fungus, hops, psychoid leaves, smokeleaf leaves, ambrosia, psilocap (Odyssey) | 30 | Destroyed |
| Rice | 40 | Destroyed |
| Corn, hay, toxipotatoes (Biotech) | 60 | Destroyed |
| Pemmican | 70 | Destroyed |
| Herbal medicine | 150 | Destroyed |
| Packaged survival meal, kibble | never | No rot timer |

Other items not listed (insect jelly, chocolate, industrial medicine, drugs other than the ones above) either have no timer or a long one; `get_def` on the item shows it.

What rot does:

- Food with "destroyed" above simply vanishes when the timer ends. If it was in storage, the game shows a message that it rotted away in storage (see `feed-messages.md`).
- When a stack of raw meat rots away on the map it releases rot stink gas at its cell, in proportion to the stack size.
- Food cannot be eaten in a rotten state because it is gone; corpses can be, and eating from a non-fresh corpse gives food poisoning.

### Fridge-free preservation

- Pemmican (70 days), corn and hay (60), rice (40) keep through a season without cooling.
- Packaged survival meals and kibble never rot.
- In a cold biome an unheated, roofed room is below 0 C for much of the year and works as a freezer; check outdoor temperature with `get_environment`.

### Corpses

- A corpse is fresh for 2.5 days at full rot speed, rotting until day 5, then dessicated (a skeleton) for good.
- While rotting it loses about 2 hit points a day; dessicated, about 0.7 a day. In a grave or sarcophagus it takes no such damage.
- A rotting or dessicated corpse cannot be butchered for meat (unverified).
- Rotting corpses give off rot stink gas. Pawns who breathe it build up `LungRotExposure`, which can become lung rot (see `health.md`).
- Seeing a corpse lowers mood: a fresh one about -4 for half a day (stacks to 3), a rotting one about -6 and stacking to 5 (see `needs-mood.md`). Colonists of some ideoligions do not mind; see `ideology.md`.
- Freezing stops the rot clock like any other item, so a morgue freezer keeps bodies fresh for later burial, butchering or resurrection.
- Apparel on a corpse deteriorates along with it and becomes tainted (section 5).

## 3. Deterioration

Deterioration is slow hit point loss from exposure. It is separate from rot. An item's `DeteriorationRate` stat is hit points lost per day at a multiplier of 1; the item is destroyed at 0 hit points.

For items that deteriorate from the environment (nearly all items that deteriorate at all), the multiplier is built like this:

| Condition of the cell | Effect on the multiplier |
|---|---|
| Starts at | 0 |
| No roof over the cell | +0.5 |
| The room counts as outdoors (see `temperature-and-growing.md` for the outdoors rule) | +0.5 |
| Terrain with an extra factor: shallow or deep water | +3 (one hazardous natural terrain adds 600, about 25 hit points an hour at a base rate of 1) |
| No roof and it is raining | Whole sum multiplied by up to 5 in the heaviest rain |
| On a shelf (any building flagged to protect what is on top) | Whole sum x0 |
| Item quality | Awful x2, poor x1.5, normal x1, good x0.8, excellent x0.6, masterwork x0.3, legendary x0.1 |
| Polluted cell (Biotech) | x1.5 |

Reading the table:

- Roofed and in an enclosed indoor room: multiplier 0. Nothing deteriorates, shelf or not.
- Roofed but in a space that counts as outdoors (an open-sided shed): 0.5.
- Fully outside: 1.0, up to 5.0 in heavy rain.
- On a shelf: 0 anywhere, even outside in the rain.
- In water: 3.5 or 4.0, the fastest ordinary case. Get dropped loot out of marsh and rivers first.

Typical base rates: drugs 2 per day (psilocap 4), toxic wastepacks 4; most raw food, textiles, apparel and weapons have a rate, while stone blocks, steel, silver, gold, plasteel and chunks do not deteriorate (check `get_def` for a given item's `DeteriorationRate`; 0 or absent means it never deteriorates).

- A message appears when an item in storage deteriorates away, at most once a day.
- Items inside a pawn's inventory, a transport pod or similar container do not deteriorate unless the item type says otherwise.
- Genepacks (Biotech) deteriorate only while outside a gene bank.

## 4. Forbidding

An item can be forbidden (the cross marker). Colonists, colony animals and colony mechs will not touch, haul, eat, use or build with a forbidden item, and haulers skip forbidden cells' contents.

When things become forbidden by themselves:

- A corpse, and the items a pawn drops from its inventory when it dies or is downed, are forbidden if the cell they land on is not in the home area. This is why loot inside the base is usable at once and loot at the map edge is not.
- Mined resources can be forbidden when the mining was not done by the colony (unverified detail).
- Other automatic cases (drop pods, quest rewards) are unverified.
- Doors, buildings and blueprints can be forbidden too; a forbidden door is not used by colonists.

Who ignores forbidding:

- A drafted pawn ignores it for what it is ordered to do.
- A pawn in a mental state ignores it (binges eat or take forbidden stock).
- Prisoners in their cell, guests and other non-colony pawns on the colony map do not respect it.
- `designate` with unforbid clears the marker.

The game's "forbidden" is not ownership: enemy and neutral items are not marked specially. Taking items that belong to a trader caravan or quest lodger is governed by other rules (see `research-trade-goodwill.md`).

## 5. Item condition

### Hit points

- Most items have hit points. Damage comes from deterioration, fire, explosions, combat wear (worn apparel and armour lose hit points when hit) and rot damage on corpses.
- An item at 0 hit points is destroyed.
- Apparel hit points matter to the wearer: below 50% the wearer gets a "ratty apparel" thought (-3), below 20% "tattered apparel" (-5) (see `needs-mood.md` and `glossary.md`). The storage hit point filter and outfit policies use the same percentage.
- Market value falls with hit points for most items.
- Hit points cannot be repaired on weapons and apparel in the base game (unverified for 1.7 DLC benches); buildings are repaired by Construction work inside the home area.

### Quality

Quality applies to apparel, weapons, furniture, art and some buildings: awful, poor, normal, good, excellent, masterwork, legendary. It is rolled from the maker's skill when the item is made.

| Quality affects | Examples |
|---|---|
| Combat stats | Weapon damage and accuracy, armour rating |
| Comfort and rest | Bed rest effectiveness, chair comfort |
| Beauty | Furniture and art beauty, hence room impressiveness |
| Market value | Rises steeply with quality |
| Deterioration | The multipliers in section 3 |
| Insulation | Apparel cold and heat insulation |

Exact factors differ per stat; `get_def` on the StatDef shows them. Bills can require a quality range for counting and storage filters can require one for acceptance (see `work-and-bills.md`).

### Tainted apparel

- Apparel worn by a pawn at the moment it dies is marked as worn by a corpse ("tainted"). Stripping a downed pawn before it dies avoids this.
- A colonist wearing tainted apparel gets a mood penalty of -5 for one piece, -8, -11 and -14 for two, three and four or more.
- Its market value is multiplied by 0.1, and settlements asking for apparel in a trade request do not accept it.
- Colonists choosing clothes by outfit policy avoid tainted pieces if they would get the thought.
- Storage filters and bills have a tainted switch, so tainted apparel can be sent to a separate store for burning or smelting.
- A few apparel types are flagged as not caring (the taint does not apply to them); `get_def` shows it.

## 6. Chunks, wastepacks and other bulk

- Stone and slag chunks are items that block walking speed and count against beauty. They never deteriorate or rot. They are hauled only to storage that accepts chunks.
- Toxic wastepacks (Biotech), stack of 5:
  - A stack dissolves 8 days after it starts, one pack at a time (unverified whether the timer is per pack or per stack); indoors the rate is halved and rain on an unroofed stack doubles it.
  - At or below 0 C the timer is frozen. A freezer for wastepacks stops them dissolving indefinitely.
  - Each dissolved pack pollutes 6 nearby cells and adds a little pollution to the world tile (about 2,000 packs fill a tile), more on water tiles.
  - They also deteriorate at 4 hit points a day by the rules in section 3; a destroyed pack pollutes too. If burned or damaged they release tox gas.
  - Dumping them on other factions' land costs goodwill; see `biotech.md`.

## 7. Quick answers

- "Why is nobody hauling X to the freezer?" The freezer's filter does not accept it, its priority is not higher than where X already sits, it is full, X is forbidden or outside the hauler's allowed area, or nobody has Hauling enabled with time for it.
- "Food rotted in the freezer": the room rose above 0 C (door traffic, a broken-down or unpowered cooler, a heat wave, a solar flare) or the food arrived with most of its timer already used.
- "Stuff outside is disappearing": deterioration. Roof it, shelve it or bring it in. Rain multiplies the loss.
- "Will a shelf keep food fresh?" No. Shelves stop deterioration only.
- "Can I use the dead raider's armour?" Yes, at a mood cost to the wearer, and it sells for a tenth.

## Left out

- Rot and deterioration values for every item: `get_def` on the item (`CompProperties_Rottable` days, `DeteriorationRate`).
- Food poisoning chances and nutrition: `needs-mood.md` and `health.md`.
- Bill ingredient search and counting rules: `work-and-bills.md`.
- Gravship cargo (Odyssey): storage on the ship works like any storage on the map; what travels with the ship is in `gravship.md`.
- Caravan inventory spoilage, which uses the same rot timer with the world tile's temperature.
- Books and bookcases, gene banks, and other single-purpose containers.
