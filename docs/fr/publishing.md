[English](../en/publishing.md) | [简体中文](../zh-Hans/publishing.md) | [繁體中文](../zh-Hant/publishing.md) | [日本語](../ja/publishing.md) | [Français](./publishing.md) | [Русский](../ru/publishing.md)

# ThreeStudio · Compilation et distribution

## Choisir les outils de compilation

L’IDE nécessite .NET 10 Desktop Runtime x64. Les prérequis de votre application dépendent du langage. Cliquez sur **Détecter les outils** en haut à droite pour voir les outils disponibles. Installez ceux du langage choisi.

| Langage et identifiant CLI | Poste de développement | Poste de l’utilisateur |
| --- | --- | --- |
| C++20 `cpp`, C17 `c` | MSVC x64 et SDK Windows | EXE natif |
| Rust `rust` | `rustc` ciblant `x86_64-pc-windows-msvc`, éditeur de liens MSVC et SDK Windows | EXE natif |
| MASM x64 `asm` | `ml64.exe`, `link.exe` et SDK Windows | EXE natif |
| C# `csharp`, VB.NET `vbnet` | `csc` ou `vbc` 64 bits de .NET Framework 4.x | .NET Framework 4.x et `ThreeUI.dll` fourni |
| Sous-ensemble de VB6 `vb6` | .NET Framework 4.x · `vbc` x64 | .NET Framework 4.x · `ThreeUI.dll` |
| Python `python` | Python 3 64 bits avec `python.exe` et `pythonw.exe` dans le PATH | Python 3 64 bits avec `pythonw.exe` dans le PATH et le paquet complet |
| Java `java` | JDK 22 ou ultérieur, 64 bits, avec `javac.exe` dans le PATH | Java 22 ou ultérieur, 64 bits, avec `javaw.exe` dans le PATH et le paquet complet |

Si F4 fonctionne mais que F5 échoue, lisez la première erreur de compilation dans **Sortie**. Si Rust ne trouve pas `link.exe`, vérifiez les outils de développement de bureau MSVC et la cible de Rust. Redémarrez l’IDE après une modification du PATH.

## Distribuer une application

1. Vérifiez le nom, le titre et la version dans les propriétés de la fenêtre. Le nom sert à former le nom du fichier EXE et l’identifiant de l’application dans l’installateur. Gardez le même nom pour les mises à jour.
2. Appuyez sur **F6** pour compiler ou choisissez **Publier → Archive ZIP**. **F7** produit une archive ZIP et un installateur. Installez Inno Setup 7 pour créer ce dernier. Si la détection automatique échoue, indiquez le chemin de `ISCC.exe` dans **Paramètres**.
3. Ouvrez `out/<nom>-<version>-<id>/` dans le projet. Chaque compilation produit un nouveau dossier. Extrayez le ZIP dans un dossier vide et essayez l’application. Vérifiez les prérequis sur un autre ordinateur.

Dans le dossier de `three.exe`, choisissez la commande appropriée. Remplacez le chemin par celui de votre projet ou utilisez [StudioDemo](./automation.md). Chaque commande de compilation ou de création de paquet relance la compilation.

```powershell
.\three.exe tools --json
.\three.exe build "$HOME\StudioDemo" --json
.\three.exe zip "$HOME\StudioDemo" --json
.\three.exe package "$HOME\StudioDemo" --json
```

Les champs JSON `result.exe`, `result.zip` et `result.installer` indiquent les chemins des fichiers créés. Si un fichier n’a pas été demandé, son chemin vaut `null`.

## Licence et redistribution

ThreeStudio et ThreeUI sont distribués sous [licence MIT](../../LICENSE). Le texte est intégré à l’EXE natif ou à `ThreeUI.dll` dans la ressource Windows `RCDATA 502`. Conservez `ThreeUI-LICENSE.txt` dans les archives ZIP et les installateurs. Vous pouvez choisir une licence distincte pour votre code. Vérifiez également les conditions des bibliothèques, polices et modèles utilisés.

## Compiler l’IDE à partir des sources

À la racine du dépôt, utilisez le SDK .NET 10 x64, les outils de compilation C++ pour applications de bureau de Visual Studio et le SDK Windows. La première commande crée le dossier exécutable `dist`. La seconde lance tous les tests et produit les deux paquets de distribution. Elle nécessite Inno Setup 7 et tous les outils du tableau.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoInstaller
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

Le dossier `dist` contient l’IDE, la CLI, le SDK, les guides et l’exemple. Enregistrez vos projets ailleurs pour éviter de les écraser lors de la prochaine compilation.

---

[Tous les guides](../README.md) · [Votre premier outil](./README.md) · [Ligne de commande et IA](./automation.md) · **Compilation et distribution** · [Plusieurs fenêtres](./forms.md) · [Disposition des composants](./layout.md)
