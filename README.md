# Level Up Guide for Rogue Trader

Shows which option to take at every level up for each companion, following a themed build per companion: cRPG Bro's YouTube builds for Abelard, Jae and Solomorne,
and Revan619's patch 1.7 builds for everyone else, chosen for which fits the character better.

On the level up screen of a companion:

- the build's pick carries the game's own "recommended" mark and is listed first in its group, after your favourites
- the pick, or the replacement the panel suggests, is already selected when you open the next unfilled slot. Click another option to change it; your own choice is never replaced
- archetypes used by the build are marked in the archetype list
- heroic act upgrades have no mark in the game, so their text starts with `[Guide's pick]`
- a small movable panel shows the current pick, the build author's "or take this" advice, and the next levels. **Full plan** lists the whole build

Moving to the next slot and confirming the level up stay with you, and nothing reaches the character until you confirm.
Because something is already selected, going back to the archetype list or another page early makes the game ask whether
to discard it. If a planned pick is not available, the panel says so and
offers another pick from the same build. The main character and mercenaries are left alone.

Options are in the mod manager window (Ctrl+F10): marks on/off, automatic selection on/off, panel on/off, panel size and position.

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

## Scripts

- `./test.sh` builds the mod and runs the checks that do not need the game running
- `./install.sh` builds the mod and copies it into the game's mod folder. Close the game first

To uninstall, delete `UnityModManager/LevelUpGuide` in the game's LocalLow folder.
