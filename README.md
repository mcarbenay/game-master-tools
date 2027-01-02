# game-master-tools

Outils pour maîtres de jeu de rôle. Le premier module est la gestion d'ambiance :
un Raspberry Pi joue le son, et n'importe quel écran du réseau local sert de
télécommande.

## L'accueil

Quand rien n'est lancé, la tablette du MJ montre l'accueil : une seule liste, avec une recherche,
pour les campagnes, rangées par jeu de rôle, et les autres jeux, rangés par catégorie. À droite,
la fiche de ce qui est choisi : l'équipe et la session pour une campagne. « Ambiance seule »
ouvre les sons rangés sur la table. En haut, « Équipes » et « Réglages » restent à portée,
pendant une partie aussi.

Une campagne se prépare dans l'[atelier](atelier/README.md). Elle s'installe depuis un
fichier `.vcampaign`, ou directement depuis l'atelier en indiquant son adresse. La
réinstaller la met à jour ; la table dit lesquelles ont changé dans l'atelier. Elle est rangée dans `~/game-master-tools/campagnes`.

## Écran partagé, MJ et joueurs

`http://<adresse du Pi>:5080/screen` s'ouvre sur la télé. Au repos, il affiche un QR code :
le premier appareil qui le scanne devient le MJ, les suivants sont des joueurs. En partie,
il montre le titre et l'illustration de la scène, et le MJ peut rappeler le QR code ou
passer l'écran au noir. Le MJ ajoute ses autres tablettes et passe la main depuis ses réglages.

Les appareils sont reconnus à l'adresse du Pi : lui réserver une adresse fixe dans la box.

## Ce qui marche

- **Musiques** : une à la fois, en boucle ou non, avec fondu enchaîné de 3 s.
- **Sons de fond** : plusieurs à la fois, en boucle, avec un volume chacun.
- **Effets** : jusqu'à 16 superposés.
- **Scènes** : une musique, des sons de fond avec leur volume et les effets utiles,
  lancés d'un geste. La zone « Ambiance » montre celle du scénario en cours et les
  ambiances générales, pour quand la partie dérape ; les autres se déplient.
- **Favoris** : les effets toujours à portée, quelle que soit la scène.
- **Variantes** : `tonnerre 1.wav`, `tonnerre 2.wav`… donnent un seul bouton, qui
  en joue une au hasard.
- **Fiches et jets** : chaque joueur remplit sa fiche sur son téléphone et lance les dés de
  l'application, ou saisit ceux qu'il a lancés sur la table. Le MJ suit les jauges, demande
  un jet avec une difficulté cachée et fait ses jets secrets. Les règles viennent du
  [système de jeu](atelier/PACKS.md) choisi dans l'atelier.
- **Dés en 3D** : sur l'écran partagé, les dés de chaque lanceur roulent dans sa colonne, par-dessus
  la scène, puis se rangent et montrent son résultat pendant 30 secondes. Les vrais dés saisis un par un y roulent aussi.
  Le tirage vient toujours du serveur : l'animation ne fait que le montrer. Les jets secrets n'y
  passent pas, et un écran sans 3D garde les chiffres.
- **Personnages** : une équipe peut en avoir beaucoup, rangés par groupes quand le système de jeu
  en donne (mages, compagnons et servants dans Ars Magica). Un personnage appartient à un ou
  plusieurs joueurs, ou peut être joué par tous. En partie, le MJ ne voit que ceux de ce soir, et
  fait entrer les autres. Les fiches se remplissent aussi entre deux parties.
- **Équipes et journal** : une équipe garde ses joueurs, ses personnages et sa
  progression dans chaque campagne. Le journal note tout seul les parties, les scènes, les
  jets et les blessures ; le MJ et les joueurs y ajoutent leurs notes. Une équipe s'exporte
  dans un fichier `.vteam`, et l'atelier en reçoit une copie après chaque partie.
- **Images et sons des personnages** : chaque joueur prépare les siens depuis son téléphone,
  à la création du personnage ou plus tard, même hors partie
  (portrait, cri de guerre, expression favorite), et le MJ ceux de l'équipe
  à la page « Équipes ». Un son dure
  10 secondes au plus et sort par les enceintes de la table ; chaque joueur attend ensuite
  30 secondes, durée que le MJ règle. Le MJ coupe les sons d'un joueur ou de tous, et pose
  une image sur l'écran partagé, en carte par-dessus la scène : elles forment une main de cartes en bas, et il en agrandit une au besoin. Tout part avec l'équipe, dans son fichier et dans l'atelier.
