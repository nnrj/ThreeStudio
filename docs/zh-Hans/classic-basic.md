# 经典 VB 窗体事件

[English](../en/classic-basic.md) · [简体中文](./classic-basic.md) · [ThreeStudio](../../README.zh.md)

新建工程时选择 **VB6 · Classic Basic subset**。也可把 `three.exe` 所在目录加入 PATH，在可写目录运行以下命令。

```powershell
three new HelloClassic --lang vb6 --sample
three run HelloClassic
```

编辑 `main.bas`，在设计器中双击控件即可生成事件函数。新事件采用 `控件名_Click` 或 `控件名_Change`，已有绑定以工程中的名称为准。下面的代码可替换问候示例里的同名函数。

```vb
Private Sub on_go()
    Dim who As String
    who = Trim$(name.Text)
    If Len(who) = 0 Then
        MsgBox "请输入姓名"
        name.SetFocus
        Exit Sub
    End If
    output.Caption = "你好，" & who
End Sub
```

[CaseTools](../../Examples/CaseTools/project.three) 是一个大小写转换工具。[源代码](../../Examples/CaseTools/main.bas)同时用到输入变化和点击事件。运行 `three test Examples/CaseTools --steps Examples/CaseTools/steps.json` 可重放[测试步骤](../../Examples/CaseTools/steps.json)。

## 兼容范围

- 源文件采用 UTF-8 编码。构建时只转换临时文件，用 .NET Framework x64 的 VB 编译器生成程序。分发时带上 ThreeUI.dll，目标电脑需要 .NET Framework 4.x。
- 按原生控件实际能力提供 `Text`、`Caption`、`Value`、`ListIndex`、`Enabled` 和 `SetFocus`。事件中可以用窗体名或 `Me`。非模态窗体提供 `Show`、`Hide` 和 `Visible`。`Unload Me` 会关闭主窗口，或隐藏子窗口并保留其数据。
- 支持 `Option Explicit`、变量声明、条件、循环、过程、函数、常用带美元符号的字符串函数，以及独占一行的单参数 `MsgBox`。Integer 和 Long 声明分别按 16 位和 32 位转换。Variant 和 Currency 分别映射到 Object 和 Decimal。其他语法、传参和转换规则沿用 VB.NET 编译器。
- 适用于新建 ThreeStudio 工程中的常用 VB6 语法。暂不支持导入 VBP、FRM、FRX、OCX 或 COM 依赖。辅助过程调用请加括号。控件数组和 32 位 API 声明需要手工移植。编译错误会映射到原始源文件的行，改写行的列号可能有偏差。
