# Écrire un système de jeu

Un système de jeu est un **pack** : un fichier JSON qui dit de quoi une fiche est faite, comment se lisent les dés et ce
qui en découle. Il s'importe dans la page « Configuration » de l'atelier et part avec la campagne. Il ne contient que des
réglages et de petites formules, jamais de code. Le plus simple est de partir d'un pack de Viginti (Ars Magica, L'Appel de
Cthulhu, Shadowrun, Shadowrun Anarchy), à télécharger dans la même page, ou de [l'exemple à vingt
faces](exemples/vingt-faces.json), et de le modifier.

Pas de texte de règles : le pack ne contient que des noms et des nombres.

```jsonc
{
  "format": 4,
  "id": "mon-jeu",        // réimporter le même identifiant remplace le pack
  "version": 1,           // à augmenter à chaque changement
  "name": "Mon jeu",
  "traits": [
    { "id": "attributes", "name": { "fr": "Attributs", "en": "Attributes" }, "min": 0, "max": 20, "start": 10,
      "traits": [{ "id": "str", "name": { "fr": "Force", "en": "Strength" } }] }
  ],
  "gauges": [{ "id": "hp", "name": "Points de vie", "type": "points", "start": "str", "max": "str" }],
  "dice": {
    "d20": {
      "name": "D20",
      "throws": [{ "id": "die", "die": 20 }],
      "total": "sum(die) + score",
      "outcomes": [
        { "name": "", "when": "not asked" },
        { "name": "Réussi", "when": "sum(die) + score >= difficulty", "tone": "good" },
        { "name": "Raté", "tone": "bad" }
      ]
    }
  },
  "rolls": [{ "id": "check", "name": "Test", "dice": "d20", "add": ["attributes"] }]
}
```

Un nom est un texte, ou un texte par langue : `{ "fr": "…", "en": "…" }`. Un identifiant s'écrit en minuscules sans
accent, avec des chiffres et des tirets.

À l'import, l'atelier vérifie tout, et dit où est la première erreur : un nom inconnu, une formule mal écrite, un calcul
qui dépend de lui-même.

Les packs des formats 1 à 3, d'avant les formules, ne sont plus lus : il faut les réécrire.

## Formules

Là où ce guide dit « formule », on peut écrire un nombre, ou un calcul entre guillemets : `"floor((str - 10) / 2)"`.

- **Noms** : l'identifiant d'une caractéristique, d'une jauge (ses points, ses cases cochées, le rang de son niveau ou le
  nombre de ses blessures) ou de points de l'équipe. Les autres noms disponibles sont cités plus bas.
- **Calcul** : `+ - * /` et les parenthèses. Le moins s'écrit avec des espaces, parce qu'un nom peut contenir un tiret :
  `str - 1`. Une division par zéro donne zéro. Un résultat est arrondi en dessous là où il faut un nombre entier.
- **Comparaisons** : `= != < <= > >=`, puis `and`, `or`, `not`. Le vrai vaut 1, le faux 0.
- **Fonctions** : `min`, `max`, `abs`, `floor` (en dessous), `ceil` (au-dessus), `round`, `if(condition, oui, non)`,
  `pick(rang, a, b, c…)` qui prend une valeur de la liste, à partir de zéro, et la dernière si le rang est plus grand.
- **Jauges** : `full(hp)` est le maximum d'une jauge. `fresh(light)` est vrai tant que la dernière case cochée compte
  encore (voir `fresh` plus bas).
- **Dés**, une fois lancés : `sum(die)`, `highest(die)`, `lowest(die)`, `size(die)` (combien de dés),
  `count(die >= 5)` (combien montrent une telle face) et `first(die = 1)` (pareil, sans les dés relancés).

Un nom affiché après le jet peut contenir une formule entre accolades : `"{hits} succès"`.

Avec de vrais dés, la table demande seulement combien de dés montrent les faces utiles quand les formules n'emploient que
`count`, `first` et `size`. Avec `sum`, `highest` ou `lowest`, elle demande chaque dé.

## Groupes de personnages (`groups`)

Facultatif : `"groups": [{ "id": "magi", "name": { "fr": "Mages", "en": "Magi" } }]`. La table range les personnages de
l'équipe sous ces titres, dans cet ordre. Utile quand une équipe en a beaucoup ; sans groupes, ils restent dans une simple
liste.

## Caractéristiques (`traits`)

Des groupes, avec `min`, `max` et `start` (le départ). Une caractéristique peut avoir son propre `start`. Si c'est une
formule, elle est calculée et suit les autres : `{ "id": "str-mod", "name": "Mod. de Force", "start": "floor((str - 10) / 2)" }`.
Elle se corrige quand même sur la fiche ; l'écart est alors gardé et s'ajoute au calcul.

