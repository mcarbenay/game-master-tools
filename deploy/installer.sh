#!/usr/bin/env bash
# Installe ou met à jour game-master-tools pour l'utilisateur courant, sur un Raspberry Pi 64 bits.
# Le service tourne dans la session de l'utilisateur, pour accéder au son comme un programme normal.
set -euo pipefail

nom=game-master-tools
source_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cible="$HOME/.local/opt/$nom"
service="$HOME/.config/systemd/user/$nom.service"

if [ "$(uname -m)" != aarch64 ]; then
  echo "Il faut un système 64 bits (aarch64), or celui-ci est $(uname -m)." >&2
  exit 1
fi
if [ "$(id -u)" = 0 ]; then
  echo "Lance ce script sans sudo, avec ton utilisateur habituel." >&2
  exit 1
fi

export XDG_RUNTIME_DIR="${XDG_RUNTIME_DIR:-/run/user/$(id -u)}"
systemctl --user stop "$nom" 2>/dev/null || true

mkdir -p "$(dirname "$cible")" "$(dirname "$service")"
rm -rf "$cible"
version="$(cat "$source_dir/application/version")"
mkdir -p "$cible/versions"
cp -r "$source_dir/application" "$cible/versions/$version"
cp "$source_dir/lancer.sh" "$cible/"
echo "$version" > "$cible/actuelle"

cat > "$service" <<UNIT
[Unit]
Description=Outils de maître de jeu

[Service]
ExecStart="$cible/lancer.sh"
Restart=on-failure
RestartSec=3

[Install]
WantedBy=default.target
UNIT

# Sans cela, le service s'arrêterait à la déconnexion et ne démarrerait pas avec le Pi.
if [ "$(loginctl show-user "$USER" --property=Linger --value 2>/dev/null)" != yes ]; then
  sudo loginctl enable-linger "$USER"
fi

systemctl --user daemon-reload
systemctl --user enable --quiet "$nom"
systemctl --user restart "$nom"

for _ in $(seq 20); do
  if curl -fs http://localhost:5080/health >/dev/null 2>&1; then
    echo "C'est prêt, en version $version."
    echo "  Télécommande : http://$(hostname).local:5080 ou http://$(hostname -I | awk '{print $1}'):5080"
    echo "  Tes sons     : $HOME/$nom/sons (musiques, ambiances, effets)"
    exit 0
  fi
  sleep 1
done
echo "Le service ne répond pas. Regarde : journalctl --user -u $nom -n 50" >&2
exit 1
