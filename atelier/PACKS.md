# Écrire un système de jeu

Un système de jeu est un **pack** : un fichier JSON qui dit de quoi une fiche est faite et
comment se lisent les dés. Il s'importe dans la page « Configuration » de l'atelier, part avec la campagne et
ne contient que des réglages, jamais de code. Le plus simple est de télécharger un pack de
Viginti (Ars Magica, L'Appel de Cthulhu, Shadowrun, Shadowrun Anarchy) et de le modifier.

Pas de texte de règles : le pack ne contient que des noms et des nombres.

```jsonc
{
  "format": 1,            // 2 avec « risk », « advantage », « rerollWith », « hinders », « bonus » ou « lists » ; 3 avec ce qui suit « Jets »,
                          // « limit », « hindersAtFirst », « for », « only », « boxes » dans une liste, « gives », ou des points sans « max »
  "id": "mon-jeu",        // réimporter le même identifiant remplace le pack
  "version": 1,           // à augmenter à chaque changement
  "name": "Mon jeu",
  "traits": [
    { "id": "attributes", "name": { "fr": "Attributs", "en": "Attributes" }, "min": 0, "max": 20, "start": 10,
      "traits": [{ "id": "str", "name": { "fr": "Force", "en": "Strength" } }] }
  ],
  "gauges": [{ "id": "hp", "name": "Points de vie", "type": "points", "start": 8, "max": 8 }],
  "dice": { "d20": { "name": "D20", "method": "sum", "die": 20 } },
  "rolls": [{ "id": "check", "name": "Test", "dice": "d20", "add": ["attributes"] }]
}
```

Un nom est un texte, ou un texte par langue : `{ "fr": "…", "en": "…" }`. Un identifiant
s'écrit en minuscules sans accent, avec des chiffres et des tirets.

## Groupes de personnages (`groups`)

Facultatif : `"groups": [{ "id": "magi", "name": { "fr": "Mages", "en": "Magi" } }]`. La table range
les personnages de l'équipe sous ces titres, dans cet ordre. Utile quand une équipe en a
beaucoup ; sans groupes, ils restent dans une simple liste.

## Jauges (`gauges`)

| `type` | Ce que c'est | Réglages |
|---|---|---|
| `points` | un nombre qui monte et descend | `start`, `max` (facultatif : sans lui, pas de maximum) |
| `boxes` | des cases à cocher | `max`, `penaltyEvery` : un malus de −1 toutes les N cases |
| `levels` | un seul état à la fois | `levels` : `name` et `penalty` de chaque état |
| `wounds` | des blessures qui s'ajoutent | `levels` : `name` et `penalty` de chaque gravité |

Une jauge `boxes` avec `"hinders": true` met les jets en désavantage dès qu'une case est cochée. Le
joueur peut corriger avant de lancer. Cela ne sert qu'avec des dés qui ont `advantage`.
Avec `"hindersAtFirst": true`, le désavantage suit chaque nouvelle case, jusqu'à ce que le joueur dise que c'est fini.

`limit` : le plus grand maximum qu'un personnage puisse avoir. `for` : la caractéristique sans laquelle la jauge ne
sert à rien ; elle est alors cachée.

Le maximum des points et des cases se change sur chaque fiche. Les malus s'appliquent aux
méthodes `sum` et `pool`, pas à `under`.

## Listes (`lists`)

Facultatif : ce qui s'écrit avec des mots sur la fiche, ligne par ligne (armes, contacts…). Chaque ligne a un
nom, et les champs (`fields`) que le pack prévoit :

```jsonc
"lists": [{ "id": "weapons", "name": "Armes", "fields": [
  { "id": "damage", "name": "Dégâts" },                                          // un texte
  { "id": "range", "name": "Portée", "type": "number", "max": 500 },
  { "id": "skill", "name": "Compétence", "type": "trait", "from": ["skills"] }   // à choisir dans un groupe
] }]
```

Le type `boxes` donne des cases à cocher sur la ligne (`max`). `"over": ["structure", "armor"]` affiche à côté la
somme de ces champs, au-delà de laquelle la case se coche ; un champ peut y être deux fois.

## Dés (`dice`)

| `method` | Lecture | Réglages |
|---|---|---|
| `sum` | dés + score, contre une difficulté | `die`, `count`, `doubleOn` (cette face relance et double), `botchOn` (cette face compte zéro et risque le désastre) |
| `under` | faire au plus son score | `die`, `levels` (degrés de réussite, `divide` : score divisé par), `critical`, `fumble` (`from`, et `below` si le score est trop bas), `bonusDice` |
| `pool` | autant de dés que le score, on compte les succès | `die`, `hitOn`, `glitchOn`, `explodeOn`, `advantage`, `risk` |

Sur un dé à dix faces, le zéro s'écrit `10`.

`advantage` : de combien `hitOn` baisse avec un avantage, et monte avec un désavantage.

`rerollWith` : la jauge de points qui en perd un pour relancer tous les dés du dernier jet. Les
complications restent celles du premier jet.

`risk` : des dés que le joueur échange contre des dés ordinaires de sa réserve, comme dans Shadowrun Anarchy :

- `hits` : ce que vaut chaque succès sur un dé de risque (2 par défaut) ;
- `complicationOn` : la face qui amène une complication ;
- `maxReduction` : combien de complications un personnage peut ignorer au plus ;
- `complications` : le nom de ce qui arrive avec une complication, deux, trois… `"fails": true` fait
  rater le jet quel que soit le nombre de succès, `"gives": { "anarchy": 1 }` ajoute des points ou coche des cases ;
- `levels` : les prises de risque proposées. `dice` donne le nombre de dés pour chaque réduction du risque,
  à partir de zéro ; s'il en manque, tous les dés sont de risque ;
- `start` : le rang du niveau proposé d'office, à partir de zéro ;
- `reductionFrom` : les lignes d'une liste qui réduisent le risque, proposées avec les jets qui leur vont :
  `{ "list": "assets", "trait": "applies", "value": "reduction" }`, où `trait` et `value` sont des champs.
  `only`, facultatif, est un champ de texte qui dit quand la ligne s'applique.

Le joueur voit alors la difficulté demandée avant de lancer, sauf si le MJ la cache.

## Jets (`rolls`)

- `dice` : un des identifiants de `dice`.
- `add` : ce qui fait le score. Une caractéristique ou une jauge, ou un groupe dans lequel le
  joueur choisit, ou plusieurs groupes : `["attributes", ["skills", "knowledge"]]`.
- `limit` : le nombre de succès à ne pas dépasser, une caractéristique ou un groupe.
- `divide` : ce par quoi le total est divisé.
- `bonus` : une case à cocher à la place du bonus libre : `{ "name": "Spécialisation", "value": 2 }`.
  Avec `"from": { "list": "…", "trait": "…" }`, les lignes qui vont avec le jet sont rappelées à côté.

- `gives` : la jauge de l'équipe qui reçoit les succès du jet.

## Sortes de personnages (`kinds`)

Facultatif : `"kinds": { "name": "Métatype", "options": [{ "id": "troll", "name": "Troll", "max": { "strength": 6 } }] }`.
Chaque personnage en choisit une, la première d'office. `max` change le maximum de caractéristiques, `start` le
départ de jauges.

## Points de l'équipe (`teamGauges`)

Facultatif : des points communs à toute l'équipe, comme `[{ "id": "planning", "name": "Plan", "standsFor": "anarchy" }]`.
`standsFor` : la jauge de points qu'ils remplacent pour relancer les dés.

## Dommages (`damage`)

Facultatif : ce que fait un coup. Chaque sorte de dommages donne les caractéristiques qui y résistent (`add`), et les
blessures, de la plus légère à la plus grave. Une blessure est cochée quand les dommages dépassent cette somme plus
`over`. Quand ses cases sont pleines, la suivante est cochée.

```jsonc
"damage": [{ "id": "physical", "name": "Physiques", "add": ["strength", "armor"],
  "wounds": [{ "gauge": "light", "over": 0 }, { "gauge": "severe", "over": 3 }] }]
```

## Règles des jets (`rules`)

Facultatif : ce qui change certains jets. Le joueur voit `name` avant de lancer.

- `for` : des jets, ou des caractéristiques qu'ils utilisent. `except` : des jets à laisser de côté. Sans `for`, la
  règle est un simple rappel sur la fiche, à côté des dommages.
- `when` : seulement si une caractéristique est assez basse, `{ "trait": "essence", "atMost": 5 }`.
- `hits` : des succès en plus ou en moins. `advantage` : −1 propose d'office le désavantage, 1 l'avantage.
- `minRisk`, `harder` : des jauges de points. La première donne le nombre minimum de dés de risque, la seconde
  s'ajoute aux succès à obtenir.
- `complications` : ce qu'une complication, deux, trois… amènent en plus de leur effet ordinaire, écrit comme dans `risk`.

## Ordre de tour (`initiative`)

Facultatif : l'identifiant du jet qui donne l'initiative en combat, ou de la caractéristique quand on ne lance
pas de dé, comme `"initiative": "dex"` dans L'Appel de Cthulhu. Sans cette ligne, la table prend le jet
nommé `initiative` s'il existe ; sinon, le MJ écrit les valeurs lui-même. Le plus haut agit en premier.
