#!/usr/bin/env bash
# Usage: ./compile.sh <blueprints.pkl>   (make the pickle with tools/extract_blueprints.py)
set -e
cd "$(dirname "$0")"
GAME="${RT_PATH:-C:/Program Files (x86)/Steam/steamapps/common/Warhammer 40,000 Rogue Trader}"
python -X utf8 tools/compile_builds.py "$1" "$GAME/WH40KRT_Data/StreamingAssets/Localization/enGB.json" builds src/Data/builds.json
