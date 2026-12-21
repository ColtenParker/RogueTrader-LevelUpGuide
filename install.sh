#!/usr/bin/env bash
# Builds the mod and copies it into the game's mod folder. Close the game first.
set -e
cd "$(dirname "$0")"
"${DOTNET:-$HOME/.dotnet/dotnet.exe}" build src -c Release -v q -nologo -p:Install=true
