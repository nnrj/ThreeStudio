[English](./publishing.md) | [简体中文](../zh-Hans/publishing.md) | [繁體中文](../zh-Hant/publishing.md) | [日本語](../ja/publishing.md) | [Français](../fr/publishing.md) | [Русский](../ru/publishing.md)

# ThreeStudio · Building and publishing

## Choose the toolchain

The IDE needs the x64 .NET 10 Desktop Runtime. Your application has its own requirements. Use **Detect toolchains** in the upper-right corner to see which tools ThreeStudio found. Install only what your chosen language needs.

| Language and CLI ID | Build machine | Target machine |
| --- | --- | --- |
| C++20 `cpp`, C17 `c` | MSVC x64 and Windows SDK | Native EXE |
| Rust `rust` | `rustc` with `x86_64-pc-windows-msvc`, MSVC linker and Windows SDK | Native EXE |
| MASM x64 `asm` | `ml64.exe`, `link.exe` and Windows SDK | Native EXE |
| C# `csharp`, VB.NET `vbnet` | 64-bit `csc` or `vbc` from .NET Framework 4.x | .NET Framework 4.x and bundled `ThreeUI.dll` |
| VB6 syntax subset `vb6` | .NET Framework 4.x · `vbc` x64 | .NET Framework 4.x · `ThreeUI.dll` |
| Python `python` | 64-bit Python 3 with `python.exe` and `pythonw.exe` on PATH | 64-bit Python 3 with `pythonw.exe` on PATH and the complete package |
| Java `java` | 64-bit JDK 22+ with `javac.exe` on PATH | 64-bit Java 22+ with `javaw.exe` on PATH and the complete package |

If F4 works but F5 fails, read the first compiler error in **Output**. A missing `link.exe` in a Rust build usually means the MSVC desktop tools are missing or the wrong Rust target is active. Restart the IDE after changing PATH.

## Publish an application

1. In the form properties, check the application name, caption and version. The name becomes the EXE filename. Use a stable name for updates because the installer also uses it for the application ID.
2. Press **F6** to build or choose **Publish → Portable ZIP**. Press **F7** for both a ZIP and an installer. Install Inno Setup 7 for the installer. Set the path to `ISCC.exe` in **Settings** if automatic detection fails.
3. Open the output folder under `out/<name>-<version>-<id>/`. Each build gets a separate directory. For a portable release, extract the ZIP into an empty folder and test there. Check any required language runtime on a second machine.

From the folder containing `three.exe`, choose the command for the output you need. Replace the path with your own project or use [StudioDemo](./automation.md). Each build or packaging command compiles again.

```powershell
.\three.exe tools --json
.\three.exe build "$HOME\StudioDemo" --json
.\three.exe zip "$HOME\StudioDemo" --json
.\three.exe package "$HOME\StudioDemo" --json
```

For JSON output, read `result.exe`, `result.zip` and `result.installer`. An artifact that was not requested has a null path.

## License and distribution

The [MIT license](../../LICENSE) covers ThreeStudio and ThreeUI. The native EXE or `ThreeUI.dll` embeds the notice as Windows resource `RCDATA 502`. Keep `ThreeUI-LICENSE.txt` in ZIP and installer distributions. Choose terms for your own code separately and check third-party dependencies, fonts and model assets before sharing them.

## Build the IDE from source

In the repository root, use the .NET 10 SDK x64, Visual Studio C++ desktop build tools and Windows SDK. The first command creates the runnable `dist` folder. The second also runs all tests and builds both release packages. It requires Inno Setup 7 and every toolchain in the table.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoInstaller
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

The `dist` folder contains the IDE, CLI, SDK, documentation and example. Keep your own projects outside `dist` so rebuilding cannot overwrite your changes.

---

[All guides](../README.md) · [Your first tool](./README.md) · [CLI and AI automation](./automation.md) · **Building and publishing** · [Multiple forms](./forms.md) · [Control layout](./layout.md)
