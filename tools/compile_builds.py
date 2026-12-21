"""Compile builds/*.txt into src/Data/builds.json, checking every pick against the game's blueprints.

Usage: python compile_builds.py <blueprints.pkl> <enGB.json> <builds dir> <output json> [report]

Build file format:
    companion: <UnitName>          blueprint: <guid>
    author: who made the build (default cRPG Bro)
    video / videoId / date / note: free text; video is the build's title, videoId may be empty
    careers: <T1 archetype> > <T2 archetype> > Exemplar
    <level>: <pick> ; <pick>       picks may be given in any order, the slot is inferred
A pick is "Name", "Name ~note shown in the panel", or "Slot=Name" to force a slot.
Prefix a pick with "*" when it is NOT from the video (our own fill-in); it is flagged in the output.
"""
import collections
import json
import pathlib
import pickle
import re
import sys

EXEMPLAR = "Exemplar"
STATS = {"WS": "Weapon Skill", "BS": "Ballistic Skill", "STR": "Strength", "TGH": "Toughness", "AGI": "Agility",
         "INT": "Intelligence", "PER": "Perception", "WIL": "Willpower", "FEL": "Fellowship"}


def typ(x):
    return x.get("$type", "").split(", ")[-1]


def ref(r):
    return r[4:] if isinstance(r, str) and r.startswith("!bp_") else None


class Game:
    def __init__(self, pkl, loc):
        strings = json.load(open(loc, encoding="utf-8-sig"))["strings"]
        self.text = {k: v["Text"] for k, v in strings.items()}
        self.bp, self.path = {}, {}
        for path, raw in pickle.load(open(pkl, "rb")).items():
            try:
                j = json.loads(raw.decode("utf-8-sig"))
            except ValueError:
                continue
            self.bp[j["AssetId"]], self.path[j["AssetId"]] = j["Data"], path
        self.careers = {g: b for g, b in self.bp.items()
                        if typ(b) == "BlueprintCareerPath" and not self.path[g].startswith("Test")}

    def loc(self, s):
        if not isinstance(s, dict):
            return ""
        return self.text.get(s.get("m_Key") or (s.get("Shared") or {}).get("stringkey") or "", "")

    def name(self, g):
        b = self.bp.get(g)
        if b is None:
            return "?" + str(g)
        n = self.loc(b.get("m_DisplayName"))
        if not n:
            for c in b.get("Components", []):
                if typ(c) == "AddFacts":
                    for f in c.get("m_Facts", []):
                        n = n or self.loc(self.bp.get(ref(f), {}).get("m_DisplayName"))
        return n or "#" + self.path[g].split("/")[-1][:-4]

    def pools(self, g):
        """(group, feature) pairs a blueprint adds to level-up lists."""
        for c in self.bp.get(g, {}).get("Components", []):
            if typ(c) == "AddFeaturesToLevelUp":
                for f in c["m_Features"]:
                    if ref(f) in self.bp:
                        yield c["Group"], ref(f)


