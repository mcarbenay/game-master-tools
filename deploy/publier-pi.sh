#!/usr/bin/env bash
# Construit l'archive à installer sur le Raspberry Pi : publication/game-master-tools-pi64.tar.gz
# Usage : deploy/publier-pi.sh <version>, par exemple 0.3.0
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/.."

version="${1:?Il manque la version, par exemple 0.3.0}"
if ! [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
  echo "La version doit être en trois nombres, par exemple 0.3.0." >&2
  exit 1
fi

(cd ui && npm ci --silent && npm run --silent build)

dossier=publication/game-master-tools
rm -rf "$dossier"
dotnet publish server/GameMaster.Server -c Release -r linux-arm64 --self-contained \
  -p:DebugType=none -p:Version="$version" -o "$dossier/application"
echo "$version" > "$dossier/application/version"
cp deploy/installer.sh deploy/lancer.sh "$dossier/"
chmod +x "$dossier/installer.sh" "$dossier/lancer.sh"
tar czf publication/game-master-tools-pi64.tar.gz -C publication game-master-tools
