"""Turn Revan619's player character (Rogue Trader) builds into builds/pc-<id>.txt files.

Usage (needs openpyxl): python revan_pc_import.py <xlsx> <builds dir> [tab name]
CHOSEN lists the builds the mod offers. Picks are parsed the same way as revan_import.py does for companions.
"""
import pathlib
import re
import sys

import openpyxl

from pc_descriptions import ALTERNATIVES_PLAIN, DESCRIPTIONS, SHEET_PLAIN
from revan_import import FIXED, RENAME, pick

# shortened or misspelt names in the player character tab -> the game's names
RENAME.update({"blade in his hands": "Blade in His Hand",
               "one for the enemy, two for the traitors": "One for the Enemies, Two for the Traitors",
               "heavy armour": "Heavy Armour Proficiency", "power": "Power Armour Proficiency",
               "melee weapon spec": "Melee Weapon Specialist",
               "threfold thunder": "Threefold Thunder"})

TAB = "Rogue Trader 1.7 Builds (DLC4)"

# id -> (title in the sheet, Revan619 video id or ""). Chosen 2026-12-21: the builds Revan619 rates as the
# strongest or the most new-player friendly, with every starting archetype covered.
CHOSEN = {
    "trench-strategist": ("Trench Strategist", ""),
    "commissar-general": ("Commissar General", ""),
    "star-child": ("The Star Child", ""),
    "argenta-at-home": ("Argenta at Home", ""),
    "tax-man": ("The Tax Man", ""),
    "spells-and-shells": ("Spells & Shells", ""),
    "ecclesiarchy-hierophant": ("Ecclesiarchy Hierophant", ""),
    "navy-breacher": ("Imperial Navy Breacher", ""),
    "land-raider-redeemer": ("Land Raider Redeemer", ""),
    "lightning-assassin": ("Lightning Assassin", ""),
    "primaris-rogue-witch": ("Primaris-rogue Witch", ""),
    "revans-pyromancer": ("Revan's Pyromancer", ""),
    "arch-cardinal": ("Arch-Cardinal", ""),
    "fist-of-the-emperor": ("Fist of the Emperor", ""),
    "saints-bulwark": ("Saint", ""),
    # added 2026-12-30: the player build with a cyber-mastiff
    "judge-dreadd": ("Judge Dreadd", ""),
}

# (build, level) -> picks, where the sheet's pick cannot be taken and the sheet's own alternative is used instead
OVERRIDES = {
    # "Dual Weapon Spec / Shield Mastery": Dual-Weapon Combat is already taken at level 29
    ("navy-breacher", 34): "PER ; Shield Mastery",
}

# the sheet's wording -> the game's names
HOMEWORLDS = {"imperial": "Imperial World", "voidborn": "Voidborn", "death world": "Death World",
              "hive world": "Hive World", "forge world": "Forge World", "fortress world": "Fortress World",
              "imperial world": "Imperial World"}
ORIGINS = {"crimelord": "Crime Lord", "crime lord": "Crime Lord", "priest": "Ministorum Priest",
           "ministorum priest": "Ministorum Priest", "pyker": "Sanctioned Psyker", "sanctioned psyker": "Sanctioned Psyker",
           "navy officer": "Navy Officer", "noble": "Noble", "commissar": "Commissar", "arbitrator": "Arbitrator",
           "astra militarum commander": "Astra Militarum Commander"}
SUBCHOICES = {"locomotive systems": "Locomotion System", "subskin armour": "Subskin Armour"}


def split(text):
    """'Forge World (Subskin armour)' -> ('forge world', 'subskin armour')."""
    m = re.fullmatch(r"\s*(.+?)\s*(?:\((.+)\))?\s*", str(text or ""))
    return m[1].lower(), (m[2] or "").strip().lower()


def blocks(ws):
    for r in range(1, ws.max_row + 1):
        for j in range(2, ws.max_column + 1):
            if ws.cell(r, j + 10).value == "Starting Archetype" and ws.cell(r, j).value:
                yield re.sub(r"\s+", " ", str(ws.cell(r, j).value)).strip(), r, j