class Unit:
    """Minimal simulation of a unit's facts: enough to evaluate pools, rank caps and prerequisites."""

    def __init__(self, game, guid=None, start_facts=()):
        """guid: a companion's unit blueprint. start_facts: a player character's character creation choices."""
        self.g, self.facts, self.level = game, collections.Counter(), 0
        self.joined = []  # (career, rank, group, item) already taken when the companion joins
        # Every unit gets the shared talent pool (weapon training, characteristic training...).
        self.add(next(g for g, p in game.path.items() if p == "Classes/BaseCharacterFeatures.jbp"))
        for f in game.bp[guid].get("m_AddFacts", []) if guid else []:
            self.add(ref(f))
        for f in start_facts:
            self.add(f)
        self.joined_ranks = {c: self.facts[c] for c in game.careers if self.facts[c]}

    def add(self, g, depth=0):
        if g not in self.g.bp or depth > 8:
            return
        self.facts[g] += 1
        if self.facts[g] > 1:
            return
        self.components(g, depth)

    def components(self, g, depth):
        for c in self.g.bp[g].get("Components", []):
            if typ(c) == "AddFacts":
                for f in c.get("m_Facts", []):
                    self.add(ref(f), depth + 1)
            elif typ(c) == "ApplyCareerPath":
                self.apply(ref(c["m_CareerPath"]), c["Ranks"],
                           {s["Group"]: [ref(i) for i in s["m_Items"]] for s in c["Selections"]}, depth)

    def apply(self, career, ranks, wanted, depth):
        is_career = career in self.g.careers
        entries = self.g.bp[career]["RankEntries"]
        last = ranks if is_career else len(entries)  # origin paths are always applied in full
        for entry in entries[self.facts[career]:last]:  # ranks already taken are not granted twice
            rank = self.advance(career)
            for s in entry["m_Selections"]:
                group = self.g.bp.get(ref(s), {}).get("Group")
                options = self.options(career, ref(s))
                # Same rule as the game: first listed item that is offered and allowed, else the first allowed option.
                for item in wanted.get(group, []) + options:
                    if item in options and self.allowed(item, ref(s)):
                        self.add(item, depth + 1)
                        if is_career:
                            self.joined.append((career, rank, group, item))
                        break

    def advance(self, career):
        self.facts[career] += 1
        if career in self.g.careers:
            self.level += 1
        rank = self.facts[career]
        if rank == 1:
            self.components(career, 0)
        for f in self.g.bp[career]["RankEntries"][rank - 1]["m_Features"]:
            self.add(ref(f))
        return rank

    def options(self, career, selection):
        group = self.g.bp[selection].get("Group")
        out = [f for grp, f in self.g.pools(career) if grp == group]
        for fact in list(self.facts):
            if typ(self.g.bp[fact]) not in ("BlueprintCareerPath", "BlueprintOriginPath"):
                out += [f for grp, f in self.g.pools(fact) if grp == group]
        return out

    def allowed(self, item, selection):
        cap, rank = self.g.bp[selection].get("MaxRank") or 0, self.facts[item]
        if (cap >= 1 or rank >= 1) and cap <= rank:
            return False
        return self.meets(self.g.bp[item].get("Prerequisites"))

    def meets(self, p):
        items = (p or {}).get("List") or []
        if not items:
            return True
        results = [self.meet_one(i) for i in items]
        return any(results) if p.get("Composition") == "Or" else all(results)

    def meet_one(self, p):
        t = typ(p)
        if t == "PrerequisiteFact":
            ok = self.facts[ref(p["m_Fact"])] >= max(1, p.get("MinRank") or 0)
        elif t == "PrerequisiteComposite":
            ok = self.meets(p["Prerequisites"])
        elif t == "PrerequisiteLevel":
            ok = self.level >= p["Level"]
        else:  # PrerequisiteStat needs full stat maths; assume met, the game re-checks it live
            return True
        return ok != bool(p.get("Not"))


def norm(s):
    s = s.lower().replace("\u2019", "'").replace("defense", "defence").replace("armor", "armour")
    return re.sub(r"[^a-z0-9]+", " ", s.replace("'", "")).strip()


def parse(path):
    meta, levels = {}, {}
    for n, line in enumerate(path.read_text(encoding="utf-8").splitlines(), 1):
        line = line.split("#", 1)[0].strip()
        if not line:
            continue
        key, _, value = line.partition(":")
        if key.strip().isdigit():
            assert int(key) not in levels, f"{path.name}:{n} duplicate level {key}"
            levels[int(key)] = [p.strip() for p in value.split(";") if p.strip()]
        else:
            assert _, f"{path.name}:{n} cannot parse: {line}"
            meta[key.strip()] = value.strip()
    return meta, levels


