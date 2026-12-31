# Level Up Guide for Rogue Trader

Shows which option to take at every level up for each companion, following a themed build per companion: cRPG Bro's YouTube builds for Abelard, Jae and Solomorne,
and Revan619's patch 1.7 builds for everyone else, chosen for which fits the character better.
Since 2.0.0 it also guides your own character (the Rogue Trader) with one of 16 builds you choose.

On the level up screen of a companion, or of your character once you chose a build:

- the build's pick carries the game's own "recommended" mark and is listed first in its group, after your favourites
- the pick, or the replacement the panel suggests, is already selected when you open the next unfilled slot. Click another option to change it; your own choice is never replaced
- archetypes used by the build are marked in the archetype list
- heroic act upgrades have no mark in the game, so their text starts with `[Guide's pick]`
- a small movable panel shows the current pick, the build author's "or take this" advice, and the next levels. **Full plan** lists the whole build

Moving to the next slot and confirming the level up stay with you, and nothing reaches the character until you confirm.
Because something is already selected, going back to the archetype list or another page early makes the game ask whether
to discard it. If a planned pick is not available, the panel says so and
offers another pick from the same build. Mercenaries are left alone.

Options are in the mod manager window (Ctrl+F10): marks on/off, automatic selection on/off, panel on/off, panel size and position,
and the build for your character.

## Gear guide

**New in 3.0.0 and not yet tested in the game.** Make a manual save before you use its equip buttons.

Since 3.0.0 the mod also says which gear suits each character, based on the build they follow. It covers your character
(once you chose a build) and every companion you recruited, including those left on the ship.

- **Item tooltips** end with a line per character the item is good for: `BIS Act 2` when it is on the build's gear list, or its
  score next to the worn item's. If someone cannot wear it yet, the line says why.
- **Item icons** in the inventory, loot windows, vendors and cargo get a gold diamond for BIS or a green arrow for an upgrade.
  Only items someone can wear now are marked.
- **A message** appears when you pick up something a character wants, or send it to cargo. The item still goes.
- **The gear plan** on the inventory screen (a small "Gear" bar until you click **Show**) lists what the build wants per slot
  and act, and whether you have it.
  - **Equip best** puts on this act's listed items first, then the highest scores. It only uses the shared inventory and never
    takes anything another character wears. The panel shows each change before you click.
  - **Unequip all** clears the character you are viewing. Quick slots, implants and pet gear stay.
  - **Stat weights** shows what each stat is worth for the build. You can change them, and reset them.

Each part can be turned off in the mod manager window (Ctrl+F10).

**What the score cannot tell you:** it adds up the bonuses that always apply. Many items are worn for a special effect
instead, and those effects are not scored; the tooltip says so. That is why a worn helmet, cloak, neck item, accessory, gloves
or boots with such an effect is only replaced by a listed item. The starting weights are this mod's own estimate from
what each build raises, not the build author's.

The gear lists are Revan619's "End of Act suggestion" tables. Abelard, Jae and Solomorne use the items cRPG Bro names in
their videos; slots he leaves open are filled from Revan619's closest version and marked `*`.

## Voidship gear

**New in 3.1.0 and not yet tested in the game.** Make a manual save before you use its equip button.

On the voidship screen, click **Show** on the small "Gear" bar and choose a ship style: Broadside, Lance, Torpedo and bombers, or
Ram. The choice is kept per playthrough. From then on ship parts get the same tooltip line, icon marks and messages as
character gear, and the panel lists what each place on the ship should hold.

- **Most fights / Aeldari and Drukhari** switches the plan. Against those two, Revan619 swaps to kinetic macro-cannons with
  flak ammo, which ignores dodge.
- **Equip best** installs the plan from your inventory. It is off during combat, and the panel shows each change first.
- An arsenal that would do nothing on your ship, such as a fighter deck without torpedo tubes, is not marked or installed.
- **Stat weights** works as it does for characters, with separate weights per style.

BIS parts follow Revan619's advice in his [space combat guide](https://www.youtube.com/watch?v=HwNPaWBbQ1s). Some he names; for
others he describes the kind, such as blast shields or fighters, and the list holds the parts of that kind. Parts marked `*`
are this mod's own additions that fit his advice: the other strong long-range plasma batteries and kinetic macro-cannons. He shows
one mixed loadout, not one per style, and names no act, so each style lists only his parts that suit it. He advises against
ramming, so the Ram style is almost all score. Prow weapons, armour plating and engines have no list either. The
weights are this mod's own estimate.

## Your character's build

Starting a new game: during character creation the panel lists the builds. Choose one and it shows what to pick in each
step (homeworld, origin and its sub-choice, moment of triumph, darkest hour, archetype, characteristics). The build is
kept for the game you create, and only for it: leaving character creation any other way drops the choice.

