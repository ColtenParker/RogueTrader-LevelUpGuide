"""Compile gear/*.txt into src/Data/gear.json: each build's BIS list, and the scored stats of every item. gear/ship.txt is
the voidship's, see compile_ship.py.

Usage: python -X utf8 tools/compile_gear.py <blueprints.pkl> <enGB.json> gear src/Data/builds.json src/Data/gear.json

Refuses an item name the game does not have in that slot. Stats are read from the item's blueprint and the facts it
gives its wearer. Only bonuses that always apply are scored; anything conditional marks the item as having a special
effect, which the mod says instead of guessing a value.
"""
import collections
import difflib
import json
import pathlib
import re
import sys

from compile_builds import Game, ref, typ
from compile_ship import compile_ship
from gear_import import AUGMENTS, norm

KINDS = {"BlueprintItemEquipmentHead": "helm", "BlueprintItemArmor": "armour", "BlueprintItemEquipmentShoulders": "cloak",
         "BlueprintItemEquipmentNeck": "neck", "BlueprintItemEquipmentRing": "acc", "BlueprintItemEquipmentGloves": "gloves",
         "BlueprintItemEquipmentFeet": "boots", "BlueprintItemWeapon": "weapon", "BlueprintItemShield": "shield",
         "BlueprintItemEquipmentPetProtocol": "pet", "BlueprintItemAugment": "augment"}
STATS = {"WeaponSkill": "WS", "BallisticSkill": "BS", "Strength": "STR", "Toughness": "TGH", "Agility": "AGI",
         "Intelligence": "INT", "Perception": "PER", "Willpower": "WIL", "Fellowship": "FEL"}
SKILLS = ["Athletics", "Awareness", "Carouse", "Persuasion", "Demolition", "Coercion", "Medicae", "LoreXenos", "LoreWarp",
          "LoreImperium", "TechUse", "Commerce", "Logic"]
STAT_KEYS = {**{"Warhammer" + k: v for k, v in STATS.items()}, **{"Skill" + s: s for s in SKILLS},
             "PsyRating": "PsyRating", "HitPoints": "Wounds", "Resolve": "Resolve", "WarhammerInitialAPBlue": "MP",
             "WarhammerInitialAPYellow": "AP"}
# component -> {field: stat}. Any other non-zero numeric field makes the item "special".
FIELDS = {
    "WarhammerArmorBonus": {"BonusAbsorptionValue": "Armour", "BonusDeflectionValue": "Deflection"},
    "WarhammerParryChanceModifierDefender": {"ParryChance": "Parry"},
    "WarhammerDodgeChanceModifierDefender": {"DodgeChance": "Dodge"},
    "WarhammerHitChanceModifierInitiator": {"HitChance": "HitChance", "RighteousFuryChance": "CritChance"},
    "WarhammerWeaponStatsModifierInitiator": {"Penetration": "Penetration", "AdditionalHitChance": "HitChance"},
    "WarhammerDamageModifierInitiator": {"PercentDamageModifier": "DamagePercent"},
    "WarhammerCriticalDamageModifierInitiator": {"PercentCriticalDamageModifier": "CritDamage"},
}
# Components that only support others or describe them.
SILENT = {"UIPropertiesComponent", "PropertyCalculatorComponent", "RecalculateOnStatChange", "RecalculateOnFactsChange",
          "RecalculateOnEquipmentChange", "OverrideAbilityFxSettings", "AddStringToFactName", "AddStringToFactDescription"}
# Common weapon traits, printed on the weapon's own card.
WEAPON_SILENT = {"OverpenetrationModifierInitiator"}
PSYKERS = {"idira", "heinrix"}


def shared(v):
    """A constant, or None when the value is worked out during play."""
    if v is None:
        return 0
    if isinstance(v, (int, float)) and not isinstance(v, bool):
        return v
    if isinstance(v, dict) and "ValueType" in v:
        return v.get("Value", 0) if v["ValueType"] == "Simple" else None
    return None


def constant_properties(components):
    """Named values that are plain constants."""
    out = {}
    for c in components:
        if typ(c) != "PropertyCalculatorComponent":
            continue
        getters = (c.get("Value") or {}).get("Getters") or []
        if len(getters) == 1 and typ(getters[0]) == "ContextValueGetter":
            v = shared(getters[0].get("Value"))
            if v is not None:
                out[c.get("Name")] = v
    return out


def restricted(c, weapon):
    getters = (((c.get("Restrictions") or c.get("m_Restrictions") or {}).get("Property") or {}).get("Getters")) or []
    if weapon and all(typ(g) == "CheckAbilityWeaponIsSourceOfFactGetter" for g in getters):
        return False
    return bool(getters)


