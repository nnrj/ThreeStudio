[English](./automation.md) | [简体中文](../zh-Hans/automation.md) | [繁體中文](../zh-Hant/automation.md) | [日本語](../ja/automation.md) | [Français](../fr/automation.md) | [Русский](../ru/automation.md)

# ThreeStudio · CLI and AI automation

The CLI works on saved projects. Save any changes in the IDE before editing from another process. These examples use a fresh Rust greeting project, separate from the counter tutorial. They work without an AI provider.

## 1. Create a sample and read its revision

Open PowerShell next to `three.exe`. Use the same session for all steps. The commands switch to your home folder. If `StudioDemo` already exists, choose another name throughout this guide.

```powershell
$cli = (Resolve-Path .\three.exe).Path
& $cli discover --json
Set-Location $HOME
& $cli new .\StudioDemo --name StudioDemo --lang rust --sample
& $cli inspect .\StudioDemo --json
```

`discover` lists available operations, arguments and controls. `inspect` corresponds to `project.get`. Its JSON response contains `result.project`, `result.code` and `result.revision`.

## 2. Preview an edit before saving

Save the following UTF-8 JSON as `$HOME\StudioDemo\edit.json`. Relative project paths resolve from the process's working directory, here `$HOME`.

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

`project.check` validates a candidate in memory. Compare `result.candidate` and `result.code` with the saved originals. To save the batch, change `op` to `project.apply`, add a top-level `baseRevision` equal to the revision you read, and run the command again. If the revision changed, inspect the project again and review the differences. `code.set` replaces the entire event source.

## 3. Test the actual app

Save this as `$HOME\StudioDemo\test.json`. The test builds the app, opens a hidden native window and checks the result of clicking `go`. It requires the [Rust toolchain](./publishing.md).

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

Look for `result.passed` set to `true`. For a failure example, change the expected text to `Hello, Ben`. Output should identify `output.text` and the process should exit with a nonzero code.

For scripts, send one UTF-8 request to `three json -` via standard input. Read `ok` and either `result` or `error` from standard output. Logs go to standard error. `test --steps` takes a file containing just the [array of steps](../../Examples/TextMeter/steps.json).

## Optional AI assistant

In **Settings**, enter the full Chat Completions URL, model and name of an environment variable containing your key. Use HTTPS, or HTTP for a loopback service. Start the IDE after setting the variable. **AI assistant → Generate proposal** sends the prompt, form, source, bindings and API description to the configured provider. Review the returned edits, especially `code.set`, before applying them. Builds and tests execute local code.

---

[All guides](../README.md) · [Your first tool](./README.md) · **CLI and AI automation** · [Building and publishing](./publishing.md) · [Multiple forms](./forms.md) · [Control layout](./layout.md)