## Jauges (`gauges`)

| `type` | Ce que c'est | Réglages |
|---|---|---|
| `points` | un nombre qui monte et descend | `start`, `max` (facultatif : sans lui, pas de maximum) |
| `boxes` | des cases à cocher | `start`, `max` |
| `levels` | un seul état à la fois | `levels` : `name` et `penalty` de chaque état |
| `wounds` | des blessures qui s'ajoutent | `levels` : `name` et `penalty` de chaque gravité |

- `start` et `max` sont des formules. Le maximum se change sur chaque fiche ; s'il est calculé, l'écart s'ajoute au calcul.
- `limit` : le plus grand maximum qu'un personnage puisse avoir.
- `penalty` : pour des points ou des cases, ce qu'ils ajoutent au malus, comme `"-floor(stun / 3)"`. La somme de tous les
  malus s'appelle `penalty` dans les formules des dés. Elle ne compte que si `score` l'emploie.
- `fresh` : le texte affiché quand une case vient d'être cochée, jusqu'à ce que le joueur dise que c'est fini.
- `overflow` : la jauge qui reçoit ce qui ne tient plus dans celle-ci.
- `for` : la caractéristique sans laquelle la jauge ne sert à rien ; elle est alors cachée.

## Listes (`lists`)

Facultatif : ce qui s'écrit avec des mots sur la fiche, ligne par ligne (armes, contacts…). Chaque ligne a un nom, et les
champs (`fields`) que le pack prévoit :

```jsonc
"lists": [{ "id": "weapons", "name": "Armes", "fields": [
  { "id": "damage", "name": "Dégâts" },                                          // un texte
  { "id": "range", "name": "Portée", "type": "number", "max": 500 },
  { "id": "skill", "name": "Compétence", "type": "trait", "from": ["skills"] }   // à choisir dans un groupe
] }]
```

Le type `boxes` donne des cases à cocher sur la ligne (`max`). `"over": ["structure", "armor"]` affiche à côté la somme de
ces champs, au-delà de laquelle la case se coche ; un champ peut y être deux fois.

## Dés (`dice`)

Chaque façon de lancer les dés se décrit dans l'ordre où elle se joue.

**Avant le jet**

- `score` : ce que le personnage apporte. `name`, `value` (une formule, où `base` est la somme de ce que le jet ajoute),
  `usual` (proposé au MJ, qui lance sans fiche), `signed` pour un bonus, affiché avec son signe. Sans `score`, c'est `base`.
- `difficulty` : ce que le MJ peut demander. `name`, `start`, `levels` pour choisir par nom
  (`{ "name": "Majeure", "value": 2 }`), `told` si le joueur doit la connaître avant de lancer.
- `settings` : des nombres qu'un jet ou une règle peut changer, avec leur valeur habituelle : `{ "divide": 1 }`.
- `choices` : ce que le joueur décide. Chacun a `id`, `name` et `type` :
  - `check` : une case à cocher, qui vaut 1 ou 0 ;
  - `number` : un nombre, avec `start`, `min` et `max` (sans eux, de 0 à 100). Des `options` peuvent être proposées
    au-dessus, chacune avec `name` et `value` ; `usual` est le rang de celle qui est prise d'office ;
  - `pick` : une des `options`. `start` dit laquelle est prise d'office.

  `from` rappelle les lignes d'une liste qui vont avec le jet : `{ "list": "assets", "trait": "applies" }`, où `trait` est
  le champ qui nomme une caractéristique du jet. Avec `value`, un champ de nombre, chaque ligne se coche et s'ajoute ;
  `only` est un champ de texte qui dit quand elle s'applique. `playersOnly` cache le choix au MJ qui lance sans fiche.

**Le lancer** (`throws`) : une ou plusieurs sortes de dés, dans l'ordre.

- `id`, `die` (le nombre de faces), `count` (combien, un par défaut), `name` pour qui lance de vrais dés.
- `again` : les faces qui font relancer un dé, qui s'ajoute, comme `"face = 6"`. Avec `"doubles": true`, il remplace le
  premier et compte double.
- `zero` : les faces qui ne comptent pour rien, sauf sur un dé relancé. Sur un dé à dix faces, le zéro s'écrit `10`.
- `tens` : pour un dé à cent faces, combien de dés de dizaines en plus. Chacun donne un autre résultat.
- `good`, `bad` : les faces à montrer en vert et en rouge. `accent` : ces dés ont une autre allure.

Une sorte de dés peut dépendre des précédentes : `"count": "if(sum(stress) = 0, botch-dice, 0)"`.

**La lecture**