def fact_stats(game, guid, weapon, stats, seen):
    """Adds the fact's constant bonuses to stats; returns True when it also does something that is not scored."""
    if guid in seen or guid not in game.bp:
        return False
    seen.add(guid)
    special, components = False, game.bp[guid].get("Components", [])
    constants = constant_properties(components)

    def value(v):
        if isinstance(v, dict) and str(v.get("ValueType", "")).endswith("NamedProperty"):
            return constants.get(v.get("PropertyName"))
        return shared(v)

    for c in components:
        t = typ(c)
        if c.get("m_Flags") == "Disabled" or t in SILENT or (weapon and t in WEAPON_SILENT):
            continue
        if t == "AddFacts":
            for f in c.get("m_Facts", []):
                special |= fact_stats(game, ref(f), weapon, stats, seen)
        elif t in ("AddStatBonus", "AddContextStatBonus"):
            key, v = STAT_KEYS.get(c.get("Stat")), value(c.get("Value"))
            if key is None or v is None or restricted(c, weapon) or c.get("IsPercentModifier"):
                special = True
            else:
                stats[key] += v * (c.get("Multiplier") or 1)
        elif t in FIELDS:
            if restricted(c, weapon):
                special = True
                continue
            for field, v in c.items():
                if not (isinstance(v, dict) and "ValueType" in v) or field.startswith("ParryChanceMultiplier"):
                    continue
                n = value(v)
                if n == 0 or (v.get("Enabled") is False):
                    continue
                if n is None or field not in FIELDS[t]:
                    special = True
                else:
                    stats[FIELDS[t][field]] += n
        else:
            special = True
    return special


def item_entry(game, guid, kind, b):
    stats, special, seen = collections.Counter(), False, set()
    weapon = kind == "weapon"
    for c in b.get("Components", []):
        t = typ(c)
        if t == "AddFactToEquipmentWielder":
            special |= fact_stats(game, ref(c.get("m_Fact")), weapon, stats, seen)
        elif t in ("AddStatBonus",):
            stats[STAT_KEYS[c["Stat"]]] += c["Value"]
        elif t in ("StackingUnitProperty", "ContextStackingUnitProperty", "OverrideOverpenetrationFactor"):
            special = True
    entry = {"n": game.loc(b.get("m_DisplayName")), "k": kind}
    if kind in ("armour", "shield"):
        t = game.bp.get(ref(b.get("m_Type")), {}) if kind == "armour" else {}
        if kind == "armour":
            stats["Armour"] += b["m_DamageAbsorption"] if b.get("m_OverrideDamageAbsorption") else t.get("m_DamageAbsorption", 0)
            stats["Deflection"] += b["m_DamageDeflection"] if b.get("m_OverrideDamageDeflection") else t.get("m_DamageDeflection", 0)
            stats["DodgePenalty"] -= t.get("m_DodgeArmorPercentPenalty", 0)
            entry["type"] = t.get("m_Category", "")
        else:
            stats["Block"] += b.get("m_BlockChance", 0) or 0
    if weapon:
        low, high = b.get("WarhammerDamage", 0), b.get("WarhammerMaxDamage", 0)
        stats["WeaponDamage"] += (low + high) / 2
        stats["WeaponPenetration"] += b.get("WarhammerPenetration", 0)
        stats["HitChance"] += b.get("AdditionalHitChance", 0)
        if b.get("m_Range") == "Ranged":
            stats["RateOfFire"] += max(0, b.get("RateOfFire", 1) - 1)
        entry.update(range=b.get("m_Range"), family=b.get("Family"), type=b.get("Classification"),
                     two=b.get("m_HoldingType") == "TwoHanded")
    entry["s"] = {k: round(v, 2) for k, v in stats.items() if v}
    if special:
        entry["x"] = True
    return entry


def weights(build, gear, items):
    """Starting weights, in points per 1 of the stat. The characteristics and skills follow what the build raises."""
    picks = [p["name"] for p in build["picks"]]
    raised = collections.Counter(p[:-len(" Advancement")] for p in picks if p.endswith(" Advancement"))
    names = {"Weapon Skill": "WS", "Ballistic Skill": "BS", **{k: v for k, v in STATS.items() if " " not in k}}
    chars = {names[k]: n for k, n in raised.items() if k in names}
    skills = {}
    for p in picks:
        key = re.sub(r"[^A-Za-z]", "", p.replace("Advancement", ""))
        if key in SKILLS:
            skills[key] = skills.get(key, 0) + 1
    roles = (build.get("about") or {}).get("roles") or []
    main = [items[g] for (slot, _), es in gear.items() if slot.endswith("main") for e in es for g in e.get("g", [])]
    melee = sum(1 for i in main if i.get("range") == "Melee") * 2 > len(main)
    tank = "tank" in roles or any(s.endswith("off") and any(items[g]["k"] == "shield" for e in es for g in e.get("g", []))
                                  for (s, _), es in gear.items())
    w = {k: 0.1 for k in STATS.values()}
    top = max(chars.values(), default=1)
    w.update({k: round(0.3 + 0.7 * n / top, 2) for k, n in chars.items()})
    main_stat = "WS" if melee else "BS"
    if main_stat in chars:  # staff users never raise it
        w[main_stat] = max(w[main_stat], 0.8)
    top = max(skills.values(), default=1)
    w.update({s: round(0.05 + 0.2 * skills.get(s, 0) / top, 2) for s in SKILLS})
    guard = 2 if tank else 1
    w.update({"Armour": 0.4 * guard, "Deflection": 1.5 * guard, "Dodge": 0.4 * guard, "DodgePenalty": 0.1,
              "Parry": round(0.35 * guard * (1 if melee else 0.4), 2), "Block": 0.3 * guard, "Wounds": 0.25 * guard,
              "Resolve": 1.0, "MP": 4.0, "AP": 15.0, "HitChance": 0.6, "CritChance": 0.8, "CritDamage": 0.5,
              "DamagePercent": 0.8, "Penetration": 0.4, "WeaponDamage": 1.0, "WeaponPenetration": 0.25, "RateOfFire": 2.0})
    psyker = (build.get("about") or {}).get("psyker") or build["companion"].lower() in PSYKERS
    w["PsyRating"] = 6.0 if psyker else 0.0
    kinds = sorted({(i["range"], i["family"], i["type"]) for i in main if "range" in i})
    return {k: round(v, 2) for k, v in w.items()}, kinds, ("tank " if tank else "") + ("melee" if melee else "ranged")


