# Atelier de campagnes

L'outil de préparation, sur PC, au calme avant la partie. Il est séparé de la table
de jeu : l'atelier tourne sur un serveur de la maison, la table sur le Raspberry Pi.

## Ce qui marche

- **Campagnes** : nom, jeu, présentation.
- **Univers** : fiches de lieux, PNJ, groupes et secrets, avec recherche. Un PNJ a
  aussi « Comment le jouer » et ses jets utiles.
- **Liens** : taper `@` dans un texte pour citer une fiche. Chaque fiche montre
  celles qui la citent. Renommer une fiche ne casse aucun lien.
- **Enregistrement automatique**. Si la même fiche est modifiée à deux endroits,
  l'atelier demande quelle version garder.

À venir : images et sons, sessions et scènes, export et envoi vers la table.

## Installer avec Dockge ou Komodo

Créer une pile avec le contenu de [`compose.yaml`](compose.yaml), puis la démarrer.
L'atelier est sur `http://<serveur>:5090`. Le premier démarrage construit l'image
et prend quelques minutes.

- Le processeur doit avoir les instructions AVX, exigées par MongoDB. Pour vérifier :
  `grep -c avx /proc/cpuinfo` doit donner autre chose que 0.
- Il n'y a ni compte ni mot de passe : ne pas ouvrir le port sur Internet.

Pour mettre à jour, dans le dossier de la pile :

```sh
docker compose build --pull && docker compose up -d
```

## Sauvegarder

```sh
docker compose exec -T mongo mongodump --quiet --archive --gzip --db atelier > atelier.dump
docker compose exec -T mongo mongorestore --archive --gzip --drop < atelier.dump
```

La seconde commande remplace tout le contenu de l'atelier par celui de la sauvegarde.

## Développer

Il faut .NET 10, Node 22 ou plus récent, et Docker.

```sh
docker run -d --name atelier-mongo -p 127.0.0.1:27017:27017 mongo:8.0
dotnet run --project server/Atelier.Server
npm --prefix ui install && npm --prefix ui run dev
```

Tests : `dotnet test` (démarre son propre MongoDB) et `npm --prefix ui test`.

## Choix

- Un document MongoDB par fiche, avec un numéro de version : un enregistrement fait
  depuis une copie dépassée est refusé.
- Les textes sont en Markdown. Un lien vers une fiche s'écrit `[@Nom](fiche:id)`.
- Une suppression garde le document dans la base, avec une date de suppression.
