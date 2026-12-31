#!/usr/bin/env bash
# Builds the mod and zips it for Nexus Mods (or any manual install) as zz-local/release/LevelUpGuide-<version>.zip.
# The zip holds one LevelUpGuide folder, the layout Unity Mod Manager installs from.
set -e
cd "$(dirname "$0")"
"${DOTNET:-$HOME/.dotnet/dotnet.exe}" build src -c Release -v q -nologo
version=$(python -c "import json; print(json.load(open('src/Info.json', encoding='utf-8-sig'))['Version'])")
stage=zz-local/release/stage
rm -rf "$stage" && mkdir -p "$stage/LevelUpGuide"
cp src/bin/Release/LevelUpGuide.dll src/bin/Release/Info.json src/bin/Release/builds.json src/bin/Release/gear.json LICENSE "$stage/LevelUpGuide/"
zip="zz-local/release/LevelUpGuide-$version.zip"
rm -f "$zip"
python -c "
import shutil, sys
shutil.make_archive(sys.argv[1][:-4], 'zip', sys.argv[2], 'LevelUpGuide')" "$zip" "$stage"
rm -rf "$stage"
echo "$zip"
