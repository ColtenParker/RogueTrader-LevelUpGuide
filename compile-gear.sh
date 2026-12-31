#!/usr/bin/env bash
# Usage: ./compile-gear.sh <blueprints.pkl>   (after ./compile.sh; make the pickle with tools/extract_blueprints.py)
set -e
cd "$(dirname "$0")"
GAME="${RT_PATH:-C:/Program Files (x86)/Steam/steamapps/common/Warhammer 40,000 Rogue Trader}"
python -X utf8 tools/compile_gear.py "$1" "$GAME/WH40KRT_Data/StreamingAssets/Localization/enGB.json" gear src/Data/builds.json src/Data/gear.json
