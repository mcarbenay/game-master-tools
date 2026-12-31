#!/usr/bin/env bash
# Lance game-master-tools. Après une mise à jour, essaie la nouvelle version
# et revient à l'ancienne si elle ne répond pas.
#
#   versions/<version>/   les versions installées (l'actuelle et la précédente)
#   actuelle              la version à lancer
#   a-essayer             la version préparée par le bouton « Mettre à jour »
#   echec                 la dernière version qui n'a pas démarré
set -uo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")" || exit 1

base="$PWD"
sante=http://localhost:5080/health
redemarrer=75     # Même valeur que Installation.RestartExitCode.
delai=90
pid=

trap '[ -n "$pid" ] && kill "$pid" 2>/dev/null; wait; exit 0' TERM INT

demarrer() {
  "$base/versions/$1/game-master-tools" --installation "$base" "${@:2}" &
  pid=$!
}

# Elle doit répondre, puis tenir encore quelques secondes.
repond() {
  local fin=$((SECONDS + delai))
  while [ "$SECONDS" -lt "$fin" ]; do
    kill -0 "$pid" 2>/dev/null || return 1
    if curl -fs --max-time 3 "$sante" >/dev/null 2>&1; then
      sleep 5
      kill -0 "$pid" 2>/dev/null && curl -fs --max-time 3 "$sante" >/dev/null 2>&1
      return
    fi
    sleep 1
  done
  return 1
}

arreter() {
  kill "$pid" 2>/dev/null
  for _ in $(seq 10); do
    kill -0 "$pid" 2>/dev/null || break
    sleep 1
  done
  kill -9 "$pid" 2>/dev/null
  wait "$pid" 2>/dev/null
}

ecrire() {
  echo "$2" > "$1.tmp" && mv -f "$1.tmp" "$1"
}

while true; do
  actuelle="$(cat actuelle)"
  if [ -s a-essayer ]; then
    nouvelle="$(cat a-essayer)"
    demarrer "$nouvelle" "$@"
    if repond; then
      ecrire actuelle "$nouvelle"
      rm -f a-essayer
      echo "Version $nouvelle installée."
      for dossier in versions/*/; do
        version="$(basename "$dossier")"
        [ "$version" = "$nouvelle" ] || [ "$version" = "$actuelle" ] || rm -rf "versions/$version"
      done
    else
      echo "La version $nouvelle ne répond pas : retour à la version $actuelle." >&2
      arreter
      ecrire echec "$nouvelle"
      rm -f a-essayer
      continue
    fi
  else
    demarrer "$actuelle" "$@"
  fi

  wait "$pid"
  code=$?
  pid=
  [ "$code" = "$redemarrer" ] || exit "$code"
done
