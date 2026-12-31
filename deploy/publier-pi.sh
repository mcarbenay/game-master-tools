#!/usr/bin/env bash
# Construit l'archive à installer sur le Raspberry Pi : publication/game-master-tools-pi64.tar.gz
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

(cd ui && npm ci --silent && npm run --silent build)

dossier=publication/game-master-tools
rm -rf "$dossier"
dotnet publish server/GameMaster.Server -c Release -r linux-arm64 --self-contained \
  -p:DebugType=none -o "$dossier/application"
cp deploy/installer.sh "$dossier/"
chmod +x "$dossier/installer.sh"
tar czf publication/game-master-tools-pi64.tar.gz -C publication game-master-tools
