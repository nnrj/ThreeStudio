[English](../en/layout.md) | [简体中文](../zh-Hans/layout.md) | [繁體中文](../zh-Hant/layout.md) | [日本語](../ja/layout.md) | [Français](./layout.md) | [Русский](../ru/layout.md)

# ThreeStudio · Disposition des composants

## Sélectionner et déplacer

Tracez un rectangle depuis une zone vide de la fenêtre, dans le sens de votre choix. Il sélectionne tous les composants qu’il touche. Maintenez Ctrl ou Maj et cliquez pour ajouter ou retirer un composant. Avec la même touche, tracez un autre rectangle pour étendre la sélection. Ctrl+A sélectionne les composants de même niveau sur la même page du conteneur. Faites glisser un élément pour déplacer le groupe jusqu’au bord. Les flèches déplacent la sélection d’un pixel, ou de huit avec Maj. Échap annule le déplacement en cours et Ctrl+Z annule la dernière modification.

Un trait violet en pointillés indique un alignement pendant le déplacement ou le redimensionnement par la poignée inférieure droite. Pour un groupe, le contour de la sélection sert de référence. Les repères ont priorité sur la grille de huit pixels. Désactivez chaque option séparément ou maintenez Alt pour suspendre les deux.

## Aligner une rangée de boutons

1. Sélectionnez d’abord le bouton placé à la bonne hauteur, puis les autres. Un trait continu marque le composant de référence. Vous pouvez le changer dans **Propriétés**.
2. Alignez les bords supérieurs. Au besoin, donnez aux boutons la même largeur, la même hauteur ou les deux. À partir de trois boutons, choisissez un espacement horizontal égal. Les deux boutons aux extrémités restent en place. La distance entre les bords est régulière, même si les largeurs diffèrent. Si la place manque, écartez les extrémités.
3. Centrez le groupe dans la fenêtre pour conserver les positions relatives.

Utilisez le menu contextuel ou Ctrl+C / X / V pour copier, couper et coller entre fenêtres du même projet. Le presse-papiers du concepteur préserve le texte du presse-papiers Windows. Ctrl+D duplique la sélection. Les copies reçoivent de nouveaux identifiants et conservent les gestionnaires d’événements. Après une coupe, les identifiants encore disponibles sont réutilisés. Les liens invalides, par exemple vers la fenêtre de destination elle-même, sont supprimés. Le code reste intact après suppression d’un composant. Vérifiez les références à son identifiant.

## Ancrage à la fenêtre

Ouvrez [LineTidy](../../Examples/LineTidy/project.three), passez à `Options`, appuyez sur F4 et agrandissez la fenêtre. Observez le bouton en bas à droite. Sélectionnez un ou plusieurs composants, réglez les axes dans **Ancrage à la fenêtre** et appliquez les modifications. Vous pouvez modifier un seul axe pour toute la sélection.

- `anchorX` accepte `left`, `center`, `right` ou `stretch`. Pour `anchorY`, choisissez `top`, `center`, `bottom` ou `stretch`.
- Un ancrage à un bord conserve la marge correspondante. Le centrage conserve le décalage par rapport au centre. L’étirement garde les deux marges. Pour un centrage exact, placez d’abord le bouton au centre de la fenêtre.
- Les anciens réglages `stretchX` et `stretchY` restent valables. Les ancrages s’appliquent quand vous changez les dimensions dans le concepteur, dans l’aperçu natif et dans l’application compilée.

## Reproduire la disposition avec PowerShell

Ouvrez PowerShell dans le dossier contenant `three.exe`. Choisissez un nouveau dossier pour `LayoutDemo`. L’aperçu fonctionne sans Rust. Agrandissez la fenêtre en hauteur pour vérifier les marges inférieures.

```powershell
$p = Join-Path $HOME "LayoutDemo"
.\three.exe new $p --name LayoutDemo --lang rust
.\three.exe add $p --kind Button --id save  --text Save  --x 24  --y 316
.\three.exe add $p --kind Button --id clear --text Clear --x 175 --y 310
.\three.exe add $p --kind Button --id more  --text More  --x 448 --y 316
.\three.exe arrange $p --ids "save,clear,more" --action top
.\three.exe arrange $p --ids "save,clear,more" --action spaceX
.\three.exe anchor $p --ids "save,clear,more" --anchorY bottom
.\three.exe preview $p
```

