# Royalty: titles, permits, psycasts and the Empire

Game version: RimWorld 1.7.5041 rev1065. Entries are verified against that version's data or code unless tagged (unverified).

DLC: Royalty. Psylinks, psyfocus, neural heat and the meditation focus types are defined in Core data but are only reachable in play with Royalty.

Time units: 60 ticks = 1 second at 1x speed, 2,500 ticks = 1 game hour, 60,000 ticks = 1 day. Psycast durations are in the game's seconds (1 s = 60 ticks; one game hour is about 41.7 s).

RimMCP tools for this file: `get_pawn` with `include=["royalty"]` (title, honor, permits, psylink, heat, psyfocus), `use_permit`, `start_ritual` with `ritual: "bestowing"` or `"animaLinking"` or the `Speech` ability, `list_pawn_actions` and `choose_pawn_action` or `use_gizmo` for psycasts, `list_quests` and `respond_to_quest`, `get_trade` and `trade` (tribute collector). Related files: `combat-threats.md` (mech clusters), `ideology.md` (ritual quality rules), `feed-incidents.md` (quest letters).

## 1. Titles

Honor (the faction's royal favor) is earned from quests, from the tribute collector and from some rewards. A title is not gained when the honor is reached: a bestower arrives and the pawn must go through a bestowing ceremony (section 6).

| Title (defName, label) | Honor for this step | Total honor | Max psylink from ceremonies | Min expectations | Work disabled (conceited holders only) | Permit point | Other |
|---|---|---|---|---|---|---|---|
| `Freeholder` (freeholder) | 1 | 1 | - | - | - | 0 | Cannot use dignified meditation focus |
| `Yeoman` (novice) | 6 | 7 | 1 | - | - | 0 | - |
| `Acolyte` (acolyte) | 6 | 13 | 2 | Moderate | Cleaning | 1 | Can be inherited from here up |
| `Knight` (knight) | 8 | 21 | 3 | High | Hauling, Cleaning | 1 | May trade with Empire settlements and caravans |
| `Praetor` (praetor) | 10 | 31 | 4 | Sky high | Hauling, Cleaning, Growing, Plant cutting, Mining | 1 | Throne speech, cooldown 1,200,000 ticks (20 days); apparel must be normal quality or better |
| `Baron` (baron) | 14 | 45 | 5 | Noble | The above plus Cooking, Construction, Smithing, Tailoring, Crafting | 1 | May trade with Empire orbital traders; speech cooldown 900,000 ticks (15 days); no idle alert |
| `Count` (archon) | 20 | 65 | 6 | Royal | The above plus Handling and Fishing (Animals) | 1 | Speech cooldown 600,000 ticks (10 days); needed for the royal ascent ending |
| `Duke` (dominus), `Consul`, `Stellarch`, `Emperor` | NPC only | - | 6 | Royal | All commoner work | - | Not obtainable by honor |

### Conceited and non-conceited holders

- A colonist title holder is "conceited" only if they have the Abrasive, Greedy or Jealous trait. An Ascetic is never conceited. Non-colonists (and quest lodgers) with a title are always conceited.
- Only conceited holders get: the work restrictions above, the raised minimum expectations, the food requirement, and loss of some recreation kinds.
- All holders except Ascetics get the room and apparel thoughts below.
- Titles from Knight up can trigger a decree as a mental break for conceited holders (weight 2 / 4 / 8 / 12 for Knight / Praetor / Baron / Archon). Timed random decrees are switched off in the data.

### Requirements and their penalties

| Requirement | Applies from | Penalty when unmet |
|---|---|---|
| Throne room exists and is assigned | Acolyte | `TitleNoThroneRoom`, mood -8 |
| Throne room meets the title's list | Acolyte | `TitleThroneroomRequirementsNotMet`, mood -8 |
| Personal bedroom (not shared except with a partner) | Acolyte | `TitleNoPersonalBedroom`, mood -6 |
| Bedroom meets the title's list | Acolyte | `TitleBedroomRequirementsNotMet`, mood -6 |
| Title apparel worn | Acolyte, adults only | `TitleApparelRequirementNotMet`, mood -4 |
| Apparel quality normal or better | Praetor | `TitleApparelMinQualityNotMet`, mood -4 |
| Food (conceited only) | Acolyte | Alert `Alert_RoyalNoAcceptableFood`; the pawn gets a bad-food thought when it eats below its station (amount unverified) |
| Gaining / losing a title | all | `GainedTitle` +8 / `LostTitle` -8 for 7 days |

Room lists (all throne rooms also need: every brazier lit, no beds, no production benches, no altars, no Biotech or Anomaly buildings; all bedrooms need: no production benches, no Biotech or Anomaly buildings):

| Title | Throne room | Bedroom |
|---|---|---|
| Acolyte | Throne or grand throne; 24 cells; fully floored; 2 braziers | 16 cells; fully floored; double bed, royal bed or deathrest casket |
| Knight | Throne or grand throne; 30 cells; impressiveness 60; fully floored; 2 braziers; 2 columns; harp, harpsichord or piano | 24 cells; impressiveness 40; fully floored; double or royal bed (or casket); end table; dresser |
| Praetor | 40 cells; impressiveness 90; fully floored; 2 braziers; 4 columns; harp, harpsichord or piano | 24 cells; impressiveness 50; otherwise as Knight |
| Baron | Grand throne only; 60 cells; impressiveness 120; all fine floor; 2 braziers; 4 columns; 2 drapes; harpsichord or piano | 30 cells; impressiveness 70; fully floored; royal bed (or casket); end table; dresser; 1 drape |
| Archon | Grand throne; 80 cells; impressiveness 160; all fine floor; 2 braziers; 6 columns; 2 drapes; piano | 30 cells; impressiveness 80; all fine floor; royal bed (or casket); end table; dresser; 1 drape |

- "Fully floored" accepts any constructed floor in the Acolyte to Praetor rows where the data names the fine-floor tag as an alternative (the exact tag logic is unverified); "all fine floor" needs fine stone tile or fine carpet everywhere.
- The `SlabBed_Preferred` precept (Ideology) removes the bed-type line.
- Food a conceited noble accepts: Acolyte needs a simple meal or better; Knight and Praetor a fine meal or better; Baron and Archon a lavish meal. Always accepted: processed foods and liquor of the allowed kinds, ambrosia, milk, raw berries; insect jelly from Baron up.
- Apparel: the title asks for specific royal items on the torso and head (formal wear at Acolyte to Praetor, noble wear and coronet at Baron, royal robe and crown at Archon; exact item list per title is unverified here). Prestige armour, psychic apparel and capes are accepted in place where the title allows. `get_pawn` with `include=["royalty"]` shows what is missing.

### Inheritance, heirs and renouncing

- Titles from Acolyte up are inheritable and each holder has an heir per faction. How the heir is picked and how the title passes on death (a ceremony or directly) is (unverified).
- The heir can be changed by a quest that costs effort scaled to the title.
- A title can be renounced from the pawn's character card; this loses the title's permits and gives the `LostTitle` thought. RimMCP has no tool for it (use the game UI).

## 2. Permits

- Each title from Acolyte up grants 1 permit point; a permit costs 1 point to choose. Some need an earlier permit.
- A chosen permit is free to use when off cooldown. While on cooldown it can still be used by paying the honor cost in the table, if the pawn has that much honor (this lowers honor but not the title).
- `use_permit` with `preview` lists the options (free, or for honor). Permits marked "not in orbit" cannot be used on a space map (Odyssey).
- The trade permits come with the title and are not chosen.

| Permit (defName) | Min title | Needs | Cooldown | Honor to use on cooldown | Effect |
|---|---|---|---|---|---|
| `TradeSettlement`, `TradeCaravan` | Knight | - | - | - | Trade with Empire settlements and caravans |
| `TradeOrbital` | Baron | - | - | - | Trade with Empire orbital traders |
| `SteelDrop` | Acolyte | - | 45 days | 4 | Drop pod with 250 steel; usable on the world map |
| `FoodDrop` | Acolyte | - | 45 days | 4 | 20 packaged survival meals |
| `SilverDrop` | Knight | - | 45 days | 6 | 500 silver |
| `GlitterMedDrop` | Baron | - | 45 days | 8 | 5 glitterworld medicine |
| `CallLaborerTeam` | Acolyte | - | 60 days | 4 | 4 labourers work for 4 days; not in orbit |
| `CallLaborerGang` | Archon | `CallLaborerTeam` | 60 days | 8 | 8 labourers for 4 days; not in orbit |
| `CallMilitaryAidSmall` | Acolyte | - | 40 days | 4 | 4 troopers drop within 39.9 cells of the caller; not in orbit |
| `CallMilitaryAidLarge` | Praetor | - | 50 days | 6 | 4 janissaries |
| `CallMilitaryAidGrand` | Archon | `CallMilitaryAidLarge` | 60 days | 8 | 4 cataphracts |
| `CallOrbitalStrike` | Knight | - | 45 days | 6 | One blast (radius 7.9) inside a 2.9 radius target area within 44.9 cells, 120 ticks after the call; not in orbit |
| `CallOrbitalSalvo` | Praetor | `CallOrbitalStrike` | 60 days | 8 | Six blasts (radius 5.9) over a 7.9 radius area, 60 ticks apart |
| `CallTransportShuttle` | Knight | - | 40 days | 8 | A shuttle lands to carry pawns and cargo to another tile; usable from the world map; not in orbit |

Friendly fire applies to the aerodrone strikes and military aid fights like any allied force.

## 3. Psylink, psyfocus and neural heat

### Gaining psylink levels

| Route | Rule |
|---|---|
| Bestowing ceremony | Each title step raises the psylink to the title's maximum in the title table (novice 1 up to archon 6) |
| Psylink neuroformer (`PsychicAmplifier` item) | Using one adds one level, up to 6 |
| Anima tree linking | Only pawns with the Natural meditation focus (tribal childhood backstories). Each level needs 20 anima grass around the tree; the grass grows while such pawns meditate at the tree. Start with `start_ritual` `ritual: "animaLinking"`. Ritual quality is 20% with 1 participant up to 100% with 8 |
| After gaining a level | Psyfocus is set to 75% and a new psycast of that level is learned |

Artificial buildings near an anima tree reduce or stop grass growth; cutting the tree gives everyone on the map a bad thought.

### Psyfocus

| Rule | Value |
|---|---|
| Gain while meditating | 50% per day base (`MeditationFocusGain` 0.5), plus the strength of the focus object used |
| Band 0% to 25% | Can cast psycasts up to level 2; decays 3.5% per day |
| Band 25% to 50% | Up to level 4; decays 5.5% per day |
| Band 50% to 100% | Up to level 6; decays 7.5% per day |
| Cost | Each psycast spends the psyfocus in the table below |
| Target | Each psycaster has a desired psyfocus level; they meditate in meditation-scheduled hours, and in free time when below target |

Meditation focus types (a pawn can only use focus objects of its types):

| Type | Who has it | Typical focus objects |
|---|---|---|
| `Dignified` | Holders of a title that allows it (not freeholder) | Throne, grand throne |
| `Natural` | Tribal childhood backstory | Anima tree, nature shrines |
| `Artistic` | Anyone without a tribal childhood | Sculptures |
| `Morbid` | By trait or backstory | Graves, sarcophagi |
| `Minimal` | By trait (ascetic) | Plain walls |
| `Flame` | By trait (pyromaniac) | Campfire, torch, brazier |

Which traits and backstories unlock Morbid, Minimal and Flame are (unverified); `get_pawn` shows a pawn's focus types.

### Neural heat

| Psylink level | Heat limit | Heat recovery per second |
|---|---|---|
| 1 | 30 | 0.54 |
| 2 | 40 | 0.61 |
| 3 | 50 | 0.68 |
| 4 | 60 | 0.74 |
| 5 | 70 | 0.81 |
| 6 | 80 | 0.88 |

- Heat-costing psycasts add heat at once. With the limiter on (default), a cast that would exceed the limit is refused.
- With the limiter off the pawn can go over. From 100% of the limit the pawn is overloaded and accumulates `PsychicBreakdown`: +2 severity about every 2 hours at 100% to 133%, +4 at 133% to 166%, +6 at 166% to 200%, +8 at 200% and above, where the pawn is also put in psychic shock.
- `PsychicBreakdown` recovers 1 severity per day. Below 5: consciousness -25% and minor mental breaks about every 5 days. 5 to 10: consciousness -50%, minor and major breaks. 10 and above: consciousness capped at 10% (the pawn is down).
- Psychic sensitivity scales heat limit effects of gear (eltex apparel raises limit or recovery) and the duration of most debuff psycasts on the target. A psychically deaf target is immune to psycasts marked "psychic".

## 4. Psycasts

Heat is neural heat added. Psyfocus is the share spent. "x sens" means duration is multiplied by the target's psychic sensitivity. Goodwill is lost with the target's faction when the target is not hostile.

| Psycast (defName) | Level | Heat | Psyfocus | Range | Duration | Effect | Goodwill |
|---|---|---|---|---|---|---|---|
| `Painblock` | 1 | 8 | 2% | 24.9 | 120 s x sens | Pain x0.1 | - |
| `Stun` | 1 | 12 | 1% | 24.9 | 3 s x sens | Target cannot act | -15 |
| `Burden` | 1 | 8 | 1% | 29.9 | 20 s | Moving capped at 40% (scaled by sensitivity) | -15 |
| `SolarPinhole` | 1 | 0 | 8% | 24.9 | 5,000 s (5 days) | Light and warmth in a 14.9 radius; lets crops grow | - |
| `WordOfTrust` | 1 | 0 | 60% | touch | instant | Lowers a prisoner's recruit resistance | - |
| `Chunkskip` | 1 | 14 | 4% | 24.9 | instant | Pulls nearby rock chunks to the target point as cover | - |
| `BlindingPulse` | 2 | 20 | 1% | 24.9, radius 3.9 | 30 s | Sight x0.5 on everyone in the area | -15 |
| `EntropyDump` (neural heat dump) | 2 | 0 | 0 | 24.9 | 1,000 s (1 day) coma | Moves the caster's heat into an ally, who falls into a psychic coma | -15 |
| `Waterskip` | 2 | 25 | 1.5% | 24.9, radius 1.9 | instant | Douses fires and wets the area | - |
| `WordOfJoy` | 2 | 0 | 40% | touch | 5,000 s x sens (5 days) | `Joyfuzz`: mood bonus with a 20% capacity penalty (mood amount unverified) | -25 |
| `Beckon` | 3 | 20 | 1% | 19.9 | 8 s x sens | Target walks to the caster | - |
| `VertigoPulse` | 3 | 30 | 2% | 24.9, radius 3.9 | 20 s x sens | Targets stagger at random and vomit | -15 |
| `ChaosSkip` | 3 | 18 | 2% | 24.9 | instant | Teleports the target to a random nearby spot | -15 |
| `WordOfLove` | 3 | 0 | 50% | touch | 8,000 s (8 days) | Target becomes strongly attracted to a chosen pawn | - |
| `Skip` | 4 | 25 | 2% | 27.9 | instant | Teleports the target to a chosen spot within 27.9 cells | -15 |
| `Wallraise` | 4 | 35 | 2% | 24.9 | temporary | Raises a short line of temporary rock walls | - |
| `Smokepop` | 4 | 30 | 2% | 24.9 | temporary | Smoke cloud that blocks turret and ranged targeting | - |
| `Focus` | 4 | 15 | 3% | 27.9 | 60 s x sens | Sight, hearing and moving x1.3 | - |
| `WordOfSerenity` | 4 | 0 | 30% | touch | 246 s x sens coma | Ends the target's mental break; the target then sleeps in a psychic coma | - |
| `Berserk` | 5 | 40 | 4% | 19.9 | 15 s x sens | Target goes berserk and attacks anyone near | -75 |
| `Invisibility` | 5 | 45 | 3% | 19.9 | 15 s | Target cannot be seen or targeted | - |
| `Flashstorm` | 5 | 65 | 4% | 19.9, radius 13.9 | 164 s | Lightning strikes at random in the area; starts fires | -35 |
| `WordOfInspiration` | 5 | 0 | 80% | touch | instant | Gives the target a random inspiration | - |
| `Farskip` | 5 | 0 | 70% | radius 4.9 | 5 s warmup | Teleports the caster and pawns within 4.9 cells to an ally on another map or caravan | - |
| `BerserkPulse` | 6 | 65 | 6% | 14.9, radius 2.9 | 10 s x sens | Everyone in the area goes berserk | -75 |
| `ManhunterPulse` | 6 | 50 | 4% | 34.9, radius 27.9 | 60 s x sens | Animals in the area turn manhunter | -75 |
| `MassChaosSkip` | 6 | 40 | 3% | self, radius 7.9 | instant | Everyone around the caster is teleported at random | -5 |
| `BulletShield` (skipshield) | 6 | 65 | 4% | 24.9, radius 4.9 | 15 s | A bubble that stops incoming projectiles | - |
| `Neuroquake` | 6 | 0 | 50% | whole map except radius 5.9 | 12 s warmup | Everyone on the map outside the safe radius goes berserk; caster falls into a psychic coma for 4,800 s (4.8 days). Wider effects on factions are unverified | - |

The title ability `Speech` (throne speech) is not a psycast; see section 6.

Levels, heat, psyfocus, range, radius, duration, goodwill and the hediff or mental state applied are from the data. The plain-words effect of `Wallraise`, `Smokepop`, `Waterskip`, `Chunkskip`, `Farskip`, `Flashstorm`, `WordOfLove`, `WordOfInspiration`, `WordOfTrust` (how much resistance) and `Neuroquake` is summarised from the ability's name and effect class without reading every line (unverified in detail).

## 5. The Empire

- Faction defName `Empire`, label "shattered empire". Its currency for titles is honor.
- It is a permanent enemy of most NPC factions except the civil outlanders, and is not a permanent enemy of the player: goodwill moves as with other factions.
- Trading with it needs the trade permits (Knight for settlements and caravans, Baron for orbital). Tribute collectors are the exception.
- Tribute collector (`Empire_Caravan_TributeCollector`): pays in honor only. A prisoner is worth 3 honor; gold is worth 0.015 honor per unit (about 67 gold per honor). Honor goes to the pawn doing the trade.
- Accepting the deserter in the deserter intro quest makes the Empire hostile at once and a loyalty squad arrives.
- Using a hostile-effect psycast on an Empire pawn costs the goodwill in the psycast table.
- Empire arrivals will not land when the outdoor temperature is outside -40 to 45 C.
- Mech clusters and their condition-causer buildings are covered in `combat-threats.md`.

## 6. Ceremonies and quests

### Bestowing ceremony

1. The pawn's honor reaches the next title's cost. The game checks about every 37,500 ticks and offers a ceremony quest.
2. A bestower arrives by shuttle with guards and waits for up to 30,000 ticks (12 hours).
3. The titled pawn must go to the bestower (preferably near a throne) and take part; start it with `start_ritual` `ritual: "bestowing"`.
4. Quality: participants (15% at 1, 35% at 5, 50% at 10, 60% at 17) plus room impressiveness (20% at 50, 30% at 100, 40% at 170). Outcome gives spectators a memory for 6 days: -3 / -1 / +3 / +6. Quality also converts to bonus honor in the data (amount unverified).
5. The title is granted and the psylink raised whatever the outcome tier.

If the bestower gets heatstroke or hypothermia to 35% severity, or heavy gas exposure, the party leaves and the Empire's goodwill drops by 50. Keep the waiting area at a liveable temperature.

### Throne speech

- Praetor and above get the `Speech` ability. The noble speaks from their assigned throne to spectators.
- Quality: speaker's social impact up to +40%, participants up to +40% at 10, room impressiveness up to +20% at 120.
- Outcome memory for 8 days on listeners: -8 / -4 / +5 / +10. A bad speech is a real mood risk, so check `start_ritual` `preview` first.

### Hospitality quests (lodgers)

The Empire or others ask the colony to host nobles, prisoners, refugees or animals for a number of days, after which a shuttle collects them.

| Event | Result |
|---|---|
| A lodger is killed or destroyed | Quest fails; goodwill -5 (the -5 is the value on most of these signals in the quest script; some variants differ) |
| A lodger is arrested | Quest fails; goodwill -5 |
| A lodger is operated on against the rules (harmful surgery) | Quest fails; goodwill -5 |
| A lodger is enslaved, recruited away, or has a xenogerm absorbed | Quest fails; goodwill -5 |
| A lodger leaves the map or is left behind when the shuttle goes | Quest fails; goodwill -5 |
| A lodger turns wild | Removed from the quest; counts against it |
| The pickup shuttle is destroyed | Quest fails with a goodwill loss |
| The asking faction becomes hostile | Quest ends |
| Mood condition (some variants) | Lodgers must average above a stated mood threshold (30% to 40% by variant) or the bonus or the quest is lost |

- Lodgers are colony-controlled guests: they may have work restrictions, required room standards (a lodging noble is conceited and brings title requirements) and may not be drafted in some variants. The quest text states which; read it with `list_quests`.
- Send them on the shuttle when it lands: load them like a transporter (`load_transporters`).

### Other Royalty quests

| Quest | What happens | Note |
|---|---|---|
| Pawn lend | Some colonists leave on a shuttle for a number of days and come back | They are out of the colony; chosen pawns must board |
| Shuttle crash rescue | A crashed shuttle with injured Empire pawns; tend and guard them until pickup, usually with an enemy attack | Refusing it counts as refused charity under Ideology |
| Build monument | Build a given structure exactly, sometimes protect it for a time | Destroying it early fails the quest |
| Reward with threat | Accept an attack (raid, mech pods, a hunted joiner) in return for items | The threat size is in the quest text |
| Problem causers | A distant site holds a building causing a map condition (smoke, weather, psychic drone); destroy it by caravan | See `combat-threats.md` |
| Wimp and deserter intros | Early quests that introduce the Empire | The deserter path makes the Empire hostile |
| Decree | A conceited noble demands something | Ignoring it gives the standing thought `DecreeUnmet`; meeting it gives `DecreeMet`, failing gives `DecreeFailed` for 15 days (amounts via `get_def`) |
| Royal ascent | See section 8 | - |

## 7. Persona weapons

- Persona (bladelink) weapons bond to the first pawn who equips them, unless the weapon has the freewielder trait. Equipping asks for confirmation. A bonded weapon cannot be used by anyone else, and the bond lasts until the pawn dies.
- Each weapon has random traits:

| Trait (defName) | Effect |
|---|---|
| `PsychicSensitivityUpMajor` / `UpMinor` / `DownMinor` / `DownMajor` | Wielder's psychic sensitivity +40% / +20% / -15% / -30% |
| `ThoughtKind` / `ThoughtCalm` | Bonded pawn mood +6 / +3 |
| `ThoughtMuttering` / `ThoughtWailing` | Bonded pawn mood -3 / -6 |
| `OnKill_PsyfocusGain` | Kills restore psyfocus |
| `OnKill_ThoughtGood` / `OnKill_ThoughtBad` | Each kill: mood +6 / -3 for 3 days, stacking to 5 with diminishing value |
| `NeedKill` (kill thirst) | Mood -4 when the weapon has not killed for a while |
| `PsyfocusMeditationBonus` | Meditation psyfocus gain +10% |
| `NoPain` | Wielder feels no pain |
| `SpeedBoost` | Moving +15% |
| `HungerMaker` | Bonded pawn's hunger rate +50% |
| `NeuralHeatRecoveryGain` | Heat recovery +0.15 per second |
| `NeverBond` (freewielder) | Never bonds; anyone can use it |
| `Jealous` | Bonded pawn gets -15 for a day after using another weapon |

## 8. Royal ascent ending

- A pawn with the archon title can invite the Empire's stellarch (the quest text names the archon title; that no lower title works is unverified). He stays as a lodger with royal needs for the number of days the quest states; attacks during the stay are scripted with on and off periods.
- When his shuttle arrives, colonists who board leave with him and the game offers its ending. If he dies or the shuttle is destroyed the quest fails.
- The stellic crown and other tier 7 royal apparel are NPC-only requirements.

## What is left out

- Empire implants and prosthetics (the royal bionics list): use `search_defs` with `HediffDef`.
- Exact apparel item lists per title and the honor value of every tradeable.
- Per-quest reward tables: the quest text from `list_quests` states the reward.
- Mech clusters: `combat-threats.md`.
