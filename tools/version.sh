#!/usr/bin/env bash
# Le numéro de Viginti, commun à la table et à l'atelier : un de plus à chaque fusion sur main.
# Les deux premiers nombres se changent ici, à la main. Il faut tout l'historique de git.
set -euo pipefail
echo "0.4.$(git rev-list --count --first-parent HEAD)"
