# Viginti : l'atelier

Viginti, « vingt » en latin, réunit l'atelier et la table de jeu. L'atelier est l'outil
de préparation, sur PC, au calme avant la partie. Il est séparé de la table :
il tourne sur un serveur de la maison, la table sur le Raspberry Pi.

## Ce qui marche

- **Campagnes** : nom, jeu, présentation.
- **Univers** : fiches de lieux, PNJ, groupes et secrets, avec recherche. Un PNJ a
  aussi « Comment le jouer » et ses jets utiles.
- **Liens** : taper `@` dans un texte pour citer une fiche. Chaque fiche montre
  celles qui la citent. Renommer une fiche ne casse aucun lien.
- **Images des PNJ et des lieux** : choisies dans la bibliothèque commune ou envoyées
  depuis la fiche. À la table, le MJ les voit sur la fiche et peut les montrer aux joueurs,
  en carte posée sur l'écran partagé, qu'il agrandit au besoin.
- **Enregistrement automatique**. Si la même fiche est modifiée à deux endroits,
  l'atelier demande quelle version garder.

- **Bibliothèque commune** : les images et les sons d'un dossier, avec mots-clés et
  recherche, partagés par toutes les campagnes.
- **Images et sons** d'une campagne : choisis dans la bibliothèque ou déposés sur la page.
- **Ambiances** : une musique, des fonds sonores, des effets et une couleur de lumière.
- **Sessions** : le scénario expliqué au conteur, puis les scènes, en fil ou en plan
  de lieux au choix des joueurs. Chaque scène réunit texte, fiches, ambiance et
  illustration ou carte, et signale ce qui lui manque.
- **Cartes** : une image ou un plan simple, découpé en pièces que l'écran commun dévoilera
  une à une, avec le départ des joueurs et les pions à placer.
- **Étapes génériques** : des scènes proposées dans toutes les sessions.

- **Systèmes de jeu** : des packs à importer, qui disent de quoi une fiche est faite et comment
  se lisent les dés. Ars Magica 5e, L'Appel de Cthulhu 7e et Shadowrun 5e sont fournis ;
  [PACKS.md](PACKS.md) explique comment en écrire un. Le pack part avec la campagne.
- **Couvertures** : les campagnes sont des livres sur une étagère. La couverture se choisit dans
  « Présentation », parmi les images de la campagne.
- **Équipes** : la table envoie une copie de chaque équipe après les parties. On y relit les
  fiches, le journal et, pour chaque campagne, les scènes déjà jouées.
- **Export et import** : une campagne et ses médias dans un seul fichier `.campagne`,
  pour la sauvegarder ou la passer à un autre atelier.

À venir : envoi vers la table.

## Installer avec Komodo

Créer une pile `viginti` avec le contenu de [`compose.yaml`](compose.yaml), adapter les deux
lignes marquées « À adapter », puis la démarrer.
L'atelier est sur `http://<serveur>:5090`.

- MongoDB est en 4.4, la dernière version qui tourne sans les instructions AVX. Elle ne
  reçoit plus de correctifs : garder l'atelier sur le réseau local, sans ouvrir le port
  de la base.
- Il n'y a ni compte ni mot de passe : ne pas ouvrir le port sur Internet.

Pour mettre à jour, dans le dossier de la pile :

```sh
docker compose pull && docker compose up -d
```

GitHub publie l'image `ghcr.io/viginti-app/viginti-atelier` à chaque changement de
`main`. Pour revenir en arrière, remplacer `latest` par l'identifiant complet d'un commit.

## Ranger la bibliothèque

Tous les sous-dossiers sont lus, et leurs noms servent à la recherche. Un son est une
musique, sauf dans un dossier `ambiances` (ou `fonds`) ou `effets` (ou `bruitages`).
Le type et les mots-clés se changent ensuite dans l'atelier, qui ne modifie ni ne
supprime jamais un fichier existant.

- Le dossier est relu toutes les dix minutes, ou avec « Relire le dossier ».
- Un fichier est reconnu à son contenu : le renommer ou le déplacer ne casse rien.
- Images : JPEG, PNG, WebP, GIF, AVIF. Sons : WAV, MP3, FLAC, OGG, Opus, M4A, AAC.
- Si le NAS est monté après le démarrage de la pile, redémarrer la pile.

## Passer une campagne à un autre atelier

« Exporter la campagne », dans la page Présentation, télécharge un fichier `.campagne`.
« Importer une campagne », sur la page des campagnes, le relit. Si la campagne est déjà là :

- **Remplacer** garde l'ancienne version sous le nom « … (avant l'import du …) ».
- **Garder les deux** ajoute une copie indépendante.

Il n'y a pas de fusion. Les médias déjà présents ne sont pas copiés une seconde fois, et
gardent leur nom et leurs mots-clés d'ici.

Le fichier est un zip : les textes dans `campagne.json`, les images et les sons dans
`medias/`. À l'import, il attend dans le dossier temporaire du conteneur : prévoir sa
taille en place libre sur le disque du serveur.

## Sauvegarder

La base contient les textes, les ambiances et les mots-clés, pas les fichiers du NAS.

```sh
docker compose exec -T mongo mongodump --quiet --archive --gzip --db atelier > atelier.dump
docker compose exec -T mongo mongorestore --archive --gzip --drop < atelier.dump
```

La seconde commande remplace tout le contenu de l'atelier par celui de la sauvegarde.

## Développer

Il faut .NET 10, Node 22 ou plus récent, et Docker.

```sh
docker run -d --name atelier-mongo -p 127.0.0.1:27017:27017 mongo:4.4
dotnet run --project server/Atelier.Server
npm --prefix ui install && npm --prefix ui run dev
```

La bibliothèque est alors dans `server/Atelier.Server/donnees/bibliotheque`, à créer.

L'image se construit depuis la racine du dépôt :

```sh
docker build --build-context design=design-system --build-arg VERSION="$(tools/version.sh)" -t viginti-atelier atelier
```

Tests : `dotnet test` (démarre son propre MongoDB) et `npm --prefix ui test`.

## Choix

- Un document MongoDB par fiche, avec un numéro de version : un enregistrement fait
  depuis une copie dépassée est refusé.
- Les textes sont en Markdown. Un lien vers une fiche s'écrit `[@Nom](fiche:id)`.
- Une image ou un son a pour identifiant l'empreinte SHA-256 du fichier.
- Une suppression garde le document dans la base, avec une date de suppression.