- **Minuteur et compteurs** : le MJ lance une durée, la suspend ou ajoute une minute, et compte
  ce qu'il veut (une alarme, des jours). Les joueurs ne voient que ce qu'il leur montre, sur
  l'écran partagé et leurs téléphones. Les compteurs sont gardés avec l'équipe.
- **Autres jeux** : les jeux de société sont dans la liste de l'accueil. Avant la partie, chacun prend place autour de la table. Chaque jeu a sa fiche :
  une image, un texte, le nombre de joueurs et l'âge conseillé. Les jeux ajoutés y déclarent la leur.
- **Yams** : de 1 à 8 joueurs, MJ compris,
  chacun sur son téléphone : il lance, touche les dés à garder et choisit sa case. L'écran partagé montre
  la feuille de scores et les dés qui roulent. On peut aussi saisir de vrais dés, et le MJ peut jouer pour
  quelqu'un qui n'a pas de téléphone. La partie reprend où elle en était après un redémarrage.
  Points : brelan et carré valent le total des dés, full 25, petite suite 30, grande suite 40, yams 50,
  et 35 de bonus à partir de 63 dans la partie haute.
- **Poker** : Texas Hold'em sans limite, de 2 à 10 joueurs, jusqu'à ce qu'un seul ait tous les jetons (fictifs).
  Chacun garde ses cartes sur son téléphone, face cachée tant qu'il ne les touche pas ; l'écran partagé
  montre le tapis, les mises et les cartes communes. La table distribue, compte les pots, même quand
  plusieurs joueurs sont à tapis, et fait monter les blindes. Le MJ peut passer le tour d'un téléphone
  qui ne répond pas, sans voir ses cartes.
- **Belote** : la classique, à quatre, en deux équipes, en 500 à 2000 points, avec ou sans les annonces.
  Chacun a son jeu sur son téléphone, où seules les cartes permises se jouent ; l'écran partagé montre le
  tapis, l'atout et les scores. La table compte le dix de der, la belote, le capot, le dedans et les litiges.
- **Tarot** : à quatre ou à cinq, avec les quatre contrats. À cinq, le preneur appelle un roi, et son
  associé reste secret jusqu'à ce que la carte tombe. La table gère le chien, l'écart, l'Excuse, les
  poignées, le petit au bout et le chelem, puis compte les points.
- **Petits chevaux** : de 2 à 4 joueurs, avec 1 à 4 chevaux chacun. L'écran partagé montre le plateau, le dé qui
  roule et les chevaux qui avancent case par case ; chacun lance et choisit son cheval sur son téléphone. Un 6 sort
  un cheval et rejoue, on ne saute pas par-dessus un autre, et tomber dessus le renvoie à l'écurie. L'échelle
  se monte vite, du nombre du dé, ou à l'ancienne, marche par marche. Un vrai dé marche aussi, et le MJ peut
  jouer pour quelqu'un qui n'a pas de téléphone.
