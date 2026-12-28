[English](../en/README.md) | [简体中文](../zh-Hans/README.md) | [繁體中文](./README.md) | [日本語](../ja/README.md) | [Français](../fr/README.md) | [Русский](../ru/README.md)

# ThreeStudio · 第一個小工具

把問候程式改成計數器。輸入 `A 你 🌐`，按下按鈕後應該顯示 `3`。還沒安裝編譯器也能先試用設計與預覽功能。

## 開啟表單

1. 在 Windows 10 或 11 x64 上安裝 .NET 10 Desktop Runtime x64。請保留 `ThreeStudio.exe` 旁的檔案和資料夾，再啟動 IDE。介面預設跟隨 Windows，可在**設定 → 介面語言**中切換。
2. 按 **Ctrl+N**，將程式名稱設為 `CountText`，選擇 **Rust** 和**問候程式 · 按鈕事件**。按 **Ctrl+S**，選取新的專案資料夾。
3. 選取按鈕，在**屬性**中把文字改成「統計」，按一下**套用**。保留輸入欄、按鈕和結果標籤的 ID `name`、`go` 和 `output`。程式碼透過 ID 尋找控制項，顯示文字可以另外翻譯。
4. 按 **F4**，調整原生視窗大小，檢查控制項是否完整顯示。預覽會略過事件程式碼。關閉預覽即可回到設計工具。

## 撰寫及偵錯按鈕事件

執行前先準備 [Rust 編譯工具](./publishing.md)。在設計工具中按兩下按鈕，以下列程式碼取代 `main.rs` 中原有的 `on_go` 函式。範本已提供 `text` 和 `set_text`。

```rust
fn on_go() {
    let input = text("name");
    let count = input.chars().filter(|c| !c.is_whitespace()).count();
    set_text("output", &count.to_string());
}
```

按 **F5**，輸入 `A 你 🌐`，按一下「統計」。此函式計算去除空白後的 Unicode 純量值數量。畫面上的一個字元可能由多個純量值組成。

關閉程式後按 **F9**，再次輸入並按一下「統計」。在輸出面板找到 `before` 快照，按 **F10** 執行處理函式，再比對 `after` 快照裡的 `controls.output.text`。按 **F5** 繼續，按 **Shift+F5** 停止。逐步偵錯會在處理事件前後暫停。

## 試試多行輸入

[TextMeter](../../Examples/TextMeter/project.three) 每次編輯都會更新統計。可查看 [Rust 原始碼](../../Examples/TextMeter/main.rs)及[測試步驟](../../Examples/TextMeter/steps.json)。在 `three.exe` 所在的資料夾開啟 PowerShell，執行下列命令。若 `$HOME\TextMeter` 已有專案副本，請略過複製命令。

```powershell
Copy-Item -LiteralPath .\Examples\TextMeter -Destination "$HOME\TextMeter" -Recurse
.\three.exe test "$HOME\TextMeter" --steps "$HOME\TextMeter\steps.json" --json
```

回傳的 `result.passed` 應為 `true`。測試會輸入兩行文字、檢查統計值、按下清除按鈕，並確認所有統計值都已歸零。按 **Ctrl+O** 開啟副本中的 `project.three` 即可繼續編輯。

---

[文件索引](../README.md) · **第一個小工具** · [命令列與 AI 自動化](./automation.md) · [編譯與發佈](./publishing.md) · [多表單](./forms.md) · [控制項配置](./layout.md)

## 開啟內建範例

按右上角的**範例**，選擇可寫入的資料夾建立工作副本。按 **Ctrl+F6** 編譯並執行專案中的 `steps.json`。在編輯器按 **Ctrl+J** 補全、**Ctrl+M** 摺疊、**Ctrl+F9** 選擇事件中斷點。

[CaseTools](../../Examples/CaseTools/main.bas) 使用傳統 VB 表單事件轉換大小寫。[ShapeLab](../../Examples/ShapeLab/main.rs) 展示三維模型與二維圖表。按 **F4** 預覽模型，按 **F5** 執行繪圖程式。
