"""The voidship half of gear.json: gear/ship.txt's lists, each style's starting weights, and the player's ship parts.

Called by compile_gear.py. Enemy ships carry copies of the same parts with other numbers; only parts under
Spacecombat/Components are the player's.
"""
import collections
import re

from compile_builds import ref, typ
from gear_import import norm

KINDS = {"BlueprintStarshipWeapon": "weapon", "BlueprintItemArmorPlating": "armour", "BlueprintItemArsenal": "arsenal",
         "BlueprintItemAugerArray": "auger", "BlueprintItemPlasmaDrives": "drive", "BlueprintItemVoidShieldGenerator": "shield"}
LISTS = {"shield": "shield", "auger": "auger", "armour": "armour", "drive": "drive", "arsenal1": "arsenal", "arsenal2": "arsenal",
         "side": "weapon", "dorsal": "weapon", "prow": "weapon"}
PLACES = {"side": {"Port", "Starboard"}, "dorsal": {"Dorsal"}, "prow": {"Prow"}}
SITUATIONS = ("any", "aeldari")
TITLES = {"broadside": "Broadside", "lance": "Lance", "torpedo": "Torpedo and bombers", "ram": "Ram"}
ABOUT = {
    "broadside": "Macro-cannons on both sides and a gun on top. Turn your flank to the enemy.",
    "lance": "Lances from the front, at long range and with good aim.",
    "torpedo": "Torpedo tubes in the prow, with fighters and bombers launched from them.",
    "ram": "Close in fast and hit with the prow. Revan619 advises against ramming, because it strips your shields.",
}
# Effects the item's text describes but that come from the shot, not from a component on the item.
SPECIAL_SHOTS = {"Incinerator Lance Battery", '"Unending Choir" Lance Battery', '"Second Sun" Lance Battery',
                 "Stygies-Pattern Melta Torpedo Tubes", "Torpedo Tubes (Unguided Melta)"}
WEIGHTS = {  # stat: broadside, lance, torpedo, ram. This mod's own estimates, not Revan619's.
    "MacroDamage": (1, .5, .8, 1), "MacroHit": (.5, .25, .5, 1), "MacroRange": (3, 1.5, 2, .5),
    "LanceDamage": (.6, 1, .6, .6), "LanceRange": (1, 2, 1, .5), "WideArc": (5, 15, 5, 10), "TorpedoDamage": (.8, .4, 1.2, .5),
    "ShieldFore": (.25, .35, .35, .6), "ShieldSides": (.5, .35, .35, .25), "ShieldAft": (.25, .3, .3, .15),
    "ShieldBlast": (.35, .35, .35, .25), "ShieldKinetic": (.2, .2, .2, .25), "ShieldRam": (0, 0, 0, 80),
    "ArmourFore": (2, 5, 5, 8), "ArmourSides": (6, 3, 3, 1.5), "ArmourAft": (2, 2, 2, 1),
    "HitChance": (1, 1.5, 1, .5), "CritChance": (1.5, 1, 1, .5), "Evasion": (1, 1, 1, 1),
    "Speed": (3, 3, 3, 6), "TurnDistance": (4, 4, 4, 2), "Acceleration": (1, 1, 1, 1), "Braking": (1, 1, 1, .5), "RamSpeed": (0, 0, 0, 8),
    "Hull": (.2, .2, .2, .5), "ShieldPercent": (.3, .3, .3, .4), "LanceDamagePercent": (.1, .6, .1, .1),
    "AttackCraft": (5, 3, 10, 2), "LanceMode": (1, 5, 1, 1), "MacroMode": (4, 2, 2, 2),
}


def constant(v):
    if isinstance(v, dict):
        return v.get("Value") if v.get("ValueType") == "Simple" else None
    return v