Fermez l’aperçu. Les abscisses sont 24, 236 et 448, les trois ordonnées valent 316. Utilisez le tableau suivant dans [`args.commands` de `project.check`](./automation.md) en indiquant le chemin du nouveau projet. Vérifiez le déplacement de huit pixels vers le haut et les ancrages horizontaux des boutons du milieu et de droite.

```json
[
  {"op":"layout.move","args":{"ids":["save","clear","more"],"dy":-8}},
  {"op":"layout.anchor","args":{"ids":["clear"],"anchorX":"center"}},
  {"op":"layout.anchor","args":{"ids":["more"],"anchorX":"right"}}
]
```

`layout.arrange`, `layout.move`, `layout.copy`, `layout.anchor` et `layout.remove` attendent un tableau `ids` d’une même fenêtre. Le premier identifiant sert de référence pour l’alignement et les dimensions. `move --form` transfère les composants vers une autre fenêtre existante en conservant les identifiants. `copy --form` les duplique. Précisez `--x` et `--y` ensemble pour positionner le coin supérieur gauche du groupe. Consultez `.\three.exe discover --json` pour connaître les actions et les arguments.

## Conteneurs, onglets et barres

Ouvrez [ListMaker](../../Examples/ListMaker/project.three) et sélectionnez `tabs`. Cliquez sur un onglet pour modifier sa page sans changer l’**onglet initial**. La sélection d’un enfant dans l’arborescence affiche sa page. Faites glisser un composant dans un conteneur ou sélectionnez le conteneur avant d’ajouter le composant. Les propriétés permettent de modifier le conteneur et l’onglet.

`Panel`, `GroupBox` et `TabControl` peuvent être imbriqués. `parent` désigne le conteneur dans la même fenêtre. L’origine est le coin supérieur gauche de la zone intérieure. Les marges sont de 2 pixels pour un panneau, de 8 pour un groupe (24 en haut) et de 6 pour les onglets (32 en haut). L’onglet initial `value` et la page `page` d’un enfant direct commencent à zéro. Les ancrages suivent le parent. La copie, le déplacement et la suppression incluent les pages et tous leurs descendants. `move --parent "@form"` ramène un composant à la racine.

Chaque fenêtre accepte une seule barre de chaque type, `MenuBar`, `ToolBar` et `StatusBar`. Elles se placent hors de la zone de conception. Saisissez une entrée par ligne. Le menu accepte un niveau de commandes, par exemple `Fichier>Ouvrir`. Utilisez `Fichier>-` pour un séparateur de menu et `-` pour la barre d’outils. En CLI et JSON, séparez les entrées par `|`. Le menu et la barre d’outils ont chacun un gestionnaire de clic. `value` indique l’indice à partir de zéro, séparateurs inclus. `text` donne le libellé. Modifiez le texte de la barre d’état pour afficher un message. Un changement d’onglet par code conserve les saisies sans déclencher l’événement de sélection.

Ouvrez PowerShell près de `three.exe` et choisissez un nouveau dossier `TabsDemo`. L’aperçu change de page sans exécuter de code utilisateur. Les [tests](../../Examples/ListMaker/steps.json) utilisent `setValue` pour changer de page, `click` et `index` pour lancer une commande et `expect` pour vérifier `visible`.

```powershell
$p = Join-Path $HOME "TabsDemo"
.\three.exe new $p --name TabsDemo --lang rust
.\three.exe add $p --kind TabControl --id tabs --text "Input|Result" --width 540 --height 340
.\three.exe add $p --kind TextArea --id input --parent tabs --page 0 --text Hello
.\three.exe add $p --kind Label --id output --parent tabs --page 1 --text Result
.\three.exe add $p --kind MenuBar --id menu --text "File>Open|File>-|File>Save"
.\three.exe add $p --kind ToolBar --id tools --text "Open|-|Save"
.\three.exe add $p --kind StatusBar --id status --text Ready
.\three.exe preview $p
```

[Tous les guides](../README.md) · [Votre premier outil](./README.md) · [Ligne de commande et IA](./automation.md) · [Compilation et distribution](./publishing.md) · [Plusieurs fenêtres](./forms.md) · **Disposition des composants**
