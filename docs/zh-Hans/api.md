# 本地 API 和事件调试

[English](../en/api.md) · [简体中文](./api.md) · [文档目录](../README.md)

## Python

准备好 Rust 工具链，在刚解压且可写的发行目录中运行一次以下代码。它会创建工具、测试真实按钮、生成 ZIP，然后将工程布局和源码恢复到最初的状态，生成的 ZIP 仍会保留。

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

Python 客户端会启动 `three.exe serve`。如果将客户端放在别处，可向 `Studio` 传入命令行程序的路径。编译失败时，`StudioError.diagnostics` 会列出识别到的错误位置。

## 标准输入与输出

启动 `three serve` 后，每行输入一个 UTF-8 JSON 对象。程序按顺序处理请求，逐行回传可选请求 ID 和 `ok`，成功时包含 `result`，失败时包含 `error`。编译日志走标准错误。关闭标准输入会结束会话和关联的调试进程，无需开启 HTTP 端口。

```json
{"id":1,"op":"discover"}
{"id":2,"op":"project.get","project":"ApiExample"}
{"id":3,"op":"code.analyze","project":"ApiExample","args":{"prefix":"set_"}}
```

单次执行可用 `three json request.json`。在 .NET 10 Windows x64 项目中引用 `ThreeCore.dll`，把旁边的 `sdk` 目录复制到宿主输出目录。使用 `await using var api = new ThreeCore.StudioApi();` 创建会话，再调用 `await api.SendAsync(json);`。`ExecuteAsync` 接受 JsonObject 并直接返回结果，两种方式共用命令和版本检查。

- `project.get` 返回布局、主文件、附加模块和版本标识。写入时将最新版本填入 `baseRevision`。`project.restore` 强制核对版本，可用先前快照恢复工程。已导入但不再引用的文件会留在磁盘上。
- `code.replace` 默认只接受唯一的精确匹配，可用 `all` 替换全部。`code.analyze` 提供折叠范围、括号配对、候选词和事件位置。偏移量从零开始，以 UTF-16 代码单元计。行列号从一开始。
- `debug.start` 构建并启动程序。可以用 `args.ids` 指定控件断点，不指定时在第一个事件暂停。操作被调试程序后，调用 `debug.status` 并设置 `args.waitMs`，最多等 30000 毫秒。暂停时返回事件快照、控件值和源码位置。可用 `debug.step` 单步、`debug.continue` 继续、`debug.pause` 在下一事件边界暂停、`debug.breakpoints` 更新控件 ID 列表、`debug.stop` 停止。IDE 中按 **Ctrl+F9** 选择事件断点，**F9** 启动。
- `app.test` 可以无人值守地重放操作。可参考[绘图与模型查看器的测试步骤](../../Examples/ShapeLab/steps.json)。

## AI 提案审阅

用 `three settings` 查看本机配置，用 `--endpoint`、`--model` 和 `--keyVariable` 设置兼容 Chat Completions 的地址、模型以及保存密钥的环境变量名。需要隔离配置时，在启动进程前把 `THREESTUDIO_PROFILE` 指向独立文件夹。运行 `three ask ApiExample --prompt "加一个清空按钮"` 会把指令、工程、源码和接口上下文提交给配置的供应商。`assistant.propose` 返回待审阅的 `project.apply` 请求，确认后再调用 `api.request(proposal)`。模型只能提出编辑操作。运行生成的代码前仍需检查源码。

接口以当前用户权限操作磁盘上的工程。外部修改前先在 IDE 中保存。标准输入和本地 API 适合可信调用方，请勿直接向未受信任的请求开放配置、编译或执行权限。
