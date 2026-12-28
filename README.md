# ThreeStudio 1.0 Beta 1

[中文](./README.zh.md) | [English](./README.md)

ThreeStudio is a visual development environment for small Windows x64 applications. Design a form with the mouse, double-click a control to write its event handler, then preview, debug, build and package the app. The IDE and command line share a project engine. Generated applications use ThreeUI, the native Windows control library.

**[User guides](./docs/README.md)**　[English](./docs/en/README.md) · [简体中文](./docs/zh-Hans/README.md) · [繁體中文](./docs/zh-Hant/README.md) · [日本語](./docs/ja/README.md) · [Français](./docs/fr/README.md) · [Русский](./docs/ru/README.md)

[Build your first tool](./docs/en/README.md) · [Control layout](./docs/en/layout.md) · [Multiple forms](./docs/en/forms.md) · [CLI and AI automation](./docs/en/automation.md) · [Building and publishing](./docs/en/publishing.md) · [MIT license](./LICENSE)

## Quick start

To try a working tool first, open **Examples** in the upper right. Choose **CaseTools** or **ShapeLab** and pick an empty folder for your own copy. Press **Ctrl+F6** to build and run the bundled `steps.json`, or **F5** to interact with the app. CaseTools uses the .NET Framework 4.x VB compiler. The other four examples use Rust.

1. Install the x64 .NET 10 Desktop Runtime on Windows 10 or 11 x64. Extract the entire portable ZIP or run the installer and choose an installation directory. Open `ThreeStudio.exe`.
2. The IDE starts with an unsaved C++ sample. Press **F4** to preview a real Win32 window. Preview works without a C++ compiler and skips event code. Close the preview to return to the designer.
3. Press **F5**. When prompted, choose a new, empty folder for the project. Once the app starts, enter a name and click the button. Each build goes to `out/<app>-<version>-<id>/bin/` under the project directory. The Output panel has a button to open the build folder.
4. Click a control in the toolbox or drag it onto the form. Drag the lower-right handle to resize it. Use the Properties panel to edit its position, size, text and ID. Double-click a control to open its handler or generate a default one. Switch between Design, Code and JSON to edit the project. Use Ctrl+Z and Ctrl+Y to undo and redo.
5. Use the toolchain button in the upper-right corner to check for compilers. Settings lets you choose Inno Setup and the interface language. By default, ThreeStudio follows the Windows display language, with support for English, 简体中文, 繁體中文, 日本語, Français and Русский. Other languages fall back to English. Some diagnostics appear in the original language of the compiler or project engine.

| Action | Shortcut |
| --- | --- |
| New project / Open `project.three` | Ctrl+N / Ctrl+O |
| Add a form | Ctrl+Shift+N |
| Select an area / Toggle a control / Select siblings | Drag from empty space / Ctrl or Shift + click / Ctrl+A |
| Copy / Cut / Paste / Duplicate | Ctrl+C / Ctrl+X / Ctrl+V / Ctrl+D |
| Move by 1 or 8 pixels / Cancel drag / Delete selection | Arrow or Shift+Arrow / Esc / Del |
| Add a source module / Switch source files | Ctrl+Shift+M / Ctrl+Tab |
| Search all source files in Code | Ctrl+Shift+F |
| Jump to a compiler error / Previous error | F8 / Shift+F8 |
| Find in Code or JSON / Next / Previous | Ctrl+F / F3 / Shift+F3 |
| Save / Save a copy | Ctrl+S / Ctrl+Shift+S |
| Native preview / Build and run / Build | F4 / F5 / F6 |
| Build and test / Select event breakpoints | Ctrl+F6 / Ctrl+F9 |
| Publish a ZIP and installer | F7. For a ZIP alone, use the Publish menu. |
| Start event debugging | F9. Interact with the app to pause before and after a handler and inspect control state. |
| Step to the next pause / Continue / Stop | F10 / F5 / Shift+F5 |

**Rust sample**　Copy the entire `Examples/TextMeter` folder to a writable workspace. Press Ctrl+O, open [project.three](./Examples/TextMeter/project.three) and press F5. As you type, TextMeter counts Unicode scalar values, non-whitespace characters, lines and UTF-8 bytes. It normalizes line endings to LF. A single displayed character may contain multiple scalar values. See the [event code](./Examples/TextMeter/main.rs) and [automated test steps](./Examples/TextMeter/steps.json).

## Work with text across two tabs