def career_guids(game, names, unit):
    out = []
    for n in names:
        found = [g for g in game.careers if norm(game.name(g)) == norm(n) and "Fake" not in game.path[g]]
        if len(found) > 1:  # Solomorne has a private copy of Overseer
            mine = [g for g in found if unit.facts[g]]
            found = mine or [g for g in found if "Unique" not in game.path[g]]
        assert len(found) == 1, f"archetype {n!r} -> {found}"
        out.append(found[0])
    return out


def expand(name):
    head = name.upper()
    if head in STATS:
        return [f"{STATS[head]} Advancement"]
    if head.startswith("CT ") and head[3:] in STATS:
        return [f"Characteristic Training: {STATS[head[3:]]}"]
    m = re.fullmatch(r"U([1-4])", head)
    return [f"(Upgrade {['I', 'II', 'III', 'IV'][int(m[1]) - 1]})"] if m else [name]


def matches(game, option, wanted):
    n = game.name(option)
    return n.endswith(wanted) if wanted.startswith("(Upgrade") else norm(n) == norm(wanted)


CHARGEN = "Backgrounds/CharacterGeneration/CustomCharacterChargenPath.jbp"


def chargen_facts(game, meta, say):
    """The homeworld, origin and their sub-choices (Forge World implant, psyker discipline...) of a player build.
    They matter because they add talents and powers to the level up lists."""
    path = next(g for g, p in game.path.items() if p == CHARGEN)
    facts = []
    for key, group in (("homeworld", "ChargenHomeworld"), ("origin", "ChargenOccupation")):
        hits = [f for grp, f in game.pools(path) if grp == group and norm(game.name(f)) == norm(meta[key])]
        if len(hits) != 1:
            say(f"{key} {meta[key]!r} -> {[game.name(h) for h in hits]}")
            continue
        facts.append(hits[0])
    for choice in filter(None, (c.strip() for c in meta.get("choices", "").split(";"))):
        # "Sanctioned Psyker - Pyromancer" is chosen as "Pyromancer"
        hits = {f for base in facts for grp, f in game.pools(base)
                if grp.startswith("Chargen") and norm(game.name(f)).endswith(norm(choice))}
        if len(hits) != 1:
            say(f"choice {choice!r} -> {[game.name(h) for h in hits]}")
            continue
        facts.append(hits.pop())
    return facts


