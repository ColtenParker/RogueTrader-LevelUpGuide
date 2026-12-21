"""fix_caps.py <blueprints.pkl> <build.txt>...: where a pick is not allowed because it is capped and has '~Or X', take X instead."""
import re, sys, pathlib
from compile_builds import Game, compile_build
L = "C:/Program Files (x86)/Steam/steamapps/common/Warhammer 40,000 Rogue Trader/WH40KRT_Data/StreamingAssets/Localization/enGB.json"
game = Game(sys.argv[1], L)
for f in map(pathlib.Path, sys.argv[2:]):
    for _ in range(10):
        probs = []; compile_build(game, f, probs)
        bad = [(int(m[1]), m[2]) for p in probs for m in [re.search(r"L(\d+): '([^']+)' offered in \w+ but not allowed", p)] if m]
        if not bad: break
        lines = f.read_text(encoding="utf-8").splitlines(); changed = False
        for lv, name in bad:
            for i, ln in enumerate(lines):
                if ln.startswith(f"{lv}:"):
                    new = re.sub(re.escape(name) + r" ~Or ([^;]+?)(?= ;|$)", lambda m: f"{m[1].strip()} ~{name} is maxed by now", ln, count=1)
                    if new != ln: lines[i] = new; changed = True
        f.write_text("\n".join(lines) + "\n", encoding="utf-8")
        if not changed: break
    print(f, "remaining:", probs)
