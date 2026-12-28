# Classic VB form events

[English](./classic-basic.md) · [简体中文](../zh-Hans/classic-basic.md) · [ThreeStudio](../../README.md)

Choose **VB6 · Classic Basic subset** in New Project or run the following commands in a writable folder with `three.exe` on PATH.

```powershell
three new HelloClassic --lang vb6 --sample
three run HelloClassic
```

Edit `main.bas` and double-click a control in Design to create its event handler. New bindings use `control_Click` or `control_Change`. A name already bound in the form takes precedence. Here is an alternative body for the sample.

```vb
Private Sub on_go()
    Dim who As String
    who = Trim$(name.Text)
    If Len(who) = 0 Then
        MsgBox "Enter a name"
        name.SetFocus
        Exit Sub
    End If
    output.Caption = "Hello, " & who
End Sub
```

Try [CaseTools](../../Examples/CaseTools/project.three). Its [source](../../Examples/CaseTools/main.bas) uses both change and click events. Replay its [checks](../../Examples/CaseTools/steps.json) with `three test Examples/CaseTools --steps Examples/CaseTools/steps.json`.

## Compatibility

- Use UTF-8 `.bas` files. The front end preserves the original files and emits a temporary VB source for the .NET Framework x64 compiler. Distribute the resulting EXE with ThreeUI.dll. The target requires .NET Framework 4.x.
- Controls expose `Text`, `Caption`, `Value`, `ListIndex`, `Enabled` and `SetFocus` where the native widget supports them. Refer to a named form or `Me` in an event. `Show`, `Hide` and `Visible` operate on modeless forms. `Unload Me` closes the main window or hides a secondary window, retaining its data.
- Supported examples include `Option Explicit`, `Dim`, `If`, `For`, `Sub`, `Function`, common string functions with a dollar suffix and standalone single-argument `MsgBox` statements. Integer and Long declarations map to 16 and 32 bits. Variant and Currency map to Object and Decimal. Other syntax, argument passing and conversions follow the VB.NET compiler.
- This is a compatibility subset for new ThreeStudio projects. It does not import VBP, FRM, FRX, OCX or COM dependencies. Use parentheses for helper calls. Static control arrays and 32-bit API declarations need porting. Compiler diagnostics map back to the original source line. Columns on rewritten lines can differ.
