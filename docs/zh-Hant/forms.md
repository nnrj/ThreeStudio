[English](../en/forms.md) | [简体中文](../zh-Hans/forms.md) | [繁體中文](./forms.md) | [日本語](../ja/forms.md) | [Français](../fr/forms.md) | [Русский](../ru/forms.md)

# ThreeStudio · 用兩個表單建立小工具

## 試用雙表單範本

1. 按 **Ctrl+N**，選擇 **Rust** 和 **雙表單 · 問候與結果**，儲存至新資料夾。使用設計工具上方的分頁在 `MainForm` 和 `ResultForm` 之間切換。
2. 選取 `MainForm`，按 **F4**，按一下 **Say hello**。結果視窗會開啟，內容仍是預留文字。預覽會依照按鈕設定切換視窗，並略過事件程式碼。關閉預覽的主視窗。
3. 安裝 [Rust 工具鏈](./publishing.md)後按 **F5**。輸入 `Ada`，按一下 **Say hello**。`on_go` 會先將 `Hello, Ada` 寫入 `output`，接著顯示結果視窗。按 **Back** 可隱藏視窗。關閉主視窗就會結束程式。
4. 按 **F9** 啟動偵錯，在應用程式中按一下按鈕，再按 **F10**。右側的事件監看會列出各表單的顯示狀態，並標出 `output` 的新舊值。按 **F5** 繼續，按 **Shift+F5** 停止偵錯。

## 新增選項視窗

按 **Ctrl+Shift+N** 新增表單，將表單 ID 改為 `Options` 並套用。回到 `MainForm` 新增按鈕，將 **按一下後** 設為 `Options`。在 `Options` 新增另一個按鈕，選取 **隱藏目前表單**（`@hide`）。執行時，按一下次要視窗標題列的關閉按鈕也會隱藏視窗。再次開啟仍會保留輸入的值，直到結束程式。

所有表單共用一份事件程式碼，控制項 ID 在整個專案中必須唯一。選項表單隱藏時，主表單仍可透過 ID 讀取選項。請參考 [LineTidy 專案](../../Examples/LineTidy/project.three)、[Rust 程式碼](../../Examples/LineTidy/main.rs)和[測試步驟](../../Examples/LineTidy/steps.json)。下列函式都接收一個表單 ID。

| 語言 | 顯示 | 隱藏 | 查詢是否顯示 |
| --- | --- | --- | --- |
| C / C++ / MASM x64 | `ui_show_form` | `ui_hide_form` | `ui_form_visible` |
| Rust / Python | `show_form` | `hide_form` | `form_visible` |
| C# / VB.NET | `ShowForm` | `HideForm` | `FormVisible` |
| Java | `showForm` | `hideForm` | `formVisible` |

[JSON 介面](./automation.md)提供 `form.add`、`form.set` 和 `form.remove`。使用 `component.add` 的 `form` 參數指定所屬表單，按鈕的 `targetForm` 指定目標表單。重新命名表單會更新按鈕連結。刪除表單會移除其中的控制項並清除相關連結。這兩項操作都會保留原始碼，請自行核對程式碼引用的 ID。

## 自動測試視窗切換

在 `three.exe` 所在的目錄使用 PowerShell 建立專案。請選擇尚未使用的資料夾。

```powershell
.\three.exe new "$HOME\HelloForms" --name HelloForms --lang rust --template forms
```

將以下陣列以 UTF-8 儲存為 `$HOME\HelloForms\steps.json`。最後兩個步驟會檢查 **Back** 按鈕能否隱藏結果視窗。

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

執行測試，成功時 `result.passed` 會是 `true`。

```powershell
.\three.exe test "$HOME\HelloForms" --steps "$HOME\HelloForms\steps.json" --json
```

---

[文件索引](../README.md) · [第一個小工具](./README.md) · [命令列與 AI 自動化](./automation.md) · [編譯與發佈](./publishing.md) · **多表單**
