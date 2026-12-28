[English](../en/forms.md) | [简体中文](../zh-Hans/forms.md) | [繁體中文](../zh-Hant/forms.md) | [日本語](../ja/forms.md) | [Français](./forms.md) | [Русский](../ru/forms.md)

# ThreeStudio · Créer un outil avec deux fenêtres

## Essayer le modèle

1. Appuyez sur **Ctrl+N**, choisissez **Rust** et **Deux fenêtres · accueil et résultat**, puis enregistrez le projet dans un nouveau dossier. Les onglets du concepteur permettent de passer de `MainForm` à `ResultForm`.
2. Sélectionnez `MainForm`, appuyez sur **F4**, puis cliquez sur **Say hello**. La fenêtre de résultat affiche le texte initial. L’aperçu suit les liens des boutons sans exécuter le code des événements. Fermez la fenêtre principale de l’aperçu.
3. Installez les [outils Rust](./publishing.md), puis appuyez sur **F5**. Saisissez `Ada` et cliquez sur **Say hello**. Le gestionnaire `on_go` écrit `Hello, Ada` dans `output` avant d’ouvrir la fenêtre de résultat. **Back** masque cette fenêtre. Fermer la fenêtre principale quitte l’application.
4. Lancez le débogage avec **F9**, cliquez sur le bouton dans l’application et appuyez sur **F10**. Le panneau de droite indique quelles fenêtres sont visibles et compare les valeurs de `output` avant et après le clic. **F5** reprend l’exécution, **Maj+F5** l’arrête.

## Ajouter une fenêtre d’options

Ajoutez une fenêtre avec **Ctrl+Maj+N**, donnez-lui l’identifiant `Options` et appliquez la modification. Ajoutez un bouton à `MainForm` et choisissez `Options` dans **Après le clic**. Ajoutez un bouton à `Options` et sélectionnez **Masquer cette fenêtre** (`@hide`). La croix de fermeture masque aussi la fenêtre secondaire. Les valeurs saisies restent en mémoire jusqu’à la fermeture de l’application.

Chaque composant possède un identifiant unique dans le projet. Un gestionnaire peut donc lire les valeurs d’une fenêtre masquée. Consultez [LineTidy](../../Examples/LineTidy/project.three), son [code Rust](../../Examples/LineTidy/main.rs) et ses [tests](../../Examples/LineTidy/steps.json). Chaque fonction du tableau reçoit un identifiant de fenêtre.

| Langage | Afficher | Masquer | Vérifier la visibilité |
| --- | --- | --- | --- |
| C / C++ / MASM x64 | `ui_show_form` | `ui_hide_form` | `ui_form_visible` |
| Rust / Python | `show_form` | `hide_form` | `form_visible` |
| C# / VB.NET | `ShowForm` | `HideForm` | `FormVisible` |
| Java | `showForm` | `hideForm` | `formVisible` |

L’[interface JSON](./automation.md) propose `form.add`, `form.set` et `form.remove`. Le paramètre `form` de `component.add` désigne la fenêtre qui reçoit le composant. La propriété `targetForm` du bouton indique la fenêtre à ouvrir. Renommer une fenêtre met à jour les liens des boutons. La supprimer retire ses composants et les liens correspondants. Le code source est conservé. Vérifiez les identifiants qu’il utilise.

## Tester automatiquement la navigation

Depuis le répertoire de `three.exe`, créez le projet dans un nouveau dossier avec PowerShell.

```powershell
.\three.exe new "$HOME\HelloForms" --name HelloForms --lang rust --template forms
```

Enregistrez ce tableau en UTF-8 dans `$HOME\HelloForms\steps.json`. Les deux dernières étapes vérifient que **Back** masque la fenêtre de résultat.

```json
[
  {"op":"expectForm","id":"ResultForm","visible":false},
  {"op":"setText","id":"name","text":"Ada"},
  {"op":"click","id":"go"},
  {"op":"expectForm","id":"ResultForm","visible":true},
  {"op":"expect","id":"output","properties":{"text":"Hello, Ada"}},
  {"op":"click","id":"back"},
  {"op":"expectForm","id":"ResultForm","visible":false}
]
```

Lancez le test. Si tout fonctionne, `result.passed` vaut `true`.

```powershell
.\three.exe test "$HOME\HelloForms" --steps "$HOME\HelloForms\steps.json" --json
```

## Répartir les gestionnaires par fenêtre

Dans le projet Rust, sélectionnez `ResultForm` et appuyez sur **Ctrl+Maj+M**. Créez `ResultForm.rs` en gardant `ResultForm` comme fenêtre associée. Dans le concepteur, double-cliquez sur **Back**. Le nouveau gestionnaire apparaît dans le module. Les gestionnaires existants restent en place. Pour des fonctions communes, choisissez **Code partagé**.

Utilisez **Ctrl+Tab** pour changer de fichier et **Ctrl+Maj+F** dans l’éditeur pour chercher dans tous les fichiers. Cliquez sur une erreur ou appuyez sur **F8** pour ouvrir la ligne concernée. Relancez la compilation après une modification. Exclure un module conserve son fichier sur le disque.

ThreeStudio place les modules après `main.rs` dans l’ordre défini dans `project.three`. Tous les fichiers partagent la même portée. Dans LineTidy, [Options.rs](../../Examples/LineTidy/Options.rs) lit les options et appelle `on_clean` dans [main.rs](../../Examples/LineTidy/main.rs) quand vous rétablissez les valeurs par défaut.

Pour créer le module depuis PowerShell, exécutez ces commandes sur le nouveau projet `HelloForms` avant d’ajouter un module dans le concepteur.

```powershell
.\three.exe add-module "$HOME\HelloForms" --source ResultForm.rs --form ResultForm
.\three.exe bind "$HOME\HelloForms" --id back
.\three.exe inspect "$HOME\HelloForms" --json
```

L’interface JSON propose `module.add`, `module.remove` et `event.bind`. Indiquez le fichier dans `file` pour `code.set`. La réponse de `project.get` contient le code principal dans `code` et les autres sources dans `moduleCode`. Les erreurs localisées figurent dans `diagnostics` avec `file`, `line`, `column` et `message`.

---

[Tous les guides](../README.md) · [Votre premier outil](./README.md) · [Ligne de commande et IA](./automation.md) · [Compilation et distribution](./publishing.md) · **Plusieurs fenêtres** · [Disposition des composants](./layout.md)
