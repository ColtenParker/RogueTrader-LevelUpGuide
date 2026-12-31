"""Import the "End of Act suggestion" gear tables of Revan619's sheet into gear/<build>.txt, one file per builds/<build>.txt.

Usage: python -X utf8 tools/gear_import.py <sheet.xlsx> builds gear      (then ./compile-gear.sh)

Abelard, Jae and Solomorne follow cRPG Bro's videos. Their files are written by hand; this tool only refreshes the lines
that start with "*", which fill the slots his videos leave open with the closest version on Revan619's sheet.

Gear file format:
    author / source: who the gear list is from; fill: where the "*" lines come from
    <slot> <act>: Item / Other item      act is 1 to 4, or "alt" for the sheet's "Alternative option" column
    *<slot> <act>: ...                   not from the build's own source
    An entry in "quotes" is advice that names no single item; "Item ~ note" carries a note.
"""
import pathlib
import re
import sys

import openpyxl

TABS = ["Companion 1.7 Builds (DLC4)", "Rogue Trader 1.7 Builds (DLC4)"]
FILL = {"abelard": "Abelard the Defender", "jae": "Jae the Technician",
        "solomorne": "Solomorne Anthar - Cyber-Master Leashmaster"}
SLOTS = {"helm": "helm", "armour": "armour", "cloak": "cloak", "neck": "neck", "accessory 1": "acc1",
         "accessory 2": "acc2", "gloves": "gloves", "boots": "boots", "weapon set 1": "set1", "weapon set 2": "set2",
         "pet protocol": "pet"}
AUGMENTS = ["optical", "somatic", "cortical", "sinistral", "dextral", "musculoskeletal"]
ORDER = ["helm", "armour", "cloak", "neck", "acc1", "acc2", "gloves", "boots", "set1main", "set1off", "set2main",
         "set2off", "pet", *AUGMENTS]
ACTS = ["1", "2", "3", "4", "alt"]

# Typos and shortened names on the sheet -> the game's names. Keys are compared by norm().
RENAME = {
    "Aeldari Flow": "Elder Flow", "Black Ring of the inquisition": "Black Signet of the Inquisition",
    "Blooddrinker": "Blood Drinker", "Portable Cogitation": "Portable Cogitator",
    "Prcecint Vox-Relay": "Precinct Vox-Relay", "Saint Cognacius's Scriptures": "Saint Cognatius's Scriptures",
    "Saint Cognatius's Scriuptures": "Saint Cognatius's Scriptures", "Seal of the Purifyer": "Seal of the Purifier",
    "Breacher Armour": "Breacher's Armour", "Ceramite Storm Trooper": "Ceramite Storm Trooper Carapace",
    "Death World Enforcer Light Carapace": "Death World Origin Enforcer Light Carapace",
    "Death World Enforcer's Light Carapace": "Death World Origin Enforcer Light Carapace",
    "Death World Light Flak Armour": "Death World Origin Light Flak Armour",
    "Fortress World Tempestus Carapace": "Fortress World Origin Tempestus Carapace",
    "Hunter-Father's Armour": "The Hunter-Father's Armour", "Psyker's Breatplate": "Psyker's Breastplate",
    "War World Flak Chestplate": "War World Origin Flak Chestplate", "Warrior's Armour": "Warrior Armour",
    "Heavy Breacher Boots": "Heavy Breacher's Boots", "Sharpshooter's Boots": "Sharpshooter Boots",
    "Warmonger's Boots": "Warmonger Boots", "High Spinner's Cloak": "High Spinner Cloak",
    "Hand of Avolius": "The Hand of Avolius", "Inevietable Demise": "Inevitable Demise",
    "Analyst Helmet": "Analyst's Helmet", "Gunslinger's Helm": "Gunslinger's Helmet",
    "Self-Calibrating Helm": "Self-Calibrating Helmet", "Amulet of Sundered Kin": "Amulet of the Sundered Kin",
    "Amulet of indomitable": "Amulet of the Indomitable Spirit", "Chartist Pendant": "Chartist's Pendant",
    "Dog Tags": "Dog Tag", "Matyr's Reliquary": "Martyr's Reliquary", "Ruby Splash Necklace": "Ruby Splash",
    "Vial of Falstow": "The Vial of Falstow", "Blooddrinker Staff": "Blood Drinker Staff",
    "Earth Breaker": "Earthbreaker", "Emergency Cutter": "Heavy Emergency Cutter",
    "LD-Pattern Well-Maintained Heavy Rock Saw": "Well-Maintained Heavy Rock Saw", "Longlas": "Long-las", "Typhoon": "Astartes Typhoon Bolter",
    "Ancient Plasma Gun": "Ancient Plasma Rifle", "Hemo Filter": "Adaptive Hemo-Filter",
    "Holo-Ocular": "Cerebral Holo-Ocular", "Ballistic calculator can kill allies": "Ballistic Calculator ~ can kill allies",
}
# Entries that describe a kind of item, or that match no item of that slot: shown as text, never marked as BIS.
TEXT = {"any power armour", "power armour", "psy helms", "psy rating helms", "any end game two hander", "psyker staff",
        "rock saws", "malpain shroud cloak", "shield", "one star power armour", "abyssal gloves",
        "sol pattern chainsword", "sol pattern elite power sword", "artificer power armour"}


