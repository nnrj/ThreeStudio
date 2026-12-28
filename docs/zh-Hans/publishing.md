[English](../en/publishing.md) | [简体中文](./publishing.md) | [繁體中文](../zh-Hant/publishing.md) | [日本語](../ja/publishing.md) | [Français](../fr/publishing.md) | [Русский](../ru/publishing.md)

# ThreeStudio · 编译与发布

## 选择工具链

IDE 需要 .NET 10 Desktop Runtime x64。生成的应用有各自的运行要求。点击右上角的**检测工具链**，查看 ThreeStudio 找到的程序。按所选语言准备工具即可。

| 编程语言与命令行标识 | 开发电脑 | 用户电脑 |
| --- | --- | --- |
| C++20 `cpp`、C17 `c` | MSVC x64 和 Windows SDK | 原生 EXE |
| Rust `rust` | 目标为 `x86_64-pc-windows-msvc` 的 `rustc`、MSVC 链接器和 Windows SDK | 原生 EXE |
| MASM x64 `asm` | `ml64.exe`、`link.exe` 和 Windows SDK | 原生 EXE |
| C# `csharp`、VB.NET `vbnet` | .NET Framework 4.x 提供的 64 位 `csc` 或 `vbc` | .NET Framework 4.x 和随包的 `ThreeUI.dll` |
| VB6 常用语法子集 `vb6` | .NET Framework 4.x · `vbc` x64 | .NET Framework 4.x · `ThreeUI.dll` |
| Python `python` | 64 位 Python 3，PATH 中有 `python.exe` 和 `pythonw.exe` | 64 位 Python 3，PATH 中有 `pythonw.exe`，保留完整发行包 |
| Java `java` | 64 位 JDK 22+，PATH 中有 `javac.exe` | 64 位 Java 22+，PATH 中有 `javaw.exe`，保留完整发行包 |

若 F4 能预览但 F5 失败，请先看**输出**中的第一条编译错误。Rust 工程找不到 `link.exe` 时，检查 MSVC 桌面开发工具和 Rust 目标平台。修改 PATH 后请重启 IDE。

## 发布自己的应用

1. 在窗体属性中检查程序名称、标题和版本号。程序名称决定 EXE 文件名，也参与生成安装程序的应用 ID。发布升级版时尽量保持名称稳定。
2. 按 **F6** 编译，或选择**发布 → 便携 ZIP**。按 **F7** 同时生成 ZIP 和安装包。制作安装包需要 Inno Setup 7。若自动检测失败，在**设置**中指定 `ISCC.exe`。
3. 打开工程下的 `out/<名称>-<版本>-<编号>/`。每次编译都会新建一个目录。发布前将 ZIP 解压到空文件夹中试运行，并在另一台电脑上检查所需运行环境。

在 `three.exe` 所在目录按需选用下列命令。将路径改成自己的工程，或使用 [StudioDemo 示例](./automation.md)。每条编译或打包命令都会重新编译。

```powershell
.\three.exe tools --json
.\three.exe build "$HOME\StudioDemo" --json
.\three.exe zip "$HOME\StudioDemo" --json
.\three.exe package "$HOME\StudioDemo" --json
```

JSON 结果中，`result.exe`、`result.zip` 和 `result.installer` 分别指向可执行文件、压缩包和安装包。没有请求的产物路径为 `null`。

## 许可与分发

ThreeStudio 和 ThreeUI 采用 [MIT 许可证](../../LICENSE)。原生 EXE 或 `ThreeUI.dll` 会将许可文本嵌入 Windows 资源 `RCDATA 502`。分发 ZIP 或安装包时请保留 `ThreeUI-LICENSE.txt`。你可以单独为自己的代码选择许可证。发布前还要检查第三方依赖、字体和模型素材的授权。

## 从源码构建 IDE

在仓库根目录使用 .NET 10 SDK x64、Visual Studio 桌面 C++ 生成工具和 Windows SDK。第一条命令生成可运行的 `dist` 目录。第二条命令还会执行完整测试并生成两种发行包，需要 Inno Setup 7 和表中所有工具链。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoInstaller
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

`dist` 中含有 IDE、命令行、SDK、文档和示例。请把自己的工程保存在 `dist` 之外，以免重新构建时覆盖改动。

---

[文档索引](../README.md) · [第一个小工具](./README.md) · [命令行与 AI 自动化](./automation.md) · **编译与发布** · [多窗体](./forms.md) · [控件布局](./layout.md)
