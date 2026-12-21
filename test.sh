#!/usr/bin/env bash
# Builds the mod and runs the checks that do not need the game running.
set -e
cd "$(dirname "$0")"
DOTNET="${DOTNET:-$HOME/.dotnet/dotnet.exe}"
GAME="${RT_PATH:-C:/Program Files (x86)/Steam/steamapps/common/Warhammer 40,000 Rogue Trader}"
UMM="$(cygpath -m "$LOCALAPPDATA")Low/Owlcat Games/Warhammer 40000 Rogue Trader/UnityModManager"
"$DOTNET" build src -c Release -v q -nologo
"$DOTNET" build tests -c Release -v q -nologo
tests/bin/Release/net481/Tests.exe "$(cygpath -m src/bin/Release)" "$GAME/WH40KRT_Data/Managed" "$UMM"
