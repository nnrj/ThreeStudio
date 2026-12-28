[English](../en/forms.md) | [简体中文](./forms.md) | [繁體中文](../zh-Hant/forms.md) | [日本語](../ja/forms.md) | [Français](../fr/forms.md) | [Русский](../ru/forms.md)

# ThreeStudio · 用两个窗体完成一个小工具

## 先试双窗体模板

1. 按 **Ctrl+N**，选择 **Rust** 和 **双窗体 · 问候与结果**，保存到新目录。点击设计器上方的标签可在 `MainForm` 和 `ResultForm` 之间切换。
2. 选中 `MainForm`，按 **F4**，点击 **Say hello**。此时会弹出结果窗口，里面仍是占位符。预览会执行按钮的跳转设置，跳过事件代码。关闭预览主窗口。
3. 装好 [Rust 工具链](./publishing.md)后按 **F5**。输入 `Ada`，点击 **Say hello**。`on_go` 会先把 `Hello, Ada` 写入 `output`，然后才显示结果窗口。点 **Back** 隐藏结果窗口，关闭主窗口退出程序。
4. 按 **F9** 启动调试，在应用里点击按钮，按 **F10**。右侧的事件监视会列出每个窗体是否可见，并标出 `output` 的新旧值。按 **F5** 继续，按 **Shift+F5** 停止调试。

## 给工程加一个选项窗口

按 **Ctrl+Shift+N** 添加窗体，将窗体 ID 改为 `Options` 并应用。回到 `MainForm` 添加一个按钮，把 **点击后** 设为 `Options`。再到 `Options` 添加一个按钮，选择 **隐藏当前窗体**（`@hide`）。运行时，点辅助窗体标题栏的关闭按钮也会隐藏它。下次打开时，之前的输入还在，直到程序退出。

控件 ID 在整个工程中唯一。即使选项窗体处于隐藏状态，主窗体也可以用 ID 读取其中的选项。可参考 [LineTidy 工程](../../Examples/LineTidy/project.three)、[Rust 代码](../../Examples/LineTidy/main.rs)和[测试步骤](../../Examples/LineTidy/steps.json)。下表中的函数都接收一个窗体 ID。

| 语言 | 显示 | 隐藏 | 查询可见性 |
| --- | --- | --- | --- |
| C / C++ / MASM x64 | `ui_show_form` | `ui_hide_form` | `ui_form_visible` |
| Rust / Python | `show_form` | `hide_form` | `form_visible` |
| C# / VB.NET | `ShowForm` | `HideForm` | `FormVisible` |
| Java | `showForm` | `hideForm` | `formVisible` |

[JSON 接口](./automation.md)提供 `form.add`、`form.set` 和 `form.remove`。用 `component.add` 的 `form` 参数指定所属窗体，按钮的 `targetForm` 指定点击后的目标。重命名窗体会更新按钮链接，删除窗体会移除其中的控件并清除相关链接。两种操作都会保留源代码，请手动核对代码里引用的 ID。

## 自动验证窗口跳转

在 `three.exe` 所在目录用 PowerShell 新建工程。请选择尚未使用的目录。

```powershell
.\three.exe new "$HOME\HelloForms" --name HelloForms --lang rust --template forms
```

将下面的数组以 UTF-8 保存为 `$HOME\HelloForms\steps.json`。最后两步验证 **Back** 按钮能隐藏结果窗口。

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

运行测试，成功时 `result.passed` 为 `true`。

```powershell
.\three.exe test "$HOME\HelloForms" --steps "$HOME\HelloForms\steps.json" --json
```

## 按窗体拆分事件代码

打开上面的 Rust 工程，选中 `ResultForm`，按 **Ctrl+Shift+M**。创建 `ResultForm.rs`，关联窗体保留为 `ResultForm`。回到设计器，双击 **Back** 按钮。新生成的事件函数会写入新文件，已有函数仍在原来的文件里。想存放通用函数，可以在添加模块时选择“公共代码”。

按 **Ctrl+Tab** 切换文件。在代码页按 **Ctrl+Shift+F** 搜索所有源文件。点击编译错误或按 **F8** 跳到出错位置。源码改动后请重新编译。从工程排除模块会保留已保存的磁盘文件。

编译时，ThreeStudio 先放入 `main.rs`，再按 `project.three` 中的顺序放入各模块，所有文件共享作用域。以 LineTidy 为例，[Options.rs](../../Examples/LineTidy/Options.rs) 读取整理选项。点击“恢复默认”后，它会调用 [main.rs](../../Examples/LineTidy/main.rs) 中的 `on_clean`，立即更新结果。

也可以从 PowerShell 完成上面的操作。请使用刚创建的 `HelloForms` 工程，在设计器里添加模块之前运行以下命令。

```powershell
.\three.exe add-module "$HOME\HelloForms" --source ResultForm.rs --form ResultForm
.\three.exe bind "$HOME\HelloForms" --id back
.\three.exe inspect "$HOME\HelloForms" --json
```

JSON 客户端可以调用 `module.add`、`module.remove` 和 `event.bind`。用 `code.set` 更新代码时，通过 `file` 指定文件。`project.get` 返回主文件内容 `code` 和其他文件的内容 `moduleCode`。编译失败时，能定位的错误会出现在 `diagnostics` 数组中，每项含 `file`、`line`、`column` 和 `message`。

---

[文档索引](../README.md) · [第一个小工具](./README.md) · [命令行与 AI 自动化](./automation.md) · [编译与发布](./publishing.md) · **多窗体** · [控件布局](./layout.md)