In a game already running: open your character's level up screen, and the panel lists the builds that match the
archetypes your character already has. Click one to follow it. The choice is kept per playthrough, and **Change** in the
panel (or the list in the mod manager window) switches it. After choosing, click the slot again to see the marks.
**No build** turns the list off for that playthrough; a build can still be chosen in the mod manager window.

Each build in the list has a one-line description; click it to read how it plays, how it differs from the build it is
most like, and what to pick in character creation, then **Choose this build**. **Help me choose** asks four questions
(where you fight, your job in the party, psychic powers, how well you know the game) and puts the best fits first.
The descriptions and quiz tags are this mod's own, written from each build's picks (`tools/pc_descriptions.py`);
Revan619's own note is shown too.
Builds that need a DLC that is not active in your game (for an archetype or for the origin, such as the Arbitrator)
are not listed.

All 16 are Revan619's patch 1.7 builds, picked from the 71 on the sheet's "Rogue Trader 1.7 Builds (DLC4)" tab: the ones
Revan619 rates as the strongest or the most new-player friendly, with every starting archetype covered, plus
Judge Dreadd for playing with a cyber-mastiff (Overseer, needs the Lex Imperialis DLC). The level up guide starts at level 2;
level 1 is the archetype's first rank, which has no choice.
A build only fits a character whose archetypes match it, so choose one before your first level up, or one that matches.

| Starting archetype | Builds |
|---|---|
| Officer | Trench Strategist, Commissar General |
| Soldier | The Star Child, Argenta at Home, The Tax Man, Spells & Shells, Ecclesiarchy Hierophant, Judge Dreadd |
| Warrior | Imperial Navy Breacher, Land Raider Redeemer |
| Operative | Lightning Assassin, Primaris-rogue Witch |
| Bladedancer | Revan's Pyromancer, Arch-Cardinal |
| Zealot | Fist of the Emperor, Saint's Bulwark |

Where the sheet shortened or misspelt a name it was spelt out. At Imperial Navy Breacher's level 34 the sheet's "Dual Weapon Spec"
is already taken at level 29, so the listed alternative, Shield Mastery, is used.

## Builds

