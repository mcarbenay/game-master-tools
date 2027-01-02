# Ajouter des jeux à la table

Une autre application peut fournir des jeux : elle connaît les règles et dessine les écrans.
La table garde tout le reste : les joueurs, les téléphones, l'écran partagé et la sauvegarde.
Ces jeux vivent dans leur propre dépôt, public ou non. Ce dossier en est un exemple complet,
avec un petit jeu de cartes : copie-le pour commencer le tien.

| Dossier | Contenu |
|---|---|
| `server/games.json` | Les jeux, leurs noms, leurs options |
| `server/` | Les règles, en C#. Un autre langage convient s'il suit les échanges ci-dessous |
| `ui/` | La page du jeu, en React : la même pour les téléphones et pour l'écran partagé |
| `build.sh` | Fabrique le fichier `.vgames` |

## Installer

`./build.sh my-games` fabrique `publication/my-games.vgames` pour le Raspberry Pi. Il faut .NET 10,
Node 22 et `zip`. Sur la table : Réglages, « Jeux ajoutés », « Installer un fichier de jeux ».
Les jeux apparaissent à l'accueil, dans « Autres jeux ».

La table essaie le programme avant de l'installer : s'il ne démarre pas, l'ancienne version reste.
Elle ne le lance ensuite que pendant une partie. Un même `id` de `games.json` remplace
les jeux déjà là ; un autre s'ajoute.

Ce programme tourne avec les mêmes droits que la table : n'installe que du code de confiance.
Ses pages, elles, sont isolées dans les navigateurs et n'ont pas accès aux comptes.

## Essayer depuis un PC

```bash
(cd ui && npm install && npm run build)
ASPNETCORE_URLS=http://0.0.0.0:5095 dotnet run --project server
```

Dans PowerShell, la variable s'écrit `$env:ASPNETCORE_URLS = "http://0.0.0.0:5095"`, sur une ligne à part.
Dans les réglages de la table, « Essayer des jeux depuis un ordinateur », indique `<adresse du PC>:5095`.
Après un changement dans `games.json`, appuie de nouveau sur « Se connecter ». Après un changement
des pages, commence une nouvelle partie : les navigateurs gardent celles d'une partie en cours.

## Les échanges

La table lance le programme `run` de `games.json` et lui donne son adresse dans `ASPNETCORE_URLS`, et
son port dans `PORT`. Il n'a **rien à retenir** : la table lui renvoie l'état de la partie à chaque coup.
Il peut donc être arrêté à tout moment. Tout est en JSON.

| Demande | Réponse |
|---|---|
| `GET /games.json` | Le fichier. C'est aussi le signe que le serveur est prêt |
| `GET /pages/…` | Les fichiers des pages |
| `POST /games/<id>/start` | Le premier état |
| `POST /games/<id>/play` | L'état après un coup, ou 400 et la raison en texte simple (200 caractères au plus), montrée au joueur |

`start` reçoit `{ players: [{ id, name }], options: { <id>: <valeur> }, language }`, les joueurs dans l'ordre
autour de la table. `play` reçoit `{ state, players, playerId, gameMaster, move, language }`. Un joueur
ne peut envoyer que ses propres coups ; le MJ peut en envoyer même s'il ne joue pas. Au jeu de dire ce qu'il accepte.

Les deux répondent :

```json
{
  "state": "tout ce qu'il faut pour continuer, secrets compris : aucun écran ne le reçoit",
  "table": "ce que tout le monde peut voir",
  "views": { "<id d'un joueur>": "ce que lui seul peut voir" },
  "finished": false
}
```

Les coups arrivent un par un, même quand plusieurs joueurs jouent en même temps. Mets dans chaque coup
de quoi le situer (ici, le numéro de la manche) : une page en retard ne doit pas jouer le tour suivant.
Un coup a 10 secondes pour répondre, et une réponse pèse 4 Mo au plus.

## La page

Elle charge `/kit/viginti.js`, servi par la table, qui apporte aussi le
[design system](../../design-system/README.md) (classes `vg-*`, couleurs, polices).

- `viginti.onState(écouteur)` donne `{ language, me, players, step, table, mine, finished }` à chaque
  changement. `me` est `null` sur l'écran partagé ; `mine` est la vue du joueur.
- `viginti.play(coup)` envoie un coup, et répond `false` s'il est refusé. La table affiche la raison.

À savoir :

- La page est isolée : pas de cookies, pas de `localStorage`, pas d'accès à la table. Ne compte pas sur Internet non plus.
  Mets les images et les sons dans `ui/`, et garde des adresses relatives.
- Sur un téléphone, la page prend la hauteur de son contenu : n'y utilise pas `100vh`. Sur l'écran
  partagé, elle a tout l'écran et ne reçoit aucun toucher.
- La table affiche déjà le nom du jeu, les erreurs et le bouton pour quitter.

## `games.json`

`format` vaut 1. `run` est le nom du programme, à la racine du fichier. Les `id` n'ont que des
minuscules, des chiffres et des tirets. Chaque nom est donné en français et en anglais. Une partie accepte 20 joueurs au plus.
`note` et `options` sont facultatifs ; sans `default`, le premier choix est proposé.
