[English](../en/automation.md) | [简体中文](../zh-Hans/automation.md) | [繁體中文](../zh-Hant/automation.md) | [日本語](../ja/automation.md) | [Français](./automation.md) | [Русский](../ru/automation.md)

# ThreeStudio · Ligne de commande et IA

La ligne de commande travaille sur les fichiers enregistrés. Sauvegardez vos modifications dans l’IDE avant d’utiliser un outil externe. Ce guide crée un exemple de bienvenue en Rust, distinct du compteur. Aucun service d’IA n’est requis.

## 1. Créer un exemple et lire sa révision

Ouvrez PowerShell dans le dossier de `three.exe`. Ces commandes vous placent dans votre dossier personnel. Gardez la même session pour toute la procédure. Si `StudioDemo` existe déjà, choisissez un autre nom et utilisez-le partout.

```powershell
$cli = (Resolve-Path .\three.exe).Path
& $cli discover --json
Set-Location $HOME
& $cli new .\StudioDemo --name StudioDemo --lang rust --sample
& $cli inspect .\StudioDemo --json
```

`discover` liste les opérations, les paramètres et les composants. `inspect` correspond à `project.get`. La réponse contient la fenêtre dans `result.project`, le code des événements dans `result.code` et la révision dans `result.revision`.

## 2. Vérifier les modifications avant de les enregistrer

Enregistrez ce JSON en UTF-8 dans `$HOME\StudioDemo\edit.json`. Les chemins relatifs des projets sont résolus à partir du répertoire de travail du processus, ici `$HOME`.

```json
{
  "op": "project.check",
  "project": "StudioDemo",
  "args": {
    "commands": [
      {"op": "form.set", "args": {"title": "Greeting"}},
      {"op": "component.set", "args": {"id": "go", "properties": {"text": "Greet"}}}
    ]
  }
}
```

```powershell
& $cli json .\StudioDemo\edit.json
```

`project.check` valide la proposition en mémoire. Comparez `result.candidate` et `result.code` avec les originaux. Pour enregistrer, remplacez `op` par `project.apply`, ajoutez `baseRevision` au premier niveau avec la révision lue précédemment et relancez la commande. En cas de conflit, relisez le projet et vérifiez les différences. `code.set` remplace la totalité du code des événements.

## 3. Tester l’application

Enregistrez cette requête dans `$HOME\StudioDemo\test.json`. Le test compile l’application, saisit du texte dans une fenêtre native masquée, clique sur `go` et vérifie le résultat. Il nécessite les [outils Rust](./publishing.md).

```json
{
  "op": "app.test",
  "project": "StudioDemo",
  "args": {
    "steps": [
      {"op": "setText", "id": "name", "text": "Ada"},
      {"op": "click", "id": "go"},
      {"op": "expect", "id": "output", "properties": {"text": "Hello, Ada"}}
    ]
  }
}
```

```powershell
& $cli json .\StudioDemo\test.json
```

À la fin, `result.passed` doit valoir `true`. Pour tester un échec, remplacez le texte attendu par `Hello, Ben`. Le message indique une différence dans `output.text` et la commande renvoie un code de sortie non nul.

Dans un script, envoyez une seule requête UTF-8 à `three json -` sur l’entrée standard. Lisez `ok` et `result` ou `error` sur la sortie standard. Les journaux vont sur la sortie d’erreur. Pour `test --steps`, le fichier doit contenir uniquement le [tableau des étapes](../../Examples/TextMeter/steps.json).

## Assistant IA facultatif

Dans **Paramètres**, indiquez l’URL complète de Chat Completions, le modèle et le nom de la variable d’environnement qui contient votre clé. Utilisez HTTPS ou, pour une adresse de bouclage, HTTP. Relancez l’IDE après avoir défini la variable. **Assistant IA → Proposer** envoie les instructions, la fenêtre, le code, les liaisons du langage et la description de l’API au service choisi. Vérifiez les changements proposés, surtout `code.set`, avant de les appliquer. Les compilations et les tests exécutent du code sur votre ordinateur.

---

[Tous les guides](../README.md) · [Votre premier outil](./README.md) · **Ligne de commande et IA** · [Compilation et distribution](./publishing.md) · [Plusieurs fenêtres](./forms.md) · [Disposition des composants](./layout.md)
