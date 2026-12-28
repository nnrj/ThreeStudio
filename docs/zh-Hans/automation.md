[English](../en/automation.md) | [简体中文](./automation.md) | [繁體中文](../zh-Hant/automation.md) | [日本語](../ja/automation.md) | [Français](../fr/automation.md) | [Русский](../ru/automation.md)

# ThreeStudio · 命令行与 AI 自动化

命令行操作磁盘上的工程。让外部工具修改工程之前，先在 IDE 中保存。这里单独创建一个 Rust 问候程序，与计数器教程互不影响。无需配置 AI 服务就能执行这些步骤。

## 1. 创建示例并读取版本标识

在 `three.exe` 所在目录打开 PowerShell。以下命令会切换到用户主目录，后续步骤请使用同一个会话。若 `StudioDemo` 已存在，请在所有示例中统一换用新名称。

```powershell
$cli = (Resolve-Path .\three.exe).Path
& $cli discover --json
Set-Location $HOME
& $cli new .\StudioDemo --name StudioDemo --lang rust --sample
& $cli inspect .\StudioDemo --json
```

`discover` 列出操作、参数和控件。`inspect` 对应 `project.get`。返回的 `result.project` 是窗体定义，`result.code` 是事件源码，`result.revision` 是这次读取的版本标识。

## 2. 写盘前预览修改

将下面的 JSON 以 UTF-8 保存为 `$HOME\StudioDemo\edit.json`。相对工程路径以进程当前工作目录为基准，此处为 `$HOME`。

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

`project.check` 在内存中校验修改。将 `result.candidate` 和 `result.code` 与之前的窗体和源码对照。确认后把 `op` 改成 `project.apply`，在最外层加入 `baseRevision`，值填刚才读到的版本标识，再运行同一条命令。若出现版本冲突，重新读取并核对差异。使用 `code.set` 会替换整个事件源文件的内容。

## 3. 测试实际程序

将下面的请求保存为 `$HOME\StudioDemo\test.json`。测试会编译程序，在隐藏的原生窗口中输入文字、点击 `go` 并检查结果。需要 [Rust 工具链](./publishing.md)。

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

成功时 `result.passed` 为 `true`。想验证失败处理，可将预期文本改成 `Hello, Ben`。错误信息会指出 `output.text` 不匹配，进程返回非零退出码。

脚本可通过标准输入向 `three json -` 发送单个 UTF-8 请求。从标准输出读取 `ok` 和 `result` 或 `error`，日志写到标准错误。若用 `test --steps`，文件中只放[步骤数组](../../Examples/TextMeter/steps.json)。

## 可选的 AI 助手

在**设置**中填写完整的 Chat Completions 地址、模型名和存放密钥的环境变量名。使用 HTTPS，本机回环服务也可用 HTTP。设置环境变量后重新启动 IDE。点击 **AI 助手 → 生成修改方案**时，提示词、窗体、源码、语言绑定和接口说明会发送给所选服务。请先审阅返回的操作，尤其是 `code.set`，再决定是否应用。编译与测试会执行本地代码。

---

[文档索引](../README.md) · [第一个小工具](./README.md) · **命令行与 AI 自动化** · [编译与发布](./publishing.md) · [多窗体](./forms.md) · [控件布局](./layout.md)
