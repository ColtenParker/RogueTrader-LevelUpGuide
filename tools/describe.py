"""Print in-game descriptions: describe.py <blueprints.pkl> <enGB.json> <regex on name or text>"""
import re, sys
from compile_builds import Game
g = Game(*sys.argv[1:3]); rx = re.compile(sys.argv[3], re.I); seen = set()
for k, b in g.bp.items():
    if not g.path[k].startswith(("Classes", "Backgrounds", "DLC")) or "Feature" not in b.get("$type", ""): continue
    n, d = g.name(k), re.sub(r"<[^>]+>|\{[^}]*\}", "", g.loc(b.get("m_Description")))
    if (rx.search(n) or rx.search(d)) and (n, d) not in seen:
        seen.add((n, d)); print("*", n, "|", g.path[k], "|", d[:420].replace("\n", " "))
