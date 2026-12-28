[English](./README.md) | [简体中文](../zh-Hans/README.md) | [繁體中文](../zh-Hant/README.md) | [日本語](../ja/README.md) | [Français](../fr/README.md) | [Русский](../ru/README.md)

# ThreeStudio · Your first tool

Turn the greeting sample into a counter. Given `A 你 🌐`, the button should display `3`. You can try the designer and preview without a compiler.

## Open a form

1. Install the x64 .NET 10 Desktop Runtime on Windows 10 or 11 x64. Keep the files next to `ThreeStudio.exe` together. Start the IDE. Choose **Settings → Interface language** if you want to override the Windows display language.
2. Press **Ctrl+N**, name the app `CountText` and select **Rust** and **Greeting with button event**. Press **Ctrl+S** and choose a new project folder.
3. Select the button. In **Properties**, change its text to `Count` and click **Apply**. Keep the IDs `name`, `go` and `output`. The code looks up controls by ID, so their captions can be translated independently.
4. Press **F4**. Resize the native window and check how the controls fit. Preview skips the handlers. Close it to return to the designer.

## Write and debug the click handler

Install the [Rust build tools](./publishing.md) before running the app. Double-click the button in the designer. Replace the existing `on_go` function in `main.rs` with the following code. The template supplies `text` and `set_text`.

```rust
fn on_go() {
    let input = text("name");
    let count = input.chars().filter(|c| !c.is_whitespace()).count();
    set_text("output", &count.to_string());
}
```

Press **F5**, type `A 你 🌐` and click **Count**. The function counts Unicode scalar values other than whitespace. A single visible character can consist of several scalar values.

Close the app and press **F9**. Enter the same text and click **Count**. Look for `before` in the Output panel. Press **F10** to run the handler and compare `controls.output.text` in the `after` snapshot. Press **F5** to continue or **Shift+F5** to stop. Stepping works at event boundaries.

## Try multiline input

[TextMeter](../../Examples/TextMeter/project.three) updates the count on every edit. Read the [Rust source](../../Examples/TextMeter/main.rs) and [test steps](../../Examples/TextMeter/steps.json). From the directory containing `three.exe`, run the following commands in PowerShell. Skip the copy if you already have a working copy in `$HOME\TextMeter`.

```powershell
Copy-Item -LiteralPath .\Examples\TextMeter -Destination "$HOME\TextMeter" -Recurse
.\three.exe test "$HOME\TextMeter" --steps "$HOME\TextMeter\steps.json" --json
```

Look for `result.passed` set to `true`. The test enters two lines, checks the counts, clicks the clear button and checks that the totals return to zero. Open your copy of `project.three` with **Ctrl+O** to experiment.

---

[All guides](../README.md) · **Your first tool** · [CLI and AI automation](./automation.md) · [Building and publishing](./publishing.md) · [Multiple forms](./forms.md) · [Control layout](./layout.md)

## Try a bundled example

Choose **Examples** and a writable folder for a working copy. **Ctrl+F6** builds and runs its `steps.json` tests. Use **Ctrl+J** for suggestions, **Ctrl+M** to fold code and **Ctrl+F9** for event breakpoints.

[CaseTools](../../Examples/CaseTools/main.bas) converts letter case using classic VB form events. [ShapeLab](../../Examples/ShapeLab/main.rs) draws a chart and displays a 3D model. Use **F4** to preview the model and **F5** to run the drawing code.
