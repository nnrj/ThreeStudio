[English](../en/README.md) | [简体中文](../zh-Hans/README.md) | [繁體中文](../zh-Hant/README.md) | [日本語](../ja/README.md) | [Français](./README.md) | [Русский](../ru/README.md)

# ThreeStudio · Votre premier outil

Transformez l’exemple de bienvenue en compteur. Saisissez `A 你 🌐` et cliquez sur le bouton pour obtenir `3`. Vous pouvez essayer le concepteur et l’aperçu sans installer de compilateur.

## Créer une fenêtre

1. Installez .NET 10 Desktop Runtime x64 sous Windows 10 ou 11 x64. Conservez l’arborescence du paquet et lancez `ThreeStudio.exe`. Par défaut, l’interface suit la langue de Windows. Pour la modifier, ouvrez **Paramètres → Langue de l’interface**.
2. Appuyez sur **Ctrl+N**, nommez l’application `CountText` et choisissez **Rust** et **Exemple avec bouton**. Appuyez sur **Ctrl+S** et sélectionnez un nouveau dossier de projet.
3. Sélectionnez le bouton. Dans **Propriétés**, remplacez son texte par « Compter », puis cliquez sur **Appliquer**. Conservez les identifiants `name`, `go` et `output` du champ, du bouton et du résultat. Le code utilise ces identifiants, ce qui permet de traduire les libellés séparément.
4. Appuyez sur **F4** et redimensionnez la fenêtre native pour vérifier la disposition. L’aperçu ignore les gestionnaires d’événements. Fermez-le pour revenir au concepteur.

## Programmer et déboguer le clic

Préparez les [outils de compilation Rust](./publishing.md). Double-cliquez sur le bouton et remplacez la fonction `on_go` de `main.rs` par le code suivant. Le modèle fournit `text` et `set_text`.

```rust
fn on_go() {
    let input = text("name");
    let count = input.chars().filter(|c| !c.is_whitespace()).count();
    set_text("output", &count.to_string());
}
```

Appuyez sur **F5**, saisissez `A 你 🌐` et cliquez sur **Compter**. La fonction compte les valeurs scalaires Unicode en excluant les espaces et les autres caractères blancs. Un caractère visible peut réunir plusieurs valeurs scalaires.

Fermez l’application, appuyez sur **F9** et répétez la saisie et le clic. Repérez `before` dans le panneau de sortie. Appuyez sur **F10** pour exécuter le gestionnaire et comparez `controls.output.text` dans l’état `after`. **F5** reprend l’exécution et **Shift+F5** l’arrête. Le débogueur fait une pause avant et après chaque gestionnaire.

## Tester un texte multiligne

[TextMeter](../../Examples/TextMeter/project.three) recalcule les totaux à chaque modification. Consultez le [code Rust](../../Examples/TextMeter/main.rs) et les [étapes de test](../../Examples/TextMeter/steps.json). Ouvrez PowerShell dans le dossier de `three.exe`. Si votre copie se trouve déjà dans `$HOME\TextMeter`, ignorez la première ligne.

```powershell
Copy-Item -LiteralPath .\Examples\TextMeter -Destination "$HOME\TextMeter" -Recurse
.\three.exe test "$HOME\TextMeter" --steps "$HOME\TextMeter\steps.json" --json
```

Vérifiez que `result.passed` vaut `true`. Le test saisit deux lignes, vérifie les totaux, clique sur le bouton d’effacement et vérifie le retour à zéro. Ouvrez le fichier `project.three` de votre copie avec **Ctrl+O** pour modifier l’exemple.

---

[Tous les guides](../README.md) · **Votre premier outil** · [Ligne de commande et IA](./automation.md) · [Compilation et distribution](./publishing.md) · [Plusieurs fenêtres](./forms.md) · [Disposition des composants](./layout.md)

## Ouvrir un exemple

Dans **Exemples**, choisissez un projet et un dossier accessible en écriture. **Ctrl+F6** compile la copie et lance les tests de `steps.json`. Utilisez **Ctrl+J** pour la complétion, **Ctrl+M** pour replier un bloc et **Ctrl+F9** pour choisir les points d’arrêt sur événement.

[CaseTools](../../Examples/CaseTools/main.bas) change la casse du texte avec les événements de formulaire du VB classique. [ShapeLab](../../Examples/ShapeLab/main.rs) affiche un modèle 3D et trace un graphique. **F4** affiche le modèle et **F5** lance le code de dessin.
