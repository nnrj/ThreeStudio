# ThreeStudio 1.0 Beta 1

[中文](./README.zh.md) | [English](./README.md)

ThreeStudio 是面向 Windows x64 小工具的可视化开发环境。用鼠标设计窗体，双击控件编写事件，直接预览、调试、编译和打包。IDE 和命令行使用同一个工程内核，生成的程序使用 ThreeUI 原生控件库。

**[使用手册](./docs/README.md)**　[English](./docs/en/README.md) · [简体中文](./docs/zh-Hans/README.md) · [繁體中文](./docs/zh-Hant/README.md) · [日本語](./docs/ja/README.md) · [Français](./docs/fr/README.md) · [Русский](./docs/ru/README.md)

[动手制作第一个工具](./docs/zh-Hans/README.md) · [控件布局](./docs/zh-Hans/layout.md) · [多窗体指南](./docs/zh-Hans/forms.md) · [命令行与 AI](./docs/zh-Hans/automation.md) · [编译与发布](./docs/zh-Hans/publishing.md) · [MIT 许可证](./LICENSE)

## 立即体验

首次试用可以从右上角的**示例**开始。选择 **CaseTools** 或 **ShapeLab**，指定一个空目录创建工作副本。按 **Ctrl+F6** 编译并执行随附的 `steps.json`，按 **F5** 自己操作。CaseTools 依赖 .NET Framework 4.x 的 VB 编译器。其他四个示例使用 Rust。

1. 在 Windows 10 / 11 x64 上安装 .NET 10 Desktop Runtime x64。解压便携包后保持目录完整，或运行安装程序选择安装位置。双击 `ThreeStudio.exe`。
2. 启动后是一个未保存的 C++ 示例。按 **F4** 预览真实 Win32 窗体，不需要 C++ 编译器，不执行事件代码。关闭预览回到设计器。
3. 按 **F5**，首次保存时选一个新的空文件夹。编译完成后，输入名字并点按钮。每次编译的结果都在工程下的 `out/<程序名>-<版本>-<编号>/bin/`，输出面板有打开目录按钮。
4. 在工具箱单击或拖入控件，拖动右下角调整大小。在属性面板修改位置、宽高、文本和标识符。双击控件跳转到代码或生成默认事件。设计、代码和 JSON 可以切换编辑。使用 Ctrl+Z / Ctrl+Y 撤销和重做。
5. 点右上角的工具链按钮检查所需编译器，设置中可选择 Inno Setup 和界面语言。默认跟随 Windows 显示语言，支持 English、简体中文、繁體中文、日本語、Français、Русский。无法匹配时使用英语。部分编译器和内核诊断保留原文。

| 操作 | 快捷键 |
| --- | --- |
| 新建 / 打开 `project.three` | Ctrl+N / Ctrl+O |
| 添加窗体 | Ctrl+Shift+N |
| 框选 / 增减选中控件 / 全选同层控件 | 拖动空白处 / Ctrl 或 Shift + 单击 / Ctrl+A |
| 复制 / 剪切 / 粘贴 / 创建副本 | Ctrl+C / Ctrl+X / Ctrl+V / Ctrl+D |
| 微调 1 或 8 像素 / 取消拖动 / 删除所选控件 | 方向键或 Shift+方向键 / Esc / Del |
| 添加源码模块 / 切换源文件 | Ctrl+Shift+M / Ctrl+Tab |
| 在代码页搜索所有源文件 | Ctrl+Shift+F |
| 定位编译错误 / 上一处错误 | F8 / Shift+F8 |
| 在代码或 JSON 中查找 / 下一处 / 上一处 | Ctrl+F / F3 / Shift+F3 |
| 保存 / 另存为 | Ctrl+S / Ctrl+Shift+S |
| 原生预览 / 编译运行 / 编译 | F4 / F5 / F6 |
| 编译并运行工程测试 / 选择事件断点 | Ctrl+F6 / Ctrl+F9 |
| 发布安装包和 ZIP | F7，单独生成 ZIP 可用发布菜单 |
| 启动事件调试 | F9，操作应用后会在事件前后暂停并显示控件状态 |
| 下一次暂停 / 继续 / 停止 | F10 / F5 / Shift+F5 |

