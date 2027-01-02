#!/usr/bin/env bash
# Fabrique le fichier à installer depuis les réglages de la table : publication/<nom>.vgames
# Usage : ./build.sh [nom], pour le Raspberry Pi. Pour essayer sur un PC : PLATFORM=linux-x64 ./build.sh
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")"

file="$PWD/publication/${1:-example}.vgames"
(cd ui && npm ci --silent && npm run --silent build)
rm -rf publication
dotnet publish server -c Release -r "${PLATFORM:-linux-arm64}" --self-contained -p:DebugType=none -o publication/files
(cd publication/files && zip -qr "$file" .)
rm -rf publication/files
echo "$file"