def norm(s):
    s = s.lower().replace("’", "'").replace("‘", "'").replace("armor", "armour").replace("'", "")
    return re.sub(r"[^a-z0-9]+", " ", s).strip()


RENAMES = {norm(k): v for k, v in RENAME.items()}


def entry(raw):
    s = re.sub(r"\s+", " ", raw.replace("’", "'")).strip()
    note = ""
    m = re.fullmatch(r"(.+?) \((.+)\)", s) or re.fullmatch(r"(Bead of Might) ((?:requires|if) .+)", s, re.I)
    if m:
        s, note = m[1].strip(), m[2].strip()
    if norm(s) in TEXT:
        return f'"{s}"'
    return RENAMES.get(norm(s), s) + (f" ~ {note}" if note else "")


def split(cell):
    return [entry(p) for p in re.split(r" */ *|\n| \+ ", str(cell)) if norm(p)]


def tables(wb):
    """(title, archetypes, header cell) of every gear table."""
    for tab in TABS:
        ws = wb[tab]
        for row in ws.iter_rows():
            for c in row:
                if str(c.value).strip().lower() != "end of act suggestion":
                    continue
                left, title = c.column - 10, ""
                for up in range(1, 6):
                    v = ws.cell(c.row - up, left).value if c.row > up else None
                    if v and str(v).strip() != "Build code":
                        title = str(v).strip()
                careers = [str(ws.cell(c.row - 1, left + i).value or "").strip() for i in (0, 3, 6)]
                yield title, careers, ws, c


def read(ws, head):
    out, slot, part, augment = {}, None, 0, False
    for dr in range(1, 20):
        row = [ws.cell(head.row + dr, head.column + i).value for i in range(6)]
        label = norm(str(row[0] or ""))
        if label == "optical insertion":
            augment = True
            continue
        if augment and label not in SLOTS:
            if not any(row):
                break
            for name, v in zip(AUGMENTS, row):  # one column per insertion; later rows are the later acts' versions
                got = out.setdefault((name, "alt"), [])
                got += [e for e in (split(v) if v else []) if e not in got]
            continue
        if label:
            if label not in SLOTS:
                break
            slot, part = SLOTS[label], 0
        elif not any(row):
            continue
        else:
            part += 1
        if slot is None:
            continue
        key = slot
        if slot.startswith("set"):
            key = slot + ("main" if part == 0 else "off")
        for act, v in zip(ACTS, row[1:]):
            if v:
                got = out.setdefault((key, act), [])
                got += [e for e in split(v) if e not in got]
    return {k: v for k, v in out.items() if v}


def lines(gear, star=""):
    return [f"{star}{s} {a}: " + " / ".join(gear[s, a]) for s in ORDER for a in ACTS if (s, a) in gear]


def main():
    sheet, builds, out = sys.argv[1], pathlib.Path(sys.argv[2]), pathlib.Path(sys.argv[3])
    found = list(tables(openpyxl.load_workbook(sheet)))
    for path in sorted(builds.glob("*.txt")):
        name, target = path.stem, out / path.name
        title = re.search(r"^video: (.*)$", path.read_text(encoding="utf-8"), re.M)[1]
        want = norm(FILL.get(name, title))
        hits = [t for t in found if norm(t[0]).startswith(want)] or [t for t in found if t[0] and want.startswith(norm(t[0]))]
        assert len(hits) == 1, f"{name}: {title!r} -> {[h[0] for h in hits]}"
        sheet_title, careers, ws, head = hits[0]
        gear = read(ws, head)
        if name in FILL:
            own = [x for x in target.read_text(encoding="utf-8").splitlines() if x and x[0] != "*" and x[:5] != "fill:"]
            taken = {tuple(k) for x in own if len(k := x.split(":")[0].split()) == 2}
            # A weapon set belongs together: never put another build's off-hand next to the video's main weapon.
            sets = {(s[:4], a) for s, a in taken if s.startswith("set")}
            rest = {k: v for k, v in gear.items() if k not in taken and (k[0][:4], k[1]) not in sets}
            text = own + [f"fill: Revan619's {sheet_title}"] + lines(rest, "*")
        else:
            text = ["author: Revan619", f"source: {sheet_title}"] + lines(gear)
        target.write_text("\n".join(text) + "\n", encoding="utf-8")
        print(f"{name:<28} {len(text):>3} lines  {sheet_title[:50]}  {careers}")


if __name__ == "__main__":
    main()
