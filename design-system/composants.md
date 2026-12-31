# Composants

Le balisage de chacun est dans `exemples.html`, à ouvrir dans un navigateur.

## BrandBar

Barre du haut de l’atelier : l’identité de Viginti, une seule fois par page.

- Médaillon (`viginti-embleme`) qui dépasse sous la barre, titre (`viginti-titre`), nom de la partie de Viginti, puis l’état d’enregistrement à droite.
- Le fond, le liseré d’or et l’arc gradué (`viginti-cadran`) ne se modifient pas et ne se répètent nulle part ailleurs.
- Le contenu du dessous laisse 34 px libres sous le médaillon.
- Un problème d’enregistrement prend `vg-bar-problem`, avec la raison en toutes lettres.

## Button

Bouton : un verbe, une action. L’action principale est unique dans son groupe.

- `vg-button` seul pour l’ordinaire ; `is-primary` pour l’action principale ; `is-danger` pour supprimer ; `is-icon` avec un `aria-label` pour une icône seule.
- `aria-pressed="true"` marque un choix actif : il prend la couleur `accent`.
- `is-stop` est réservé à « Tout couper », à la table.
- La hauteur suit le thème : `size-compact` à l’atelier, `size-touch` à la table. Ne la règle pas à la main.
- `vg-link` pour une action discrète, comme « Autres scènes du scénario ».

Écris le résultat attendu : « Garder la mienne », « Annuler la suppression ». Pas « OK » ni « Valider ».

## Chip

Lien vers une fiche, dans un texte ou dans une rangée de fiches citées.

- Le texte est le nom exact de la fiche.
- `is-missing` quand la fiche a été supprimée : le nom reste lisible, barré, sans lien.

## CommonScreen

Blocs de l’écran commun, lus de loin par toute la table.

- Le titre de la scène en `vg-name`, une seule fois. Rien sous 22 px.
- Le résultat d’un jet tient dans un cadran ; `is-good` ou `is-disaster` colore les crans, et le verdict est écrit.
- Jamais de jet secret, de pièce cachée ni de note du conteur.

## Dial

Cadran à vingt crans, repris de l’anneau du logo : minuteur et résultat d’un jet.

- `--fill`, de 0 à 100 %, allume les crans dans le sens des aiguilles.
- La couleur vient de `--tone` : or par défaut, `alert` quand il reste moins d’un quart du temps.
- La valeur est toujours écrite au centre. Un seul cadran en vue chez le conteur, deux au plus sur l’écran commun.

## DropZone

Zone où déposer des images et des sons, avec un bouton pour ceux qui préfèrent choisir.

- `is-over` pendant qu’un fichier survole la zone.
- Les échecs s’affichent dessous, dans un Notice, fichier par fichier.

## Field

Champ de saisie avec son libellé toujours visible au-dessus.

- `vg-field` entoure le libellé et le champ ; `vg-input` va sur `input`, `select` et `textarea`.
- Une liste déroulante a la même hauteur et les mêmes marges qu’un champ, avec le chevron à 12 px du bord. Ouverte, elle est habillée dans Chrome et Edge, et garde l’aspect du système ailleurs.
- L’indication grise donne un exemple (« Baratin +3 »), jamais le libellé.
- `vg-check` pour une case à cocher : le libellé entier est cliquable.
- À l’atelier, tout s’enregistre tout seul : pas de bouton « Enregistrer ».

## Gauge

Jauge de la fiche joueur : points, paliers ou cases, selon le jeu.

- Points avec moins et plus (Shadowrun, Cthulhu), paliers à toucher (fatigue d’Ars Magica), cases à remplir (moniteur de Shadowrun).
- Le niveau est écrit en haut à droite, en plus de la couleur.
- Chaque cible fait au moins `size-touch`.

## Hero

En-tête de la fiche joueur : le nom du personnage, sur le violet du logo.

- Le nom en `vg-name`, la nature du personnage en `vg-quiet`, le malus à droite s’il y en a un.
- Un seul en-tête par écran, sans autre décor que le filet d’or.

## Icon

Icônes au trait de 2 px, dans la couleur du texte qui les entoure.

- Dans le code, mets le SVG en ligne avec `vg-icon` : il suit `currentColor`. Les fichiers du groupe Icones servent aux documents et sont tracés en `text` de l’atelier.
- `play`, `pause`, `stop` et `star` sont pleines : ajoute `is-solid`.
- Une icône seule a toujours un `aria-label`. À l’atelier, préfère le mot à l’icône.
- Pas d’emoji.