- **Jeux ajoutés** : d'autres applications peuvent fournir leurs propres jeux, installés depuis un fichier
  dans les réglages. La table garde les joueurs, les écrans et la partie en cours.
  [Comment en écrire un](https://github.com/viginti-app/game-server-template).
- **Cartes** : lancer une scène ouvre sa carte sur l'écran partagé. Le MJ y révèle les
  pièces une par une et déplace les pions. Les joueurs ne reçoivent que ce qui est révélé :
  l'image elle-même est découpée par le serveur. L'état de la carte est gardé d'une séance
  à l'autre, même si la campagne est réinstallée ; la retirer de la table l'efface.
  Le MJ y pose, tourne ou retire des objets en cours de partie ; un objet qu'on ne traverse pas
  refuse un pion, sauf si le MJ insiste. Un pion montre l'image choisie pour lui, sinon le portrait, et peut
  être caché aux joueurs. Ses états se lisent en pastilles sur son bord, les bonus en haut, les malus en
  bas : seize sont fournis, le MJ ajoute les siens. Ceux d'un personnage de joueur le suivent de carte en carte.
  Ils se donnent aussi sans carte, depuis sa fiche : ils restent alors d'une séance à l'autre, jusqu'à ce que le MJ
  les retire, avec un compteur si besoin (doses, charges, gravité). Le joueur les lit sur son téléphone.
  Il dévoile aussi la carte à la main, au pinceau ou en entourant une zone, mesure une distance, un cercle, un cône ou
  une ligne, montre un point du doigt et cadre l'écran partagé sur une partie de la carte.
- **Combats** : l'ordre de tour s'affiche sur l'écran partagé, le pion qui agit est entouré. L'initiative vient du
  système de jeu : un jet demandé sur les téléphones, ou une valeur de la fiche ; le MJ peut aussi la saisir. Un état
  peut durer quelques rounds, puis s'enlève seul. Les pions cachés n'apparaissent pas dans la liste.
- **Lumière** : lancer une scène donne ses couleurs (une à trois) et son mouvement (bougie, flammes, orage,
  respiration, eau) aux lampes [WLED](https://kno.wled.ge) de la table. Elles se cherchent et
  s'ajoutent dans les réglages. Le rôle « Éclairage d'ambiance » se donne à un WLED entier ou à
  certains de ses segments ; la table ne touche pas aux autres. Le MJ règle la luminosité ou
  éteint, et tout revient comme avant à la fin de la partie. Une lampe débranchée ne bloque
  rien : elle prend la lumière du moment à son retour.
- **Scénario, univers et PNJ** : l'écran du MJ montre le texte et les rappels de la
  scène, le scénario de la session, les PNJ de la scène avec « Comment le jouer » et
  leurs jets utiles, et une recherche dans tout l'univers. Le Pi ne donne ces textes
  qu'au MJ.
- Un volume par catégorie, un volume général et un bouton « Tout couper ».
- Le choix de la sortie audio. Si elle est débranchée, le son passe sur une
  autre, puis revient quand elle est rebranchée.
- Les écrans connectés restent synchronisés.

Formats : WAV, MP3, FLAC, OGG, Opus, M4A et AAC. Pour une boucle sans raccord,
préférer WAV, FLAC ou OGG.

## Langues

L'interface existe en français et en anglais. Sur la table, le MJ choisit la langue de
tous les écrans dans les Réglages. Dans l'atelier, chacun choisit la sienne sur la page
« Configuration » ; au départ, c'est celle du navigateur.

Dans le code, un texte affiché s'écrit en français, avec `` t`…` `` dans les interfaces et
`Texts.Say($"…")` dans les serveurs. Sa traduction va dans `i18n/en.ts` ou `Texts.cs`.
`node tools/check-texts.mjs` signale celles qui manquent. Les adresses des pages et des
serveurs sont en anglais.

## Installer sur le Raspberry Pi

Il faut un système 64 bits. .NET n'a pas besoin d'être installé.

```sh
tar xzf game-master-tools-pi64.tar.gz
./game-master-tools/installer.sh
```

## Mettre à jour

Quand une nouvelle version existe, un point apparaît sur le bouton des réglages de
la télécommande. « Mettre à jour » la télécharge, la vérifie et redémarre le
service ; le son s'arrête pendant ce temps. Si elle ne répond pas, le Pi remet
l'ancienne. Rien ne s'installe tout seul, et sans Internet tout continue de marcher.

L'archive ci-dessus peut aussi se réinstaller à la main. Dans tous les cas, les
sons, les scènes et les réglages sont conservés.

| Pour | Commande |
|---|---|
| Voir les messages | `journalctl --user -u game-master-tools -f` |
| Redémarrer | `systemctl --user restart game-master-tools` |
| Arrêter | `systemctl --user stop game-master-tools` |

## Ranger ses sons

Tout est dans `~/game-master-tools` :

```
sons/musiques/     sons/ambiances/     sons/effets/
reglages.json
```

Un sous-dossier devient un groupe à l'écran : `sons/musiques/taverne/danse.flac`
apparaît dans le groupe « Taverne ». Les nouveaux fichiers sont détectés tout seuls.

### Ajouter un dossier du réseau

Monter d'abord le partage sur le Pi, arrêter le service, puis compléter
`folders` dans `reglages.json` :

```json
"folders": [
  { "path": "/home/pi/game-master-tools/sons" },
  { "path": "/mnt/nas/jdr", "copyBeforePlaying": true }
]
```

`copyBeforePlaying` copie chaque fichier sur le Pi avant de le jouer, pour qu'une
coupure du réseau n'arrête pas le son. Les ajouts sur un partage ne sont pas
toujours détectés : utiliser « Relire les dossiers de sons » dans les réglages.

## Sécurité

Deux codes de 4 à 8 chiffres, facultatifs, se choisissent dans les réglages :

- **Code de la table** : demandé à chaque démarrage, ou après « Verrouiller la table ». Tant qu'il n'est
  pas donné, le Pi ne répond à rien d'autre. N'importe quel appareil de la maison peut le donner.
- **Code du contenu privé** : il montre, sur la tablette du MJ où il est donné et pendant 15 minutes, les jeux
  ajoutés qui se déclarent privés (`"private": true` dans leur `games.json`). Sans lui, rien ne dit qu'ils
  existent.

Après cinq erreurs, il faut attendre une minute entre deux essais. Un code oublié s'efface depuis le Pi :
`touch ~/game-master-tools/reset-codes`, puis redémarrer le service. Les deux codes sont alors retirés.
Ils protègent des curieux de la maison, pas de quelqu'un qui a accès au Pi.

La table reconnaît chaque appareil, et seul le MJ
peut lancer une partie, piloter le son ou mettre à jour. Mais tant qu'il n'y a pas de MJ,
le premier appareil du réseau local peut prendre ce rôle. Ne pas exposer le port 5080
sur Internet.

Si le MJ a perdu tous ses appareils, `touch ~/game-master-tools/nouveau-mj` sur le Pi
permet au prochain qui ouvre la table de reprendre le rôle.

## Développer

Il faut .NET 10 et Node 22.

```sh
dotnet run --project server/GameMaster.Server -- --donnees ./donnees
npm --prefix ui install && npm --prefix ui run dev     # http://localhost:5173
dotnet test
deploy/publier-pi.sh "$(tools/version.sh)"              # archive pour le Pi
```

À chaque fusion sur `main`, GitHub lance les tests, essaie
l'application sur une machine ARM et met une nouvelle version en téléchargement.
Les Pi déjà installés la proposent alors.

La table et l'atelier sont toujours publiés ensemble, avec le même numéro de version, qui
augmente à chaque fusion (`tools/version.sh`).

- `server/GameMaster.Server/Ambiance` : bibliothèque, mixage et commandes reçues.
  Chaque futur module aura son dossier à côté.
- `server/GameMaster.Server/Discovery` : la table s'annonce sur le réseau local en mDNS
  (`_viginti._tcp`), pour que les applications la trouvent sans son adresse.
- `server/GameMaster.Server/Ambiance/Lights` : les lampes WLED, par leur API JSON sur le réseau local.
- `server/GameMaster.Server/Table` : accueil, campagnes installées et partie en cours.
- `server/GameMaster.Server/Characters` : les fiches et la lecture des dés.
- `server/GameMaster.Server/Teams` : les équipes, leur journal, leurs images et leurs sons, et l'envoi vers l'atelier.
- `server/GameMaster.Server/Maps` : la carte ouverte, ses objets, les états des pions, les combats et ce que les joueurs en voient.
- `server/GameMaster.Server/People` : MJ, joueurs, appareils et écran partagé.
- `server/GameMaster.Server/Locks` : les codes de la table et du contenu privé.
- `server/GameMaster.Server/Updates` et `deploy/lancer.sh` : mises à jour. Le serveur
  prépare la nouvelle version, le lanceur l'essaie puis la garde ou revient en arrière.
- `ui/src/storyteller` : l'écran du MJ, avec ses six zones. Ce qui n'existe pas encore
  est dessiné, mais grisé.
- `ui/src/dice` : les dés en 3D de l'écran partagé. `kits.ts` décrit leur aspect.
- `ui/src/ambiance` : le son et les scènes, en React.
- `ZoneMixer` représente ce qu'on entend à un endroit. Il n'y en a qu'un
  aujourd'hui ; des enceintes réservées aux effets en seraient un deuxième.

## Licence

Viginti est sous [licence MIT](LICENSE). Les polices de `design-system/polices` gardent la leur, l'OFL.
