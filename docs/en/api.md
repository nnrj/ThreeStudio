# Local API and event debugging

[English](./api.md) · [简体中文](../zh-Hans/api.md) · [Index](../README.md)

## Python

Run this example once from a writable, freshly extracted release directory with the Rust toolchain available. It builds a tool, tests a real button and creates a ZIP. The last line restores the initial layout and code. The ZIP is retained.

```python
from sdk.three_client import Studio

with Studio() as api:
    folder = "ApiExample"
    project = api.call("project.create", folder, name="ApiExample", language="rust", sample=True)
    changes = [{"op": "code.replace", "args": {"oldText": "Hello, ", "newText": "Hi, "}}]
    checked = api.call("project.check", folder, commands=changes, revision=project["revision"])
    assert checked["valid"]
    saved = api.call("project.apply", folder, commands=changes, revision=project["revision"])
    test = api.call("app.test", folder, steps=[
        {"op": "click", "id": "go"},
        {"op": "expect", "id": "output", "properties": {"text": "Hi, World"}}
    ])
    assert test["passed"]
    print(api.call("package.zip", folder)["zip"])
    api.call("project.restore", folder, snapshot=project, revision=saved["revision"])
```

The Python client starts `three.exe serve` automatically. To use a client installed elsewhere, pass the executable path to `Studio`. `StudioError.diagnostics` contains recognized compiler locations.

## Standard input and output

Run `three serve` and send one UTF-8 JSON object per line. The process handles commands in order. Each reply echoes the optional request ID and contains `ok` and `result` or `error`. Compiler messages go to stderr. Closing stdin ends the session and stops the attached debugger. There is no HTTP listener.

```json
{"id":1,"op":"discover"}
{"id":2,"op":"project.get","project":"ApiExample"}
{"id":3,"op":"code.analyze","project":"ApiExample","args":{"prefix":"set_"}}
```

Use `three json request.json` for one-shot operations. For a .NET 10 Windows x64 host, reference `ThreeCore.dll`, copy the adjacent `sdk` folder to the host output, create `await using var api = new ThreeCore.StudioApi();` and call `await api.SendAsync(json);`. `ExecuteAsync` accepts a JsonObject and returns the result directly. Both use the same operations and revision checks.

- `project.get` returns the layout, main source, additional modules and revision. Use the last revision as `baseRevision` when editing. `project.restore` requires it and restores an earlier snapshot. Imported files that are no longer referenced will remain on disk.
- `code.replace` requires one exact match unless `all` is true. `code.analyze` returns folds, paired brackets, completions and handlers. Offsets are UTF-16 indices starting at zero. Lines and columns start at one.
- `debug.start` accepts optional `args.ids` with control IDs. It builds and starts a debuggee. With no IDs it stops at the first event. Interact with the app and call `debug.status` with `args.waitMs` up to 30000. A paused response includes the event snapshot, control values and source location. Use `debug.step`, `debug.continue`, `debug.pause`, `debug.breakpoints` with a replacement ID list, or `debug.stop`. The IDE has the same controls. Use **Ctrl+F9** to select event breakpoints and **F9** to start.
- `app.test` runs deterministic steps without human interaction. The [sample tests](../../Examples/ShapeLab/steps.json) exercise a chart and model viewer.

## AI review

`three settings` reads local settings. Provide `--endpoint`, `--model` and `--keyVariable` to configure a Chat Completions endpoint. Use an environment variable name for the token. Set `THREESTUDIO_PROFILE` to a separate directory before starting the process to isolate settings. `three ask ApiExample --prompt "Add a clear button"` sends the prompt, project, sources and API context to that provider. The result of `assistant.propose` is a proposed `project.apply` request. Review it before submitting via `api.request(proposal)`. Only editing commands are accepted from the model. Review the source before any build or run.

The API operates on saved projects under your account. Save edits in the IDE before external changes. Treat stdin and the local API as trusted interfaces. Never connect untrusted requests directly to settings, build or execution commands.
