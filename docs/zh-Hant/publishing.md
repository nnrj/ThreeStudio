[English](../en/publishing.md) | [简体中文](../zh-Hans/publishing.md) | [繁體中文](./publishing.md) | [日本語](../ja/publishing.md) | [Français](../fr/publishing.md) | [Русский](../ru/publishing.md)

# ThreeStudio · 編譯與發佈

## 選擇工具鏈

IDE 需要 .NET 10 Desktop Runtime x64。產生的應用程式各有不同的執行需求。按一下右上角的**偵測工具鏈**，查看 ThreeStudio 找到的工具。只需準備所選語言需要的項目。

| 程式語言與命令列識別碼 | 開發電腦 | 使用者電腦 |
| --- | --- | --- |
| C++20 `cpp`、C17 `c` | MSVC x64 和 Windows SDK | 原生 EXE |
| Rust `rust` | 以 `x86_64-pc-windows-msvc` 為目標的 `rustc`、MSVC 連結器和 Windows SDK | 原生 EXE |
| MASM x64 `asm` | `ml64.exe`、`link.exe` 和 Windows SDK | 原生 EXE |
| C# `csharp`、VB.NET `vbnet` | .NET Framework 4.x 提供的 64 位元 `csc` 或 `vbc` | .NET Framework 4.x 和隨附的 `ThreeUI.dll` |
| VB6 常用語法子集 `vb6` | .NET Framework 4.x · `vbc` x64 | .NET Framework 4.x · `ThreeUI.dll` |
| Python `python` | 64 位元 Python 3，PATH 中有 `python.exe` 和 `pythonw.exe` | 64 位元 Python 3，PATH 中有 `pythonw.exe`，保留完整發佈檔案 |
| Java `java` | 64 位元 JDK 22+，PATH 中有 `javac.exe` | 64 位元 Java 22+，PATH 中有 `javaw.exe`，保留完整發佈檔案 |

若 F4 可以預覽但 F5 失敗，請先查看**輸出**中的第一個編譯錯誤。Rust 專案找不到 `link.exe` 時，請檢查 MSVC 桌面開發工具和 Rust 目標平台。修改 PATH 後請重新啟動 IDE。

## 發佈應用程式

1. 在表單屬性檢查程式名稱、標題和版本。程式名稱決定 EXE 檔名，安裝程式也會用它建立應用程式 ID。發佈更新時建議沿用原名。
2. 按 **F6** 編譯，或選擇**發佈 → 可攜 ZIP**。按 **F7** 同時產生 ZIP 和安裝程式。製作安裝程式需要 Inno Setup 7。若自動偵測失敗，請在**設定**指定 `ISCC.exe`。
3. 開啟專案下的 `out/<名稱>-<版本>-<編號>/`。每次編譯都會建立新資料夾。發佈前請將 ZIP 解壓縮到空白資料夾中試用，並在另一部電腦確認執行環境。

在 `three.exe` 所在資料夾選用下列命令。請將路徑換成自己的專案，或使用 [StudioDemo 範例](./automation.md)。每個編譯或封裝命令都會重新編譯。

```powershell
.\three.exe tools --json
.\three.exe build "$HOME\StudioDemo" --json
.\three.exe zip "$HOME\StudioDemo" --json
.\three.exe package "$HOME\StudioDemo" --json
```

JSON 結果中的 `result.exe`、`result.zip` 和 `result.installer` 分別指向執行檔、壓縮檔及安裝程式。未要求產生的檔案路徑為 `null`。

## 授權與散布

ThreeStudio 和 ThreeUI 採用 [MIT 授權條款](../../LICENSE)。原生 EXE 或 `ThreeUI.dll` 會將授權文字嵌入 Windows 資源 `RCDATA 502`。散布 ZIP 或安裝程式時請保留 `ThreeUI-LICENSE.txt`。你可以另外為自己的程式碼選擇授權條款。發佈前也要檢查第三方相依套件、字型和模型素材的授權。

## 從原始碼建置 IDE

在儲存庫根目錄使用 .NET 10 SDK x64、Visual Studio 桌面 C++ 建置工具和 Windows SDK。第一個命令產生可執行的 `dist` 資料夾。第二個命令也會執行完整測試並產生兩種發佈套件，需要 Inno Setup 7 及表中所有工具鏈。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoInstaller
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

`dist` 包含 IDE、命令列、SDK、文件和範例。請將自己的專案放在 `dist` 之外，避免重新建置時覆寫變更。

---

[文件索引](../README.md) · [第一個小工具](./README.md) · [命令列與 AI 自動化](./automation.md) · **編譯與發佈** · [多表單](./forms.md) · [控制項配置](./layout.md)