def fact(game, guid, stats, entry):
    """Adds the fact's constant bonuses to stats; returns True when it does something else too."""
    special = False
    for c in game.bp.get(guid, {}).get("Components", []):
        t, n = typ(c), None
        if t in ("AddStatBonus", "AddContextStatBonus", "AddStatBonusAbilityValue"):
            key, n = {"HitPoints": "Hull", "Evasion": "Evasion"}.get(c.get("Stat")), constant(c.get("Value"))
        elif t == "WarhammerStatReductionBuff" and c.get("Stat") == "WarhammerInitialAPBlue":
            key, n = "Speed", -constant(c.get("ReductionValue"))
        elif t == "StarshipEvasionModifier" and c.get("modifyWhen") == "IsTarget":
            key, n = "Evasion", c.get("EvasionBonusPct")
        elif t == "StarshipShieldEnhancement" and c.get("applyToAll"):
            key, n = "ShieldPercent", c.get("bonusPct")
        elif t == "StarshipDamageModifier" and c.get("CheckWeaponType") and c.get("WeaponType") == "Lances":
            key, n = "LanceDamagePercent", round(100 * c["m_ExtraDamageMod"])
            entry["type"] = "Lances"
        elif t == "IncreaseAbilityGroupRange":  # only the Focusing Lens, and its text says lances
            key, n = "LanceRange", constant(c.get("AdditionalRange"))
        elif t == "StarshipRamModifiers":
            key, n = "RamSpeed", 3 if re.search(r"\+3\D+when ramming", entry["text"]) else None
        if n is None or key is None:
            special = True
        else:
            stats[key] += n
    return special


def torpedoes(game, weapon):
    """How many torpedoes one launch holds: the launched unit has one hull point per torpedo."""
    ability = game.bp.get(ref(((weapon.get("WeaponAbilities") or {}).get("Ability1") or {}).get("m_Ability")), {})
    for c in ability.get("Components", []):
        for a in ((c.get("Actions") or {}).get("Actions")) or []:
            if typ(a) == "WarhammerContextActionSpawnChildStarship":
                return game.bp[ref(a["m_Blueprint"])]["HullIntegrity"]
    return 0


def item_entry(game, b, kind):
    text = re.sub(r"\{/?g[^}]*\}|<[^>]+>", "", game.loc(b.get("m_Description")) or "")
    entry, stats = {"n": game.loc(b["m_DisplayName"]), "k": "ship-" + kind, "text": text}, collections.Counter()
    special = entry["n"] in SPECIAL_SHOTS
    for c in b.get("Components", []):
        special |= typ(c) != "AddFactToEquipmentWielder" or fact(game, ref(c.get("m_Fact")), stats, entry)
    if kind == "weapon":
        ammo = game.bp.get(ref(b.get("m_DefaultAmmo")), {})
        entry.update(type=b["WeaponType"], slots=b["AllowedSlots"], family=(ammo.get("DamageType") or {}).get("Type"))
        low = ammo.get("Damage") or 0
        damage, shots = (low + max(low, ammo.get("MaxDamage") or 0)) / 2, b["DamageInstances"] * max(1, b.get("Charges") or 1)
        ability = game.bp.get(ref(b["WeaponAbilities"]["Ability1"].get("m_Ability")), {})
        if b["WeaponType"] == "Lances":
            stats.update(LanceDamage=damage * shots, LanceRange=ability["CustomRange"], WideArc=int("wide firing arc" in text))
        elif b["WeaponType"] == "Macrobatteries":
            stats.update(MacroDamage=damage * shots, MacroHit=damage, MacroRange=ability["CustomRange"])
        elif ammo:
            # The card shows the warhead's damage, which differs from the ammo's for older torpedoes.
            warhead = int(re.search(r"(?:with|deals) (\d+) damage (?:warheads|on a direct hit)", text)[1])
            stats["TorpedoDamage"] = warhead * torpedoes(game, b)
        entry["base"] = bool(ammo)
    else:
        entry["base"] = True
    if kind == "arsenal":
        variant = game.bp.get(ref(b.get("m_VariantWeapon")), {})
        if b["AppliedWeaponType"] != "Other":
            entry["type"] = b["AppliedWeaponType"]
            entry["slots"] = variant.get("AllowedSlots") or []
            if b.get("FilterDamageType") not in (None, "None"):
                entry["family"] = b["FilterDamageType"]
            stats[{"TorpedoTubes": "AttackCraft", "Lances": "LanceMode", "Macrobatteries": "MacroMode"}[entry["type"]]] = 1
            special = True
    elif kind == "armour":
        stats.update(ArmourFore=b["ArmourFore"], ArmourSides=(b["ArmourPort"] + b["ArmourStarboard"]) / 2, ArmourAft=b["ArmourAft"])
    elif kind == "auger":
        stats.update(HitChance=b["hitChances"], CritChance=b["critChances"])
    elif kind == "drive":
        stats.update(Speed=b["Speed"], TurnDistance=-b["Inertia"], Acceleration=b["PushPhase"], Braking=b["FinishPhase"])
    elif kind == "shield":
        stats.update(ShieldFore=b["Fore"], ShieldSides=(b["Port"] + b["Starboard"]) / 2, ShieldAft=b["Aft"], ShieldRam=int(b.get("offOnRam") or 0))
        extra = {"Energy": "ShieldBlast", "Impact": "ShieldKinetic"}.get(b.get("damageExtraResistance"))
        if extra:
            stats[extra] = b["Fore"] / (1 - b["extraResistanceDamageReductionPercent"] / 100) - b["Fore"]
    del entry["text"]
    entry["s"] = {k: round(v, 2) for k, v in stats.items() if v}
    if special:
        entry["x"] = True
    return entry