## List

Liste d’éléments à ouvrir : un nom, puis une ligne sur son type ou son état.

- Chaque `vg-item` est un lien ou un bouton ; l’élément ouvert porte `aria-current`.
- La deuxième ligne prend `vg-quiet` pour un type, `vg-ready` ou `vg-warn` pour un état. L’état est toujours écrit : « Prête », « Manque : texte, ambiance ».
- Pas d’ombre ni de liseré de couleur sur les cartes.

## Map

Carte à dévoiler pièce par pièce, avec ses pions.

- Le conteur voit les pièces cachées en `map-hidden` avec leur nom ; les joueurs ne voient rien à leur place.
- Pion rond pour les joueurs, carré pour les autres : la forme double la couleur.
- `is-chosen` sur le pion qu’on déplace.

## Notice

Avis dans la page, quand la personne doit décider ou corriger quelque chose.

- Dis ce qui s’est passé, puis propose les issues en boutons, deux au plus.
- `role="alert"`. Pour une simple confirmation, prends plutôt Toast.
- À l’atelier : une phrase, puis les boutons dessous, dans un cadre `alert`.
- À la table, on doit comprendre sans s’arrêter de jouer : un repère `vg-notice-mark`, un titre court en `alert`, une ligne sur ce qui continue de marcher, et l’action principale à droite. Pas de fond rouge, qui bave dans la pénombre.

## Pad

Grand bouton d’effet sonore, à lancer sans viser.

- Montre d’abord les effets de la scène, puis les favoris ; le reste passe par la recherche. Jamais un mur de cinquante pads.
- `data-playing="true"` pendant que le son joue : fond `effect`.
- Au moins `size-pad` de haut, le nom du son pour seul texte.

## Rail

Menu de gauche de l’atelier : tout le contenu de la campagne, rangé par groupes.

- L’entrée ouverte porte `aria-current` : fond `soft` et repère `bronze`.
- Le nombre à droite compte les éléments ; ne l’affiche pas si le compte n’a pas de sens.
- Largeur : 248 px, 200 px sous 1100 px d’écran.

## Roll

Jet de dés : la demande du conteur, puis les jets que le joueur peut lancer.

- `vg-ask` apparaît en haut de la fiche tant que le conteur attend un jet.
- `vg-roll` : nom du jet, calcul en `vg-quiet`, score à droite.
- La difficulté n’est jamais montrée au joueur.

## Segments

Choix à segments : deux à quatre vues qui s’excluent, à la table.

- Un `vg-segments` avec `role="group"` et un `aria-label`, puis des `vg-button` avec `aria-pressed`.
- Au-delà de quatre choix, utilise une liste déroulante.

## SoundLevel

Son en cours, avec son volume et son arrêt.

- `vg-sound-music` ou `vg-sound-ambience` donne la couleur du nom et du curseur.
- Le remplissage du curseur suit la variable `--fill`, à mettre à jour avec la valeur.
- La couleur seule ne suffit pas : place la musique en premier et garde le nom du son.

## TableBar

Barre du haut du conteur : le logo, la campagne, puis les outils immédiats.

- Même violet et même or que la barre de l’atelier, en plus discret : le médaillon ne dépasse pas et il n’y a pas d’arc.
- Le nom de la campagne en `vg-name`. Les boutons gardent la police courante.
- « Tout couper » reste le dernier bouton à droite.

## Toast

Message bref en bas de l’écran, après une action qu’on peut annuler.

- « Supprimé : » et le nom, puis « Annuler la suppression ». On ne demande pas de confirmation avant de supprimer.
- `role="status"`, centré à 20 px du bas. Il reste jusqu’à ce qu’on le ferme.

## Transport

Barre de lecture en bas de la télécommande, toujours visible.

- Musique en cours et avancement, lecture, volume général, puis « Tout couper » à droite.
- « Tout couper » est le seul bouton plein en `alert` de l’écran.
- Sous 900 px, passe sur deux colonnes.

## Zone

Zone de l’écran du conteur, résumée dans la colonne de gauche.

- Une seule zone ouverte à la fois. Son résumé reste affiché et ne change pas de taille.
- Le résumé donne ce qu’il faut savoir sans ouvrir : trois ou quatre lignes, l’état à droite.
- Ordre fixe : Scénario, Univers et PNJ, Ambiance, Personnages, Actions, Table virtuelle.