- `values` : les valeurs tirées des dés, chacune avec son nom, à réutiliser ailleurs.
- `total` : le grand nombre affiché.
- `outcomes` : les résultats possibles, avec `name`, `when` et `tone` (`good`, `bad` ou `disaster`). Le premier dont
  `when` est vrai l'emporte. `total` remplace le grand nombre par un texte.
- `also` : ce qui s'ajoute au résultat, comme une complication. `notes` : ce qui s'explique dessous. `expected` : ce qu'il
  fallait. Tous ont `name` et `when`.
- `gives`, dans un résultat, un `also` ou une note : ce que gagnent les jauges, du personnage ou de l'équipe :
  `{ "anarchy": 1 }`. Un nombre négatif retire.
- `rethrow` : permet de relancer tous les dés. `with` est la jauge de points qui paie, `cost` le prix (1 par défaut),
  `keep` les valeurs du premier jet qui restent.

Les formules des dés connaissent aussi `base`, `score`, `penalty`, `asked` (vrai si le MJ a demandé ce jet), `difficulty`,
`limit`, `limited` (vrai si le jet a une limite), `rethrown` (vrai quand les dés sont relancés), et `face` dans `again`,
`zero`, `good` et `bad`.

Par exemple, deux dés dont on garde le meilleur avec un avantage :

```jsonc
"choices": [{ "id": "advantage", "name": "Avantage", "type": "check" }],
"throws": [{ "id": "twenty", "die": 20, "count": "1 + advantage" }],
"total": "highest(twenty) + score"
```

## Jets (`rolls`)

- `dice` : un des identifiants de `dice`.
- `add` : ce qui fait le score. Une caractéristique ou une jauge, ou un groupe dans lequel le joueur choisit, ou plusieurs
  groupes : `["attributes", ["skills", "knowledge"]]`.
- `limit` : ce que les formules des dés appellent `limit` : une caractéristique, ou un groupe où la choisir.
- `set` : les `settings` des dés que ce jet change, comme `{ "divide": 2 }`.
- `gives` : ce que gagnent des jauges, comme plus haut.

## Sortes de personnages (`kinds`)

Facultatif : `"kinds": { "name": "Métatype", "options": [{ "id": "troll", "name": "Troll", "max": { "strength": 6 } }] }`.
Chaque personnage en choisit une, la première d'office. `max` change le maximum de caractéristiques, `start` le départ de
jauges.

## Points de l'équipe (`teamGauges`)

Facultatif : des points communs à toute l'équipe, comme `[{ "id": "planning", "name": "Plan", "standsFor": "anarchy" }]`.
`standsFor` : la jauge de points qu'ils remplacent pour relancer les dés.

## Dommages (`damage`)

Facultatif : ce que fait un coup. Chaque sorte de dommages a un `name`, et `resists`, une formule, pour ce qui y résiste.
Puis l'un des deux :

- `wounds` : des blessures, de la plus légère à la plus grave. Une case est cochée quand les dommages dépassent la
  résistance plus `over`.
- `gives` : ce que le coup ajoute ou retire aux jauges. Les dommages s'appellent `blow`, la résistance `resists`.

```jsonc
"damage": [
  { "id": "physical", "name": "Physiques", "resists": "strength + armor",
    "wounds": [{ "gauge": "light", "over": 0 }, { "gauge": "severe", "over": 3 }] },
  { "id": "hit", "name": "Coup", "gives": { "hp": "-max(0, blow - resists)" }, "resists": "armor" }
]
```

## Règles des jets (`rules`)

Facultatif : ce qui change certains jets. Le joueur voit `name` avant de lancer ; les formules entre accolades y sont
permises.

- `for` : des jets, des caractéristiques qu'ils utilisent, ou des groupes de caractéristiques. `except` : des jets à
  laisser de côté. Sans `for`, la règle est un simple rappel sur la fiche, à côté des dommages.
- `when` : une formule sur la fiche, comme `"essence <= 5"`.
- `add` : ce qui s'ajoute aux `settings` des dés, à `base` ou à `difficulty` : `{ "difficulty": "matrix-threshold" }`.
- `start` : ce qui est proposé d'office pour un choix : `{ "advantage": -1 }`. Le joueur peut corriger avant de lancer.
- `notes` : ce qui s'ajoute après le jet, avec `name`, `when` et `gives` comme dans les dés.

## Ordre de tour (`initiative`)

Facultatif : l'identifiant du jet qui donne l'initiative en combat, ou de la caractéristique quand on ne lance pas de dé,
comme `"initiative": "dex"` dans L'Appel de Cthulhu. Sans cette ligne, la table prend le jet nommé `initiative` s'il
existe ; sinon, le MJ écrit les valeurs lui-même. Le plus haut agit en premier.