**Rust 示例**　将整个 `Examples/TextMeter` 文件夹复制到自己的开发目录，用 Ctrl+O 打开其中的 [project.three](./Examples/TextMeter/project.three)，按 F5。它会在输入时实时统计 Unicode 标量值、非空白字符数、行数和 UTF-8 字节数。换行统一为 LF，组合字符可能计为多个标量。可查看[事件代码](./Examples/TextMeter/main.rs)和[自动测试步骤](./Examples/TextMeter/steps.json)。

## 在选项卡之间处理文本

将整个 `Examples/ListMaker` 目录复制到自己的工作区，打开其中的 [project.three](./Examples/ListMaker/project.three)。点击设计器中的“原文”和“结果”切换编辑页面。选中选项卡控件，在属性中设置**启动页**。按 **F4** 可检查页面切换和窗口缩放，按 **F5** 运行 Rust 事件代码。试着从工具栏添加编号，用结果替换原文，再从“编辑”菜单去掉编号。底部状态栏会显示处理结果。

工具箱底部新增**容器**和**菜单和栏**。把控件拖进面板、分组框或选项卡，也可以先选中容器再单击工具箱。子控件相对容器定位。复制或删除容器会同时处理它包含的所有控件。查看[布局指南](./docs/zh-Hans/layout.md)、[示例代码](./Examples/ListMaker/main.rs)和[自动测试](./Examples/ListMaker/steps.json)。

## 把三个按钮排成一行

在窗体上放三个按钮，先单击位置正确的按钮，再按住 Ctrl 依次选中另外两个。右侧属性面板中，选择**顶端对齐**，再点**等距分布 → 水平**。第一个选中的按钮是参考控件，实线框标出它的位置。分布时会保留最左和最右按钮的位置。

拖动控件时可沿参考线贴齐，按住 Alt 可暂时关闭智能对齐和网格吸附。在**窗口缩放锚定**中把垂直方向设为**靠下**，点**应用**，按 **F4** 试着拉高窗体。三个按钮会保持原有的下边距。[控件布局指南](./docs/zh-Hans/layout.md)还介绍了跨窗体操作和对应的命令行、JSON 用法。

## 试做一个双窗体工具

按 **Ctrl+N** 选择 **双窗体 · 问候与结果**。选中 `MainForm` 的 `go` 按钮，查看属性中的 **点击后**。运行时，事件代码会先更新问候语，再打开 `ResultForm`。按 **F4** 可以从当前窗体预览跳转，不执行事件代码。按 **F5** 从主窗体运行整个应用。在代码编辑器顶部的列表里可以跨窗体跳转到事件函数。按 **F9** 调试，用 **F10** 对照事件前后的窗体状态和控件值。

想试试实际工具，可以把 `Examples/LineTidy` 整个目录复制到可写位置，打开其中的 [project.three](./Examples/LineTidy/project.three)。运行后在“整理选项”窗口勾选排序或去重，主窗口就会更新结果。可查看[文本处理代码](./Examples/LineTidy/main.rs)、[选项模块](./Examples/LineTidy/Options.rs)、[测试步骤](./Examples/LineTidy/steps.json)和[多窗体指南](./docs/zh-Hans/forms.md)。

## 按窗体组织代码

选中窗体，按 **Ctrl+Shift+M** 添加模块。为文件命名，例如 Rust 工程里的 `Options.rs`。选择关联窗体后，双击该窗体上的控件，新建的事件函数会写入这个文件，已有函数会直接跳到原来的定义。共用函数可以放进“公共代码”模块。从工程里排除模块会保留已保存的文件，重新添加同名模块即可载入。