def compile_ship(game, src, problems):
    """Returns the "ship" part of gear.json."""
    items, by_name = {}, collections.defaultdict(list)
    for g, b in game.bp.items():
        kind, path = KINDS.get(typ(b)), game.path[g]
        if (not kind or not path.startswith("Spacecombat/Components/") or "/Arsenals/Weapons/" in path
                or re.search(r"/Arsenals/.*_Weapon\.jbp|Detonation|AutoWeapon|Wingman", path)
                or b.get("m_Origin") != "ShipComponents" or not game.loc(b.get("m_DisplayName"))):
            continue
        items[g] = item_entry(game, b, kind)
        by_name[kind, norm(items[g]["n"])].append(g)
    meta, sections, section = {}, collections.defaultdict(dict), None
    for n, line in enumerate(src.read_text(encoding="utf-8").splitlines(), 1):
        if not line or line.startswith("#"):
            continue
        if line.startswith("["):
            section = line.strip("[]")
            assert section == "all" or section in TITLES, line
            continue
        head, _, body = line.partition(": ")
        if section is None:
            meta[head] = body
            continue
        slot, situation = head.split()
        assert slot in LISTS and situation in SITUATIONS and (slot, situation) not in sections[section], f"ship.txt:{n}"
        entries = []
        for raw in body.split(" / ") if body != "-" else []:
            name, _, note = raw.partition(" ~ ")
            star, name = name.startswith("*"), name.lstrip("*")
            guids = [g for g in by_name.get((LISTS[slot], norm(name)), []) if PLACES.get(slot, set()) <= set(items[g].get("slots", []))]
            if not guids:
                problems.append(f"ship.txt:{n} {slot}: no {name!r}")
                continue
            entries.append({"n": items[guids[0]]["n"], "g": guids, **({"note": note} if note else {}), **({"fill": True} if star else {})})
        sections[section][slot, situation] = entries
    styles = {}
    for i, (style, title) in enumerate(TITLES.items()):
        lists = {**sections["all"], **sections[style]}
        styles[style] = {"author": meta["author"], "source": meta["source"], "title": title, "about": ABOUT[style],
                         "weights": {k: v[i] for k, v in WEIGHTS.items()},
                         "bis": [{"slot": s, "act": a, "items": es} for (s, a), es in lists.items() if es]}
    unknown = {k for e in items.values() for k in e["s"]} - set(WEIGHTS)
    assert not unknown, unknown
    print(f"{len(items)} ship parts, {sum(1 for e in items.values() if e.get('x'))} with a special effect")
    return {"link": meta["link"], "styles": styles, "items": items}