| Companion | Build by | Archetypes | Build | Version | Not from the source |
|---|---|---|---|---|---|
| Abelard | cRPG Bro | Warrior > Arch-Militant > Exemplar | [Updated Abelard 1H & Shield Damage/Tank God Build](https://youtu.be/DSighxAc1fo) | 2026-07-18 | 0 of 86 |
| Argenta | Revan619 | Soldier > Arch-Militant > Exemplar | [Sister Argenta - Retributor (Highest Burst Damage build in the game)](https://youtu.be/eZzrLTTM7pg) | patch 1.7 (DLC 4) | 0 of 85 |
| Cassia | Revan619 | Officer > Grand Strategist > Exemplar | [Cassia Orsellio - Novator (Alpha strike supreme)](https://youtu.be/HrKPn_puhpg) | patch 1.7 (DLC 4) | 0 of 83 |
| Eogunn | Revan619 | Officer > Grand Strategist > Exemplar | Eogunn Februs - Grand Manipulus (spreadsheet) | patch 1.7 (DLC 4) | 0 of 63 |
| Heinrix | Revan619 | Warrior > Executioner > Exemplar | Heinrix van Calox - Inquisition Interrogator (spreadsheet) | patch 1.7 (DLC 4) | 0 of 82 |
| Idira | Revan619 | Operative > Overseer > Exemplar | [Idira Tlass - Primaris-rogue Witch](https://youtu.be/zrssgpE51xI) | patch 1.7 (DLC 4) | 0 of 86 |
| Jae | cRPG Bro | Officer > Overseer > Exemplar | [Updated Jae Dual Pistols Eaglemancer Build](https://youtu.be/16k2wE4zDF0) | 2026-07-21 | 0 of 64 |
| Kibellah | Revan619 | Bladedancer > Executioner > Exemplar | [Kibellah - Death Cult Executioner](https://youtu.be/tZfZmyXd6_A) | patch 1.7 (DLC 4) | 0 of 82 |
| Marazhai | Revan619 | Warrior > Assassin > Exemplar | Dracon Marazhai - Kabalite Assassin (spreadsheet) | patch 1.7 (DLC 4) | 0 of 44 |
| Pasqal | Revan619 | Operative > Bounty Hunter > Exemplar | [Pasqal Haneumann - Dominus (Plasma battery)](https://youtu.be/y6JBd7Yn3GA) | patch 1.7 (DLC 4) | 0 of 83 |
| Solomorne | cRPG Bro | Soldier > Overseer > Exemplar | [Solomorne & Glaito Dual 2H Shotguns Houndmaster Build](https://youtu.be/XqJjYXadxC0) | 2026-07-05 | 0 of 60 |
| Stella | Revan619 | Zealot > Arch-Militant > Exemplar | [Stella the Miraculist - Conduit of the Emperor](https://youtu.be/X-RbQXulIas) | patch 1.7 (DLC 4) | 0 of 84 |
| Ulfar | Revan619 | Soldier > Arch-Militant > Exemplar | Ulfar Thunderlung - Grey Hunter (Typhoon Bolter) (spreadsheet) | patch 1.7 (DLC 4) | 0 of 61 |
| Yrliet | Revan619 | Operative > Bounty Hunter > Exemplar | Yrliet Lanaevyss - Outcast Ranger (spreadsheet) | patch 1.7 (DLC 4) | 0 of 62 |

Every build covers the companion's join level to 54 (level 55 has no choice).

- **cRPG Bro** builds come from his videos' captions, checked line by line against them. Picks marked `*` stand in
  where his pick does not work in the current game (removed, already owned, maxed or not offered) or he names none.
- **Revan619** builds come from his free spreadsheet, [Revan619's Community Rogue Trader Unfair Builds](https://docs.google.com/spreadsheets/d/1rskX4sYcNm6Wqt4rtm8EQqRR4__yrEuxCEzjwoKlHOY),
  tab "Companion 1.7 Builds (DLC4)". Where a build links a video, it is his guide for that companion; the picks themselves
  come from the spreadsheet. A few names he shortened were spelt out, and where a skill he lists is already maxed, his
  own listed alternative is used. His other versions of each companion
  (for example Ulfar as a Long Fang, Stella as Shield of Faith, Idira as a Chaos Witch) are in the same tab.

Several builds use DLC archetypes and talents (for example Overseer, Executioner, Bounty Hunter, Zealot and Stella herself).
Without the DLC the panel says so when you reach that archetype.

## Changing a build

Edit `builds/<companion>.txt`, then run `./compile.sh <blueprints.pkl>` and `./install.sh`.

- `12: TGH ; Carouse ~Or Medicae` means level 12, two picks, and a note on the second one
- `author: Revan619` names who made the build (default cRPG Bro)
- `*Name` marks a pick that is not from the build's source
- `WS BS STR TGH AGI INT PER WIL FEL` are characteristics, `CT WS` is Characteristic Training, `U1` to `U4` are heroic act upgrades

The compiler replays each companion level by level with the game's own data. It refuses a build with a misspelt name, a
pick the slot does not offer, a skill over its cap, a missing talent prerequisite, or an empty slot. Characteristic
score requirements are not checked there, but the game checks them live.

After a game patch, create the pickle again:
`python -I tools/extract_blueprints.py "<game>/Modding/WhRtModificationTemplate.tar" blueprints.pkl`

## Re-importing Revan619's builds

Download the sheet as .xlsx (File > Download), then, with `openpyxl` installed:

```
python tools/revan_import.py <sheet.xlsx> builds "Companion 1.7 Builds (DLC4)"
python -X utf8 tools/fix_caps.py <blueprints.pkl> builds/heinrix.txt builds/yrliet.txt
./compile.sh <blueprints.pkl>
```

`CHOSEN` at the top of `revan_import.py` says which of his versions each companion uses; change a title there to switch.
The import overwrites the files of those companions only.

Player character builds come from the other tab, and `CHOSEN` in `revan_pc_import.py` lists the 16 offered:

```
python tools/revan_pc_import.py <sheet.xlsx> builds
./compile.sh <blueprints.pkl>
```

A player build file has `player: <id>`, `homeworld:`, `origin:` and `choices:` (Forge World implant, psyker discipline,
Arbitrator type) instead of `blueprint:`. The compiler starts it from those character creation choices.

## Gear lists

`gear/<build>.txt` holds each build's list; the format is described at the top of `tools/gear_import.py`.

```
python -X utf8 tools/gear_import.py <sheet.xlsx> builds gear
./compile-gear.sh <blueprints.pkl>
```

The import overwrites the lists, except the lines without `*` in `abelard.txt`, `jae.txt` and `solomorne.txt`, which come from
the videos. `gear/ship.txt` is the voidship's list, with the time in the video for each line. The compiler refuses a name the game does not have in that slot, and reads every item's stats from the game's data.

## Scripts

- `./test.sh` builds the mod and runs the checks that do not need the game running
- `./install.sh` builds the mod and copies it into the game's mod folder. Close the game first

To uninstall, delete `UnityModManager/LevelUpGuide` in the game's LocalLow folder.

## License

The code and tools are MIT licensed (see `LICENSE`). The build picks and gear lists in `builds/`, `gear/` and `src/Data/` are the work
of Revan619 and cRPG Bro and belong to them; the license covers the code only.