def main():
    pkl, loc, src, builds_json, out = sys.argv[1:6]
    game, problems = Game(pkl, loc), []
    items, by_name = {}, collections.defaultdict(lambda: collections.defaultdict(list))
    for g, b in game.bp.items():
        kind = KINDS.get(typ(b))
        if kind and game.loc(b.get("m_DisplayName")):
            items[g] = item_entry(game, g, kind, b)
            by_name[kind][norm(items[g]["n"])].append(g)
    builds = {}
    for build in json.loads(pathlib.Path(builds_json).read_text(encoding="utf-8"))["builds"]:
        key = "pc-" + build["player"] if build.get("player") else build["companion"].lower()
        path, meta, gear = pathlib.Path(src) / f"{key}.txt", {}, {}
        for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
            head, _, body = line.partition(": ")
            star, parts = head.startswith("*"), head.lstrip("*").split()
            if len(parts) == 1:
                meta[head] = body
                continue
            slot, act = parts
            if slot in AUGMENTS:
                kinds = ["augment"]
            elif slot.startswith("set"):
                kinds = ["weapon", "shield"]
            else:
                kinds = ["acc"] if slot.startswith("acc") else [slot]
            entries = []
            for raw in body.split(" / "):
                name, _, note = raw.partition(" ~ ")
                if kinds == ["augment"]:  # the game gives every version of an augment the same name
                    m = re.fullmatch(r"(.+?) (MK ?-?.+)", name)
                    if m:
                        name, note = m[1], f"{m[2]}, {note}" if note else m[2]
                e = {"n": name.strip('"')}
                if not name.startswith('"'):
                    e["g"] = [g for k in kinds for g in by_name[k].get(norm(name), [])]
                    if not e["g"]:
                        pool = [x for k in kinds for x in by_name[k]]
                        other = [k for k in by_name if norm(name) in by_name[k]]
                        problems.append(f"{path.name}:{n} {slot}: no {name!r}; close: "
                                        f"{difflib.get_close_matches(norm(name), pool, 4, 0.5)} other slots: {other}")
                    else:
                        e["n"] = items[e["g"][0]]["n"]
                if note:
                    e["note"] = note
                if star:
                    e["fill"] = True
                entries.append(e)
            assert (slot, act) not in gear, f"{path.name}:{n} {slot} {act} twice"
            gear[slot, act] = entries
        w, kinds, style = weights(build, gear, items)
        print(f"{key:<28} {style:<13} " + " ".join(f"{k}{v:g}" for k, v in sorted(w.items(), key=lambda x: -x[1])
                                                    if k in STATS.values() and v > 0.1))
        builds[key] = {"author": meta["author"], "source": meta["source"], "fill": meta.get("fill", ""), "weights": w,
                       "weapons": ["|".join(k) for k in kinds],
                       "bis": [{"slot": s, "act": a, "items": es} for (s, a), es in gear.items()]}
    ship = compile_ship(game, pathlib.Path(src) / "ship.txt", problems)
    print(f"{len(items)} items, {sum(1 for i in items.values() if i['s'])} with scored stats, "
          f"{sum(1 for i in items.values() if i.get('x'))} with a special effect")
    print("\n".join(sorted(set(problems))) or "No problems.")
    if problems:
        sys.exit(1)
    text = json.dumps({"schema": 1, "builds": builds}, indent=1, ensure_ascii=False)[:-2]

    def table(entries):
        return "{\n" + ",\n".join(f'  "{g}": ' + json.dumps(i, ensure_ascii=False, separators=(",", ":"))
                                  for g, i in sorted(entries.items())) + "\n }"

    text += ',\n "ship": ' + json.dumps({k: v for k, v in ship.items() if k != "items"}, indent=1, ensure_ascii=False)
    text += ',\n "shipItems": ' + table(ship["items"]) + ',\n "items": ' + table(items) + "\n}\n"
    json.loads(text)
    pathlib.Path(out).write_text(text, encoding="utf-8")


if __name__ == "__main__":
    main()
