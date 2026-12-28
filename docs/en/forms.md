[English](./forms.md) | [简体中文](../zh-Hans/forms.md) | [繁體中文](../zh-Hant/forms.md) | [日本語](../ja/forms.md) | [Français](../fr/forms.md) | [Русский](../ru/forms.md)

# ThreeStudio · Build a tool with two windows

## Try the greeting template

1. Press **Ctrl+N**, choose **Rust** and **Two forms · greeting and result**, then save in a new folder. The tabs above the designer switch between `MainForm` and `ResultForm`.
2. Select `MainForm` and press **F4**. Click **Say hello**. The result window opens with a placeholder because preview follows button links and skips event code. Close the preview window.
3. Press **F5** with the [Rust toolchain](./publishing.md) installed. Enter `Ada` and click **Say hello**. The `on_go` handler writes `Hello, Ada` to `output` before the result window appears. **Back** hides it. Closing the main window exits the app.
4. Press **F9**, click the button in the running app and press **F10**. The event inspector shows the new value and the visibility of each form. **F5** continues. **Shift+F5** stops debugging.

## Connect another window

Press **Ctrl+Shift+N** to add a form, set its ID to `Options` and apply the change. Add a button to `MainForm` and set **After click** to `Options`. Add a button to `Options` and select **Hide this form** (`@hide`). The title-bar close button also hides a secondary form. Its controls keep their values until the app exits.

Control IDs are unique across the project, so a handler can read a control on a hidden form by ID. For an example, see [LineTidy](../../Examples/LineTidy/project.three), its [Rust code](../../Examples/LineTidy/main.rs) and [tests](../../Examples/LineTidy/steps.json). Each function below takes a form ID.

| Language | Show | Hide | Check visibility |
| --- | --- | --- | --- |
| C / C++ / MASM x64 | `ui_show_form` | `ui_hide_form` | `ui_form_visible` |
| Rust / Python | `show_form` | `hide_form` | `form_visible` |
| C# / VB.NET | `ShowForm` | `HideForm` | `FormVisible` |
| Java | `showForm` | `hideForm` | `formVisible` |

Use `form.add`, `form.set` and `form.remove` with the [JSON interface](./automation.md). Set `form` on `component.add` to select the destination and `targetForm` on a button to link it. Renaming a form updates button links. Removing it clears the links and removes its controls. Check references in your code after either change. The IDE leaves the source intact.

## Run an automated test

From the directory containing `three.exe`, create a new project in PowerShell. Choose an unused folder.

```powershell
.\three.exe new "$HOME\HelloForms" --name HelloForms --lang rust --template forms
```

Save this array as `$HOME\HelloForms\steps.json` in UTF-8. The last two steps verify that **Back** hides the window.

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

Run the test and look for `result.passed` set to `true`.

```powershell
.\three.exe test "$HOME\HelloForms" --steps "$HOME\HelloForms\steps.json" --json
```

## Separate handlers by form

With the Rust project open, select `ResultForm` and press **Ctrl+Shift+M**. Create `ResultForm.rs` and leave `ResultForm` selected. Double-click **Back** in the designer. Its new handler appears in the new file. Existing handlers stay where they are. For a shared helper, choose **Shared code** when adding the module.

Use **Ctrl+Tab** to change files and **Ctrl+Shift+F** in Code to search all sources. Click a compiler diagnostic or press **F8** to open its location. If the source changed, build again. Excluding a module keeps the saved file on disk.

ThreeStudio combines `main.rs` and the modules listed in `project.three` in order. They share a scope. In LineTidy, [Options.rs](../../Examples/LineTidy/Options.rs) reads the settings and calls `on_clean` in [main.rs](../../Examples/LineTidy/main.rs) when you reset them.

To repeat the module exercise from PowerShell, use the fresh `HelloForms` project above before adding any modules in the designer.

```powershell
.\three.exe add-module "$HOME\HelloForms" --source ResultForm.rs --form ResultForm
.\three.exe bind "$HOME\HelloForms" --id back
.\three.exe inspect "$HOME\HelloForms" --json
```

JSON clients can use `module.add`, `module.remove` and `event.bind`. Pass `file` to `code.set` to change a specific file. `project.get` returns `code` for the main file and `moduleCode` for the other sources. For recognized compiler errors, `diagnostics` includes `file`, `line`, `column` and `message`.

---

[All guides](../README.md) · [Your first tool](./README.md) · [CLI and AI automation](./automation.md) · [Building and publishing](./publishing.md) · **Multiple forms** · [Control layout](./layout.md)
