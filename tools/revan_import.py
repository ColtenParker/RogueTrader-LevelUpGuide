"""Turn Revan619's companion sheet into builds/<companion>.txt files.

Usage (needs openpyxl): python revan_import.py <xlsx> <builds dir> <tab name>
Picks below the companion's join level are dropped. "A / B" becomes "A ~Or B".
Heroic act upgrades ("Daring Breach II") become U1..U4, plain stats become WS/BS/..., AP +1 rows are skipped.
"""
import re
import sys
import pathlib
import openpyxl

# companion -> (blueprint, title in the sheet, join level, Revan619 video id or "")
CHOSEN = {
    "Argenta": ("ec7f34b2ef6d4624af3e5024f4fc8e6e", "Sister Argenta - Retributor", 2, "eZzrLTTM7pg"),
    "Heinrix": ("", "Heinrix van Calox - Inquisition Interrogator", 4, ""),
    "Yrliet": ("", "Yrliet Lanaevyss - Outcast Ranger", 15, ""),
    "Ulfar": ("daaf3d6bae644af8a9128ea09044bb99", "Ulfar Thunderlung - Grey Hunter", 20, ""),
    "Marazhai": ("d2b74abcac1d497992e4cacd2fae1467", "Dracon Marazhai - Kabalite Assassin", 29, ""),
    "Stella": ("749a845097f94b0186c2a30db8ce620f", "Stella the Miraculist - Conduit of the Emperor", 4, "X-RbQXulIas"),
    "Kibellah": ("88d4190122cd4b6c9c91d7fef4066651", "Kibellah - Death Cult Executioner", 4, "tZfZmyXd6_A"),
    "Cassia": ("", "Cassia Orsellio - Novator", 4, "HrKPn_puhpg"),
    "Idira": ("", "Idira Tlass - Primaris-rogue Witch", 2, "zrssgpE51xI"),
    "Pasqal": ("", "Pasqal Haneumann - Dominus", 4, "y6JBd7Yn3GA"),
    "Eogunn": ("", "Eogunn Februs - Grand Manipulus", 15, ""),
}
STATS = {"weapon skill": "WS", "ballistic skill": "BS", "strength": "STR", "toughness": "TGH", "agility": "AGI",
         "intelligence": "INT", "perception": "PER", "willpower": "WIL", "fellowship": "FEL"}
SHORT = {"agl": "AGI", "agi": "AGI", "per": "PER", "int": "INT", "wil": "WIL", "fel": "FEL", "tgh": "TGH",
         "str": "STR", "ws": "WS", "bs": "BS", "tou": "TGH"}
# shortened or misspelt names in the sheet -> the game's names
RENAME = {"heavy armour prof": "Heavy Armour Proficiency", "power armour": "Power Armour Proficiency",
          "drukhari weapon prof": "Drukhari Weapon Proficiency", "chained sweep": "Chain Sweep",
          "none escape judgment": "None Escape Judgement"}
# levels where the game grants the archetype's own feature with no choice; the sheet lists them anyway
FIXED = {3, 16, 19}
ROMAN = {"I": 1, "II": 2, "III": 3, "IV": 4}


def stat(s):
    k = s.lower().strip()
    if k in STATS:
        return STATS[k]
    m = re.fullmatch(r"(?:characteristic )?training:? ?(.+)", k)
    if m:
        t = m[1].strip().rstrip(".")
        code = STATS.get(t) or SHORT.get(t[:3])
        if code:
            return "CT " + code
    return None


def one(raw, level):
    s = re.sub(r"\s+", " ", str(raw)).strip()
    if re.fullmatch(r"ap ?\+ ?1", s, re.I):
        return None
    s = re.sub(r"^Lore ([A-Z][a-z]+)$", r"Lore (\1)", s)
    s = s.replace("Demolitions", "Demolition")
    s = RENAME.get(s.lower(), s)
    s = re.sub(r"^AP ?\+ ?1 - ", "", s, flags=re.I)
    st = stat(s)
    if st:
        return st
    m = re.fullmatch(r"(.+?) (I|II|III|IV)", s)
    if m and level in (9, 15, 27, 35):
        return "U%d" % ROMAN[m[2]]
    return s


def pick(raw, level):
    alts = [a for a in (one(x, level) for x in str(raw).split(" / ")) if a]
    if not alts:
        return None
    return alts[0] + (" ~Or " + ", or ".join(alts[1:]) if len(alts) > 1 else "")


def blocks(ws):
    for row in ws.iter_rows():
        for c in row:
            if c.value == "Ability":
                for j in range(c.column + 1, c.column + 40):
                    t = ws.cell(c.row, j).value
                    if t and t != "Skill Options" and ws.cell(c.row + 2, j).value:
                        yield str(t).strip(), c.row, j


def read(ws, r, j):
    careers = [ws.cell(r + 2, j + k).value for k in (0, 3, 6)]
    levels = {}
    for col in (j, j + 3, j + 6):
        for rr in range(r + 3, r + 24):
            lab = ws.cell(rr, col).value
            m = re.fullmatch(r"Level (\d+) ?:", str(lab or "").strip())
            if m:
                levels[int(m[1])] = [ws.cell(rr, col + 1).value, ws.cell(rr, col + 2).value]
    return [str(c).replace("Blade Dancer", "Bladedancer") for c in careers if c], levels


def main():
    xlsx, out, tab = sys.argv[1:4]
    ws = openpyxl.load_workbook(xlsx, data_only=True)[tab]
    found = {t: (r, j) for t, r, j in blocks(ws)}
    for comp, (bp, title, join, vid) in CHOSEN.items():
        key = next(t for t in found if t.startswith(title))
        careers, levels = read(ws, *found[key])
        path = pathlib.Path(out) / f"{comp.lower()}.txt"
        if not bp:  # keep the blueprint of the existing file
            bp = re.search(r"^blueprint: (\w+)", path.read_text(encoding="utf-8"), re.M)[1]
        desc = str(ws.cell(found[key][0] + 1, found[key][1]).value or "").strip()
        lines = [f"companion: {comp}", f"blueprint: {bp}", "author: Revan619",
                 f"video: {key}", f"videoId: {vid}", "date: patch 1.7 (DLC 4)",
                 "careers: " + " > ".join(careers)]
        if desc and desc != "None":
            lines.append("note: " + desc.replace("\n", " "))
        for lv in sorted(levels):
            if lv <= join or lv == 3 or (lv in FIXED and "Overseer" not in careers):
                continue
            cells = [x for x in levels[lv] if x not in (None, "")]
            if lv == 4:  # the first cell is the fixed Firearm Mastery style feature
                cells = cells[-1:]
            ps = [p for p in (pick(x, lv) for x in cells) if p]
            if ps:
                lines.append(f"{lv}: " + " ; ".join(ps))
        path.write_text("\n".join(lines) + "\n", encoding="utf-8")
        print(comp, "<-", key, careers, len(levels), "levels")


if __name__ == "__main__":
    main()