代码和 JSON 编辑器支持语法着色、自动缩进及括号配对。按 **Ctrl+J** 或 **Ctrl+空格** 显示补全列表，可选当前语言的 ThreeUI 函数、源码中的单词、控件 ID 和事件名。这是词法补全，不做类型推断。按 **Ctrl+]** 跳到另一侧括号，按 **Ctrl+M** 或点击行号旁的方框折叠代码。选中多行用 **Tab / Shift+Tab** 调整缩进，代码页用 **Ctrl+/** 切换注释。

编译失败时，点击输出面板上方的错误提示，或按 **F8** 跳到出错的源文件。编辑器会展开对应代码块并标出出错行。无法识别源码位置的错误仍会在输出面板显示。修改源码后，请重新编译以更新错误位置。

## 工程与编译环境

按 **Ctrl+F9** 选择事件断点，按 **F9** 启动后会等到指定控件的事件才暂停。**F10** 前进到下一个事件边界。JSON Lines、Python 客户端、.NET 调用、版本检查和 AI 提案审阅见[本地 API 和调试指南](./docs/zh-Hans/api.md)。

首次从源码编译 IDE 时，.NET SDK 会从 NuGet 还原 AvalonEdit 6.3.1.120。详见[第三方许可](./THIRD-PARTY-NOTICES.txt)和[开发验收记录](./docs/ROADMAP.md)。生成的应用无需此编辑器。

IDE 基于 .NET 10 WPF，设计器使用控件示意图。F4 和最终应用使用 C++ Win32、系统通用控件和 GDI。安装 IDE 不会自动安装编译器。按所选语言准备对应工具即可。

| 编程语言 | 标识与源文件 | 构建和分发 |
| --- | --- | --- |
| C++20 / C17 | `cpp` · main.cpp / `c` · main.c | MSVC x64 及 Windows SDK，静态链接单 EXE |
| Rust | `rust` · main.rs | rustc，默认工具链 x86_64-pc-windows-msvc，MSVC 链接工具和 Windows SDK，单 EXE |
| 汇编 | `asm` · main.asm | MSVC 的 ml64.exe、link.exe 及 Windows SDK，MASM x64，单 EXE |
| C# / VB.NET | `csharp` · main.cs / `vbnet` · main.vb | Windows .NET Framework 4.x 的 64 位 csc / vbc，目标机需要对应 Framework 及随包 ThreeUI.dll |
| VB6 常用语法子集 | `vb6` · main.bas | 构建时转为 VB.NET，使用同一套 x64 工具链。见[兼容范围](./docs/zh-Hans/classic-basic.md)和 [CaseTools 实例](./Examples/CaseTools/main.bas) |
| Python | `python` · main.py | 64 位 Python 3，PATH 中有 python 和 pythonw，分发包含脚本和原生启动器，目标机也需要 Python |
| Java | `java` · main.java | 64 位 JDK 22+，PATH 中有 javac 和 javaw，目标机需要 64 位 Java 22+ |

安装包使用 Inno Setup。自动检测 PATH 和常用目录，也可在设置里指定 ISCC.exe。发布项目时保留整个 bin 目录，使用 ZIP 或安装包可一次包含其中所有文件。安装包允许自选目录，不会内置或下载 .NET、Python 和 Java 运行时。

工程包含 `project.three`（UTF-8 JSON，schema 1）、主源文件 `main.*` 和可选的 `modules` 列表。所有源文件放在工程目录中，使用同一种语言。编译时先放入主文件，再按列表顺序放入各模块，共用一份语言模板（源码中的 `Sdk/*.in`，发行包中的 `sdk/*.in`）和作用域。C 和 C++ 跨文件调用函数时要注意提前声明。模板负责生成入口和事件分派函数。重命名控件时，请核对代码里引用的 ID。另存为会复制工程、所有已加入的源码和引用的模型，重名模型会自动改名。

- 工程的 `name` 是可执行文件名，使用英文字母开头，可包含数字、下划线和短横线。每个窗体有独立的显示标题 `title`，可以包含中文。控件 ID 在整个工程内必须唯一。
- 坐标为 96 DPI 下的逻辑像素。`anchorX`、`anchorY` 分别控制水平和垂直锚定，未指定时兼容旧工程的 `stretchX`、`stretchY`。下拉框和列表的 text 用 `|` 分隔，value 为从 0 开始的索引。
- 20 种控件包括标签、按钮、单行和多行文本、复选框、单选按钮、下拉框、列表、滑块、进度条、日期、分隔线、二维画布、三维模型、面板、分组框、选项卡、菜单栏、工具栏和状态栏。交互控件按类型触发点击、改变或选择事件。
- 画布 `Canvas` 提供 `ui_line`、`ui_rect`、`ui_ellipse`、`ui_draw_text` 和 `ui_clear`。坐标采用逻辑像素，颜色为 `0xRRGGBB`。参考 [ShapeLab 源码](./Examples/ShapeLab/main.rs)和[交互测试](./Examples/ShapeLab/steps.json)。
- 添加 `Model3D` 后可导入 OBJ、glTF 2.0 或 GLB 文件，留空显示立方体。按 F4 预览，拖动旋转，滚轮缩放，右键复位。`value` 为 0、1、2 时分别显示线框、实体、实体和边线。程序会嵌入静态几何数据。命令行可用 `three import-model MyApp --id model --path chair.glb` 和 `three save-copy MyApp --destination CopyOfMyApp`。
- [glTF 2.0](https://github.com/KhronosGroup/glTF/blob/main/specification/2.0/Specification.adoc) 支持三角面、节点变换和基础色。请使用自包含 GLB 或提供同目录及其子目录内的本地 `.bin` 数据。外部 glTF 导入时会嵌入缓冲区。暂不解析贴图、蒙皮、动画或压缩扩展。单个文件最多 32 MiB，每个模型最多 20 万顶点和 20 万三角面。OBJ 多边形按扇形拆分，复杂凹面请先三角化。
- C ABI 见源码中的 `Native/ThreeUI.h` 或发行包中的 `sdk/ThreeUI.h`。字符串使用 UTF-8，UI 接口在界面线程调用，`ui_get_text` 的指针在下一次读取前有效。各语言的封装见对应模板。Rust 示例使用 `text("input")`、`set_text("stats", ...)` 和 `focus("input")`。MASM 采用 Windows x64 调用约定，自动生成的例子把输入原样写到结果标签。

## 命令行和 AI 自动化

快速创建可编辑的示例副本可用 `three example MyCaseTools --name CaseTools`，再用 `three test MyCaseTools --steps MyCaseTools/steps.json` 验证。`three discover --json` 返回版本、示例列表和可用命令。需要多次调用时，可通过 `three serve` 持续读写 JSON 行。

在含 `three.exe` 的目录执行以下 PowerShell 示例。源码构建后该目录为 `dist`。工程建议放在有写权限的独立目录。

```powershell
.\three.exe tools
.\three.exe discover --json
.\three.exe new "$HOME\HelloRust" --lang rust --name HelloRust --sample
.\three.exe inspect "$HOME\HelloRust" --json
.\three.exe form "$HOME\HelloRust" --title "Rust 示例"
.\three.exe set "$HOME\HelloRust" --id go --text "打招呼"
.\three.exe preview "$HOME\HelloRust"
.\three.exe run "$HOME\HelloRust"
.\three.exe package "$HOME\HelloRust"
.\three.exe new "$HOME\HelloAsm" --lang asm --name HelloAsm --sample
.\three.exe build "$HOME\HelloAsm"
```

去掉 `--sample` 创建空白工程。可使用 `add`、`set`、`remove`、`bind`、`code --file` 编辑。`debug` 输出事件前后快照并自动继续。`test` 会构建并执行真实的隐藏窗口，模拟操作并校验控件状态。示例工程复制到 `$HOME\TextMeter` 后可执行以下命令。

```powershell
.\three.exe test "$HOME\TextMeter" --steps "$HOME\TextMeter\steps.json" --json
```

`three json request.json` 或 `three json -` 接收单个 UTF-8 JSON 请求。标准输出是 `{"ok":true,"result":...}` 或 `{"ok":false,"error":"..."}`，日志写到标准错误。失败退出码非零。下例把 project 改成已有的 Rust 示例路径即可运行。

```json
{
  "op": "app.test",
  "project": "D:/Projects/HelloRust",
  "args": {
    "steps": [
      {"op":"setText","id":"name","text":"世界"},
      {"op":"click","id":"go"},
      {"op":"expect","id":"output","properties":{"text":"Hello, 世界"}}
    ]
  }
}
```

`discover` 列出操作和参数。`project.get` 返回工程、代码和 revision。批量编辑可先用 `project.check` 预检，再改成 `project.apply` 提交，建议带上刚读取的 baseRevision。预检校验结构，不运行编译器。批量编辑只在全部命令有效后写盘。外部工具操作磁盘上的工程，IDE 内的未保存改动不会自动同步。冲突时先另存一份再重新打开。

```json
{
  "op": "project.check",
  "project": "D:/Projects/HelloRust",
  "args": {"commands": [
    {"op":"component.add","args":{"kind":"Button","id":"about","text":"关于","x":396,"y":244,"width":148,"height":32}},
    {"op":"event.bind","args":{"id":"about"}}
  ]}
}
```

用 `add-module` 和 `remove-module` 添加或排除模块。例如，`three code "$HOME\HelloRust" --source Helpers.rs --file updated.rs` 会用 `updated.rs` 的内容替换工程中已有的 `Helpers.rs`。JSON 客户端可读取 `result.moduleCode`，用 `code.set` 的 `file` 参数指定要修改的文件。编译失败时，`diagnostics` 数组会列出能定位的错误，包括文件名、从 1 开始的行列号和编译器消息。

内置 AI 助手可选。设置中填写兼容 Chat Completions 的完整 HTTPS 地址或本机回环 HTTP 地址、模型名，以及保存令牌的环境变量名。只有主动发送时才会向该地址提交指令、工程布局、工程中所有已加入的源码、组件 API 和模板。返回的编辑操作先预览、确认后应用，可以撤销。请检查生成的源码再运行。编译和测试均会使用本机权限，只对可信工程执行。

## 从源码构建

在源码根目录用 PowerShell 执行。需要 .NET 10 SDK x64、Visual Studio 的桌面 C++ 生成工具、Windows SDK 和 Inno Setup 7。完整测试需要上表中的全部工具链。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

- `-NoInstaller` 只构建运行目录，`-Inno "完整路径\ISCC.exe"` 手动指定编译器。已有原生 SDK 并且 Native 未变更时可用 `-SkipNative`。
- `Core` 管理工程、命令、构建和事件调试。`Studio` 是 WPF 设计器。`Cli` 是命令行入口。`Native` 和 `Sdk` 提供运行时及模板。`tests` 包含六语言窗口检查和生成程序的集成测试。
- `dist` 内有 IDE、CLI、SDK、示例、文档和许可证，以及完整构建时的便携 ZIP 和安装程序。`build`、`dist`、`bin`、`obj`、工程的 `out` 均可重新生成。

## 当前范围

发行版本号为 `1.0.0-beta.1`。本地构建同时生成 x64 便携 ZIP、Inno Setup 安装程序和 SHA-256 校验文件。两个包共用文件清单。首次部署时可用 PowerShell 的 `Get-FileHash` 与校验文件核对。关于运行时、兼容边界和测试方式，见[验收说明](./docs/ROADMAP.md)。

每个工程最多支持 32 个非模态窗体、1,024 个控件。旧版单文件工程可直接打开。调试在控件事件前后暂停。源代码行断点、依赖管理、VB6 工程导入、HTML/CSS 布局和三维动画尚未实现。发布包未做代码签名。

## 开源许可

ThreeStudio、ThreeUI、语言模板和随附示例采用 [MIT 许可证](./LICENSE)。你可以为自己编写的应用代码选择许可证，包括用于商业闭源软件。分发 ThreeStudio 或其中的实质性部分时，请保留版权声明及许可文本。

生成的程序将 ThreeUI 许可嵌入原生 EXE 或 `ThreeUI.dll`。使用发布功能生成的 ZIP 和安装包还附有 `ThreeUI-LICENSE.txt`。该文件说明 ThreeUI 的授权，应用自身及其他依赖的授权请另行注明。
