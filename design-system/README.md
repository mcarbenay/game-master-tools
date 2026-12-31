# Design system de Viginti

Les couleurs, les tailles et les composants communs à l'atelier et à la table.
Du CSS seul : pas de paquet à installer, pas de composant React.

| Fichier | Contenu |
|---|---|
| `index.css` | Le seul fichier à importer |
| `tokens.css` | Couleurs des deux thèmes, espaces, rayons, tailles, styles de texte `vg-text-*` |
| `composants.css` | Les classes `vg-*` |
| `polices.css`, `polices/` | Atkinson Hyperlegible Next et Cinzel, sous licence OFL |
| `composants.md` | Quand et comment utiliser chaque composant |
| `exemples.html` | Tous les composants et leur balisage, à ouvrir dans un navigateur |

## Utilisation

```ts
import '../../../design-system/index.css'; // depuis atelier/ui/src/main.tsx, avant style.css
```

```html
<html lang="fr" data-theme="atelier"> <!-- ou "table" -->
  <main class="vg">
    <button type="button" class="vg-button is-primary">Ajouter une fiche</button>
```

- `atelier` : clair, à la souris. `table` : sombre, au doigt. Les noms sont les mêmes, les valeurs suivent le thème.
- Prends toujours une couleur par son nom (`var(--paper)`), jamais par sa valeur.
- Un écran peut passer aux classes `vg-*` petit à petit. Les couleurs portent les mêmes noms et les mêmes valeurs que celles de l'atelier.

## Brancher une application

Le dossier est en dehors de `atelier/`, donc deux réglages sont à prévoir :

- **Vite, en développement :** `server: { fs: { allow: ['..', '../../design-system'] } }`, sinon les polices sont refusées.
- **Docker :** l'image ne voit que `atelier/`. Ajoute `--build-context design=design-system` à la commande `docker build` et `COPY --from=design . /design-system/` avant `npm run build`. Pense aussi à `design-system/**` dans les `paths` du workflow.