def read(ws, r, j):
    careers = [str(ws.cell(r + 3, j + k).value).replace("Blade Dancer", "Bladedancer") for k in (0, 3, 6)]
    levels = {}
    for col in (j, j + 3, j + 6):
        for rr in range(r + 4, r + 27):
            m = re.fullmatch(r"Level (\d+) ?:", str(ws.cell(rr, col).value or "").strip())
            if m:
                levels[int(m[1])] = [ws.cell(rr, col + 1).value, ws.cell(rr, col + 2).value]
    background = {k: ws.cell(r + 1, j + off).value for k, off in
                  (("homeworld", 1), ("origin", 4), ("triumph", 7), ("darkest", 9))}
    background["stats"] = ws.cell(r + 2, j + 1).value
    return careers, levels, background


def main():
    xlsx, out = sys.argv[1:3]
    ws = openpyxl.load_workbook(xlsx, data_only=True)[sys.argv[3] if len(sys.argv) > 3 else TAB]
    found = {t: (r, j) for t, r, j in blocks(ws)}
    for bid, (title, vid) in CHOSEN.items():
        key = next(t for t in found if t.startswith(title))
        careers, levels, bg = read(ws, *found[key])
        home, home_sub = split(bg["homeworld"])
        origin, origin_sub = split(bg["origin"])
        name, _, desc = key.partition(" - ")
        name = re.sub(r"\s*\(.*\)", "", name)  # "Commissar General (Sebastian Yarrick)" -> "Commissar General"
        lines = [f"player: {bid}", f"companion: {name.strip()}", "author: Revan619", f"video: {key}",
                 f"videoId: {vid}", "date: patch 1.7 (DLC 4)", "careers: " + " > ".join(careers),
                 f"homeworld: {HOMEWORLDS[home]}", f"origin: {ORIGINS[origin]}"]
        # Imperial World's choice is a characteristic, which the compiler does not track; the rest add talents.
        subs = [SUBCHOICES.get(s, s.title()) for s, base in ((home_sub, home), (origin_sub, origin))
                if s and not base.startswith("imperial")]
        if subs:
            lines.append("choices: " + " ; ".join(subs))
        background = f"{bg['homeworld']}, {bg['origin']}, {bg['triumph']}, {bg['darkest']}"
        lines.append(f"background: {background}")
        # what to pick in character creation, shown by the panel there, in the game's spelling
        shown = lambda base, sub: base + (f" ({SUBCHOICES.get(sub, sub.title())})" if sub else "")
        lines += [f"homeworldText: {shown(HOMEWORLDS[home], home_sub)}", f"originText: {shown(ORIGINS[origin], origin_sub)}",
                  f"triumph: {str(bg['triumph']).strip()}", f"darkest: {str(bg['darkest']).strip()}",
                  "stats: " + SHEET_PLAIN[bid]["stats"], "note: " + SHEET_PLAIN[bid]["note"],
                  # the sheet's own wording, kept for reference; the mod shows the plain versions above
                  "sheetStats: " + " ".join(str(bg["stats"] or "").split()), "sheetNote: " + desc.strip()]
        about = DESCRIPTIONS[bid]  # this mod's own description, see pc_descriptions.py
        lines += [f"{key}: {about[key]}" for key in ("tagline", "plays", "compare", "range", "roles", "psyker", "level")]
        for lv in sorted(levels):
            # level 1 (the archetype's first rank) has no choice; it is granted with the archetype
            if lv <= 1 or lv == 3 or (lv in FIXED and "Overseer" not in careers):
                continue
            cells = [x for x in levels[lv] if x not in (None, "")]
            if lv == 4:  # the first cell is the fixed Firearm Mastery style feature
                cells = cells[-1:]
            ps = [p for p in (pick(x, lv) for x in cells) if p]
            if (bid, lv) in OVERRIDES:
                lines.append(f"{lv}: {OVERRIDES[bid, lv]}")
            elif ps:
                line = " ; ".join(ps)
                for short, plain in ALTERNATIVES_PLAIN.items():
                    line = line.replace(short, plain)
                lines.append(f"{lv}: {line}")
        path = pathlib.Path(out) / f"pc-{bid}.txt"
        path.write_text("\n".join(lines) + "\n", encoding="utf-8")
        print(bid, "<-", key[:60], careers, len(levels), "levels")


if __name__ == "__main__":
    main()