Copy the entire `Examples/ListMaker` folder to your workspace and open [project.three](./Examples/ListMaker/project.three). Click the tabs in Design to edit the input or result page. Select the tab control and set **Initial tab** in Properties. Press **F4** to test navigation and resizing, then **F5** to run the Rust handlers. Use the toolbar to number the lines, replace the input with the result, then remove the numbers from the Edit menu. The status bar reports the result.

Scroll to **Containers** and **Menus & bars** in the toolbox. Drop a control into a panel, group box or tab page, or select the container before clicking a toolbox item. Children use local coordinates. Copying or deleting a container includes all its descendants. See the [layout guide](./docs/en/layout.md), [event code](./Examples/ListMaker/main.rs) and [test steps](./Examples/ListMaker/steps.json).

## Lay out a row of three buttons

Place three buttons on a form. Select the one at the correct height, then Ctrl+click the other two. In Properties, align their top edges and distribute them horizontally. A solid outline marks the first button as the reference. Distribution keeps the leftmost and rightmost buttons in place.

Smart guides help you line up controls as you drag. Hold Alt to bypass the guides and grid. Set the vertical resize anchor to **Bottom**, click **Apply**, then press **F4** and make the window taller. All three buttons keep their bottom margins. The [layout guide](./docs/en/layout.md) also covers moving controls between forms and automating these edits with the CLI and JSON.

## Build a tool with two windows

Press **Ctrl+N** and choose **Two forms · greeting and result**. Select the `go` button on `MainForm`. Its **After click** property opens `ResultForm` after the handler updates the greeting. **F4** previews the selected form and its links without executing event code. **F5** starts the app from `MainForm`. In the code editor, use the list above the line numbers to jump between handlers. With **F9** and **F10**, watch which windows open and which values change during each event.

For a working example, copy `Examples/LineTidy` to a writable directory and open its [project.three](./Examples/LineTidy/project.three). Change the sorting and deduplication options in the second window and watch the result update in the first. See the [text processing code](./Examples/LineTidy/main.rs), [options module](./Examples/LineTidy/Options.rs), [test steps](./Examples/LineTidy/steps.json) and [guide to multiple forms](./docs/en/forms.md).

## Organize code by form

Select a form and press **Ctrl+Shift+M**. Give the module a file name such as `Options.rs` for Rust. Choose the form whose new handlers should go there, or choose **Shared code** for helpers. Double-click a control to create a handler or open its existing definition. Excluding a module leaves its saved file on disk. Add the same name again to reopen it.

