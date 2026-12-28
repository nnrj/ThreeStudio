[English](../en/automation.md) | [简体中文](../zh-Hans/automation.md) | [繁體中文](./automation.md) | [日本語](../ja/automation.md) | [Français](../fr/automation.md) | [Русский](../ru/automation.md)

# ThreeStudio · 命令列與 AI 自動化

命令列會讀寫磁碟上的專案。交給外部工具編輯前，請先在 IDE 儲存變更。這裡另建一個 Rust 問候程式，與計數器教學互不影響。無需設定 AI 服務即可操作。

## 1. 建立範例並讀取版本識別碼

在 `three.exe` 所在資料夾開啟 PowerShell。下列命令會切換到使用者主目錄，後續步驟請沿用同一個工作階段。若已有 `StudioDemo`，請在所有範例中一致改用新名稱。

```powershell
$cli = (Resolve-Path .\three.exe).Path
& $cli discover --json
Set-Location $HOME
& $cli new .\StudioDemo --name StudioDemo --lang rust --sample
& $cli inspect .\StudioDemo --json
```

`discover` 會列出操作、參數及控制項。`inspect` 對應 `project.get`。回傳的 `result.project` 是表單定義，`result.code` 是事件原始碼，`result.revision` 是這次讀取的版本識別碼。

## 2. 儲存前預覽變更

將下列 JSON 以 UTF-8 儲存為 `$HOME\StudioDemo\edit.json`。專案的相對路徑以程序的工作目錄為準，此處為 `$HOME`。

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

`project.check` 在記憶體中驗證變更。比對 `result.candidate`、`result.code` 與原本的表單及程式碼。確認後將 `op` 改為 `project.apply`，在最外層加入 `baseRevision`，填入剛才讀取的版本識別碼，再執行相同命令。若有版本衝突，請重新讀取並檢查差異。`code.set` 會取代整份事件原始碼。

## 3. 測試實際程式

將下列請求儲存為 `$HOME\StudioDemo\test.json`。測試會編譯程式，在隱藏的原生視窗中輸入文字、按一下 `go` 並檢查結果。需要 [Rust 工具鏈](./publishing.md)。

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

成功時 `result.passed` 為 `true`。若要測試失敗情況，請把預期文字改為 `Hello, Ben`。錯誤訊息會指出 `output.text` 不符，程序會傳回非零結束代碼。

指令碼可以透過標準輸入向 `three json -` 傳送單一 UTF-8 請求。從標準輸出讀取 `ok` 和 `result` 或 `error`，記錄會寫入標準錯誤。使用 `test --steps` 時，檔案中只需放入[步驟陣列](../../Examples/TextMeter/steps.json)。

## 選用的 AI 助理

在**設定**中輸入完整的 Chat Completions 網址、模型名稱和儲存金鑰的環境變數名稱。使用 HTTPS，本機回送位址也可使用 HTTP。設定環境變數後請重新啟動 IDE。按下 **AI 助理 → 產生修改提案**時，會將提示詞、表單、原始碼、語言繫結及介面說明送至指定的服務。套用前請檢查回傳的操作，尤其是 `code.set`。編譯與測試都會在本機執行程式碼。

---

[文件索引](../README.md) · [第一個小工具](./README.md) · **命令列與 AI 自動化** · [編譯與發佈](./publishing.md) · [多表單](./forms.md) · [控制項配置](./layout.md)