def compile_build(game, path, problems):
    meta, levels = parse(path)
    player = meta.get("player")
    if player:
        # Level 1 (the archetype's first rank) is granted during character creation and has no choices to guide.
        start_facts = chargen_facts(game, meta, lambda m: problems.append(f"{path.stem}: {m}"))
        unit = Unit(game, start_facts=start_facts)
    else:
        unit = Unit(game, meta["blueprint"])
    careers = career_guids(game, [c.strip() for c in meta["careers"].split(">")], unit)
    start, picks = unit.level, []
    say = lambda m: problems.append(f"{path.stem}: {m}")

    for level in range(start + 1, 56):
        career = next((c for c in careers if unit.facts[c] < game.bp[c]["Ranks"]), None)
        if career is None:
            break
        rank = unit.advance(career)
        slots = [ref(s) for s in game.bp[career]["RankEntries"][rank - 1]["m_Selections"]]
        todo = list(levels.pop(level, []))
        if len(todo) > len(slots):
            say(f"L{level}: {len(todo)} picks for {len(slots)} slots "
                f"{[game.bp[s]['Group'] for s in slots]}: {todo}")
        for slot in slots:  # slot order matters: the game applies them in this order
            group = game.bp[slot]["Group"]
            options = unit.options(career, slot)
            chosen = None
            for raw in todo:
                own = raw.startswith("*")
                body, _, note = raw.lstrip("* ").partition("~")
                want, forced = body.strip(), None
                if "=" in want:
                    forced, want = (x.strip() for x in want.split("=", 1))
                if forced and forced != group:
                    continue
                hits = [o for w in expand(want) for o in options if matches(game, o, w)]
                if hits:
                    ok = [h for h in hits if unit.allowed(h, slot)]
                    if not ok:
                        have = unit.facts[hits[0]]
                        say(f"L{level}: {want!r} offered in {group} but not allowed (already has rank {have})")
                    chosen = (raw, (ok or hits)[0], note.strip(), own)
                    break
            if chosen is None:
                open_options = [game.name(o) for o in options if unit.allowed(o, slot)]
                if open_options:
                    say(f"L{level}: nothing for slot {group}; unplaced picks {todo}; could be: "
                        + ", ".join(sorted(set(open_options))))
                continue
            raw, item, note, own = chosen
            todo.remove(raw)
            unit.add(item)
            picks.append({"level": level, "career": career, "rank": rank, "group": group, "feature": item,
                          "name": game.name(item), **({"note": note} if note else {}),
                          **({"filler": True} if own else {})})
        for raw in todo:
            say(f"L{level}: could not place {raw!r} in {[game.bp[s]['Group'] for s in slots]}")
    for level in sorted(levels):
        say(f"L{level}: never reached (companion joins at {start}): {levels[level]}")

    if player:
        chargen = {k: meta[f] for k, f in (("homeworld", "homeworldText"), ("origin", "originText"),
                                             ("triumph", "triumph"), ("darkest", "darkest"), ("stats", "stats"))}
        about = {k: meta[k] for k in ("tagline", "plays", "compare", "range", "level")}
        about["roles"] = [r.strip() for r in meta["roles"].split(",")]
        about["psyker"] = meta["psyker"] == "yes"
        assert about["range"] in ("melee", "ranged") and about["level"] in ("beginner", "standard", "advanced") \
            and set(about["roles"]) <= {"damage", "tank", "leader"}, f"{path.name}: bad tags {about}"
        # DLC rewards the homeworld, origin and their sub-choices need (the Arbitrator origin is DLC 2's): the mod
        # hides the build when one is not active, as the game hides the option itself.
        dlc = sorted({ref(c["m_DlcReward"]) for f in start_facts for c in game.bp[f].get("Components", [])
                      if typ(c) == "DlcCondition" and not c.get("m_HideInstead")})
        blueprints, extra = [], {"player": player, "background": meta.get("background", ""), "chargen": chargen,
                                 "about": about, "dlc": dlc}
    else:
        # The game has extra unit blueprints per companion for its "start from chapter X" option.
        folder = game.path[meta["blueprint"]].rsplit("/", 1)[0] + "/"
        units = sorted(g for g, p in game.path.items()
                       if p.startswith(folder) and "Glaito" not in p and typ(game.bp[g]) == "BlueprintUnit")
        units.remove(meta["blueprint"])
        blueprints, extra = [meta["blueprint"], *units], {}
    return {"companion": meta["companion"], **extra, "blueprints": blueprints,
            "author": meta.get("author", "cRPG Bro"), "videoTitle": meta["video"],
            "videoId": meta["videoId"], "videoDate": meta["date"], "note": meta.get("note", ""),
            "joinLevel": start, "careers": [{"guid": c, "name": game.name(c)} for c in careers], "picks": picks}


def main():
    pkl, loc, src, out = sys.argv[1:5]
    game, problems = Game(pkl, loc), []
    builds = [compile_build(game, p, problems) for p in sorted(pathlib.Path(src).glob("*.txt"))]
    for b in builds:
        fill = sum(1 for p in b["picks"] if p.get("filler"))
        print(f"{b['companion']:<10} joins L{b['joinLevel']:<2} {len(b['picks'])} picks ({fill} not from video)  "
              + " > ".join(c["name"] for c in b["careers"]))
    print("\n".join(problems) or "No problems.")
    if problems:
        sys.exit(1)
    pathlib.Path(out).parent.mkdir(parents=True, exist_ok=True)
    pathlib.Path(out).write_text(json.dumps({"schema": 1, "builds": builds}, indent=1, ensure_ascii=False) + "\n",
                                 encoding="utf-8")


if __name__ == "__main__":
    main()