Both editors offer syntax highlighting, automatic indentation and bracket pairing. Press **Ctrl+J** or **Ctrl+Space** for lexical suggestions based on the language’s ThreeUI functions, words in the file, control IDs and handler names. Completion does not infer types. Use **Ctrl+]** to jump to a matching bracket, **Ctrl+M** or the gutter to fold a block, and **Tab / Shift+Tab** to indent selected lines. **Ctrl+/** toggles line comments in source files.

When a build fails, click a location above Output or press **F8**. ThreeStudio opens the source file, expands the block and marks the line. Compiler errors without a recognized source location stay in Output. If you edit a file after the build, compile again to refresh its locations.

## Projects and toolchains

Use **Ctrl+F9** to choose event breakpoints. With **F9** the debugger then waits for one of those controls. **F10** steps to the next event boundary. See the [local API and debugging guide](./docs/en/api.md) for JSON Lines, the Python client, .NET, revision checks and reviewing AI edits.

The first IDE build restores AvalonEdit 6.3.1.120 from NuGet. See the [third-party notice](./THIRD-PARTY-NOTICES.txt) and [development checklist](./docs/ROADMAP.md). Generated applications do not depend on the editor.

The IDE uses WPF on .NET 10. The designer shows representations of controls. Both the F4 preview and the finished app use C++ with Win32, Windows common controls and GDI. Install the toolchain for the language you choose separately from the IDE.

| Language | ID and source file | Build and distribution requirements |
| --- | --- | --- |
| C++20 / C17 | `cpp` · main.cpp / `c` · main.c | MSVC x64 and the Windows SDK. Statically linked, single EXE. |
| Rust | `rust` · main.rs | rustc with the default `x86_64-pc-windows-msvc` toolchain, MSVC linker and Windows SDK. Single EXE. |
| Assembly | `asm` · main.asm | MSVC's ml64.exe and link.exe, plus the Windows SDK. MASM x64, single EXE. |
| C# / VB.NET | `csharp` · main.cs / `vbnet` · main.vb | The 64-bit csc or vbc compiler from .NET Framework 4.x. The target needs the corresponding Framework runtime and the bundled ThreeUI.dll. |
| VB6 syntax subset | `vb6` · main.bas | Translated at build time using the VB.NET x64 toolchain above. See [compatibility](./docs/en/classic-basic.md) and [CaseTools](./Examples/CaseTools/main.bas). |
| Python | `python` · main.py | 64-bit Python 3 with python and pythonw on PATH. The package contains the script and a native launcher. The target also needs Python. |
| Java | `java` · main.java | A 64-bit JDK 22+ with javac and javaw on PATH. The target needs 64-bit Java 22+. |

ThreeStudio looks for Inno Setup on PATH and in common installation directories. You can also specify ISCC.exe in Settings. Distribute the entire bin folder, or use a ZIP or installer to include its contents. Installers let users choose a destination. They do not bundle or download .NET, Python or Java runtimes.

A project contains `project.three` (UTF-8 JSON, schema 1), `main.*` and optional source files listed in `modules`. All sources live in the project directory and use the same language. ThreeStudio inserts the main file and then each module in list order into a single template (`Sdk/*.in` in the source tree, `sdk/*.in` in a release). All files share a scope. For C and C++, declare functions before calling them. The template generates the entry point and event dispatcher. Check references in your code when renaming controls. **Save a copy** copies the layout, included sources and referenced models. Asset name conflicts receive a numeric suffix.

- The project's `name` determines the executable name. Start with an ASCII letter and use letters, digits, underscores or hyphens. Each form's `title` is the visible caption and supports Unicode. Control IDs must be unique across the project.
- Coordinates are logical pixels at 96 DPI. Use `anchorX` and `anchorY` for horizontal and vertical resize behavior. Older projects can keep `stretchX` and `stretchY` where no anchor is set. Combo boxes and list boxes use `|` to separate items in `text`, with a zero-based index in `value`.
- The 20 controls include labels, buttons, single-line and multiline text boxes, check boxes, radio buttons, combo boxes, list boxes, sliders, progress bars, date pickers, separators, a 2D canvas, a 3D model viewer, panels, group boxes, tabs, menus, toolbars and status bars. Interactive controls expose a default click, change or selection event.
- A `Canvas` supports `ui_line`, `ui_rect`, `ui_ellipse`, `ui_draw_text` and `ui_clear`. Use logical pixels and `0xRRGGBB` colours. Try the [ShapeLab source](./Examples/ShapeLab/main.rs) and its [test steps](./Examples/ShapeLab/steps.json).
- Add a `Model3D` and import OBJ, glTF 2.0 or GLB. Leave the path blank for a cube. Press F4 to preview. Drag to rotate, scroll to zoom and right-click to reset. Set `value` to 0 for wireframe, 1 for solid or 2 for solid with edges. The compiled app embeds the geometry. CLI examples include `three import-model MyApp --id model --path chair.glb` and `three save-copy MyApp --destination CopyOfMyApp`.
- The [glTF 2.0](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/Specification.adoc) importer handles static triangles, node transforms and base colours. Use self-contained GLB or local `.bin` buffers at or below the model directory. Importing an external glTF embeds these buffers. Textures, skins, animation and compression extensions are unsupported. Limits are 32 MiB per file, 200,000 vertices and 200,000 triangles per model. OBJ polygons use a triangle fan. Triangulate concave faces before import.
- The C ABI is in `Native/ThreeUI.h` in the source tree and `sdk/ThreeUI.h` in a release. Strings use UTF-8. Call UI functions on the UI thread. Copy the pointer's contents before calling `ui_get_text` again. Each language template contains its bindings. The Rust sample uses `text("input")`, `set_text("stats", ...)` and `focus("input")`. MASM uses the Windows x64 calling convention. Its sample echoes the input to the output label.

## CLI and AI automation

Run `three example MyCaseTools --name CaseTools` and then `three test MyCaseTools --steps MyCaseTools/steps.json`. Use `three discover --json` to list the version, examples and supported commands. For repeated requests, `three serve` keeps a JSON Lines session open.

Run these PowerShell examples in the folder containing `three.exe`. After building from source, that folder is `dist`. Keep projects in separate writable directories.

```powershell
.\three.exe tools
.\three.exe discover --json
.\three.exe new "$HOME\HelloRust" --lang rust --name HelloRust --sample
.\three.exe inspect "$HOME\HelloRust" --json
.\three.exe form "$HOME\HelloRust" --title "Rust example"
.\three.exe set "$HOME\HelloRust" --id go --text "Say hello"
.\three.exe preview "$HOME\HelloRust"
.\three.exe run "$HOME\HelloRust"
.\three.exe package "$HOME\HelloRust"
.\three.exe new "$HOME\HelloAsm" --lang asm --name HelloAsm --sample
.\three.exe build "$HOME\HelloAsm"
```

Omit `--sample` to create an empty project. Edit it with `add`, `set`, `remove`, `bind` and `code --file`. The `debug` command prints snapshots before and after each event and continues automatically. The `test` command builds the app, runs a real window in hidden mode, simulates actions and checks control state. After copying TextMeter to `$HOME\TextMeter`, run the following command.

```powershell
.\three.exe test "$HOME\TextMeter" --steps "$HOME\TextMeter\steps.json" --json
```

Use `three json request.json` or `three json -` to send a single UTF-8 JSON request. Standard output contains either `{"ok":true,"result":...}` or `{"ok":false,"error":"..."}`. Logs go to standard error. Failures return a nonzero exit code. To run this example, set `project` to the directory of your existing Rust sample.

```json
{
  "op": "app.test",
  "project": "D:/Projects/HelloRust",
  "args": {
    "steps": [
      {"op":"setText","id":"name","text":"World"},
      {"op":"click","id":"go"},
      {"op":"expect","id":"output","properties":{"text":"Hello, World"}}
    ]
  }
}
```

Use `discover` to list operations and parameters. `project.get` returns the project, source and revision. For batch edits, preview the changes with `project.check`, then switch to `project.apply` to save them. Include the last revision you read as `baseRevision`. The check validates the project structure without invoking the compiler. All edits must pass validation before the batch is written. External tools work on the saved project. Unsaved work in the IDE does not sync automatically. If there is a conflict, save a copy before reopening the project.

```json
{
  "op": "project.check",
  "project": "D:/Projects/HelloRust",
  "args": {"commands": [
    {"op":"component.add","args":{"kind":"Button","id":"about","text":"About","x":396,"y":244,"width":148,"height":32}},
    {"op":"event.bind","args":{"id":"about"}}
  ]}
}
```

Use `add-module` and `remove-module` to manage additional files. For example, `three code "$HOME\HelloRust" --source Helpers.rs --file updated.rs` replaces the contents of an existing `Helpers.rs` module with the contents of `updated.rs`. JSON clients can read `result.moduleCode` and use `code.set` with `file` to target one module. A failed build may include a `diagnostics` array with file names, one-based line and column numbers, and compiler messages.

The built-in AI assistant is optional. In Settings, enter a full Chat Completions-compatible HTTPS endpoint or a loopback HTTP address, a model name and the name of an environment variable holding your token. Only when you submit a request does ThreeStudio send your instructions, form layout, all included source files, component API and template to that endpoint. Review the proposed edits before applying them. You can undo them. Inspect generated code before running it. Builds and tests run with your local permissions, so use trusted projects only.

## Build from source

Run PowerShell in the repository root. You need the x64 .NET 10 SDK, Visual Studio's C++ desktop build tools, the Windows SDK and Inno Setup 7. The full test suite also requires all the toolchains listed above.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

- Use `-NoInstaller` to build just the runnable directory. Use `-Inno "full\path\ISCC.exe"` to choose the installer compiler. Use `-SkipNative` when the native SDK is already built and `Native` has not changed.
- `Core` handles projects, commands, builds and event debugging. `Studio` is the WPF designer. `Cli` is the command-line entry point. `Native` and `Sdk` provide the runtime and language templates. `tests` covers the IDE in six languages and integration tests for generated applications.
- `dist` contains the IDE, CLI, SDK, sample, documentation and license. A full build also produces the portable ZIP and installer. You can regenerate `build`, `dist`, `bin`, `obj` and each project's `out` directory.

## Current scope

Version `1.0.0-beta.1` builds a Windows x64 portable ZIP and Inno Setup installer from one file list, plus a SHA-256 checksum file. Use PowerShell `Get-FileHash` to check local copies. See the [test checklist](./docs/ROADMAP.md) for coverage and compatibility limits.

Each project supports up to 32 modeless windows and 1,024 controls. Existing single-file projects open directly. Debugging pauses at event boundaries. Source-line breakpoints, dependency management, VB6 project import, HTML/CSS layout and 3D animation are not yet available. Release binaries are unsigned.

## License

ThreeStudio, ThreeUI, the language templates and the bundled samples use the [MIT license](./LICENSE). You can choose a separate license for your own application code, including for commercial, closed-source software. Retain the copyright and permission notices when distributing copies or substantial portions of ThreeStudio.

Generated applications embed the ThreeUI notice in the native EXE or `ThreeUI.dll`. ZIP archives and installers created through Publish also include `ThreeUI-LICENSE.txt`. This file covers ThreeUI. Document the terms for your own app and any other dependencies separately.
