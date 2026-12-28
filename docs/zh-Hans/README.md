[English](../en/README.md) | [简体中文](./README.md) | [繁體中文](../zh-Hant/README.md) | [日本語](../ja/README.md) | [Français](../fr/README.md) | [Русский](../ru/README.md)

# ThreeStudio · 第一个小工具

把问候程序改成计数器。输入 `A 你 🌐`，点击按钮后应该显示 `3`。没有安装编译器也可以先体验设计和预览。

## 打开窗体

1. 在 Windows 10 或 11 x64 上安装 .NET 10 Desktop Runtime x64。保留 `ThreeStudio.exe` 旁的文件和目录，启动 IDE。界面默认跟随 Windows，可在**设置 → 界面语言**中切换。
2. 按 **Ctrl+N**，程序名称填 `CountText`，选择 **Rust** 和**问候程序 · 按钮事件**。按 **Ctrl+S**，选择一个新的工程目录。
3. 选中按钮，在**属性**中将文本改成“统计”，点击**应用**。保留输入框、按钮和结果标签的 ID `name`、`go` 和 `output`。代码通过 ID 查找控件，显示文字可以单独翻译。
4. 按 **F4**，调整原生窗口的大小，检查控件是否放得下。预览时跳过事件代码。关闭预览回到设计器。

## 编写并调试点击事件

运行前先准备好 [Rust 编译工具](./publishing.md)。在设计器中双击按钮，用下面的代码替换 `main.rs` 中已有的 `on_go` 函数。模板已提供 `text` 和 `set_text`。

```rust
fn on_go() {
    let input = text("name");
    let count = input.chars().filter(|c| !c.is_whitespace()).count();
    set_text("output", &count.to_string());
}
```

按 **F5**，输入 `A 你 🌐`，点击“统计”。这里统计的是去除空白后的 Unicode 标量值数量。一个可见字符可能包含多个标量值。

关闭程序后按 **F9**，再次输入并点击“统计”。在输出面板中找到 `before` 快照，按 **F10** 执行处理函数，对比 `after` 快照中的 `controls.output.text`。按 **F5** 继续，按 **Shift+F5** 停止。单步调试会停在事件处理前后。

## 试试多行输入

[TextMeter](../../Examples/TextMeter/project.three) 会在每次编辑时更新统计。可查看 [Rust 源码](../../Examples/TextMeter/main.rs)和[测试步骤](../../Examples/TextMeter/steps.json)。在 `three.exe` 所在目录打开 PowerShell，执行以下命令。若 `$HOME\TextMeter` 已有工程副本，跳过复制命令。

```powershell
Copy-Item -LiteralPath .\Examples\TextMeter -Destination "$HOME\TextMeter" -Recurse
.\three.exe test "$HOME\TextMeter" --steps "$HOME\TextMeter\steps.json" --json
```

返回结果中的 `result.passed` 应为 `true`。测试会输入两行文本，校验统计值，点击清空按钮，再确认各项统计归零。按 **Ctrl+O** 打开副本中的 `project.three`，就能继续修改。

---

[文档索引](../README.md) · **第一个小工具** · [命令行与 AI 自动化](./automation.md) · [编译与发布](./publishing.md) · [多窗体](./forms.md) · [控件布局](./layout.md)

## 打开内置示例

点击右上角的**示例**，选择可写目录创建工作副本。按 **Ctrl+F6** 编译并执行工程中的 `steps.json`。编辑器中按 **Ctrl+J** 补全，**Ctrl+M** 折叠，**Ctrl+F9** 选择事件断点。

[CaseTools](../../Examples/CaseTools/main.bas) 用经典 VB 窗体事件转换大小写。[ShapeLab](../../Examples/ShapeLab/main.rs) 展示三维模型和二维图表。按 **F4** 预览模型，按 **F5** 运行绘图代码。
