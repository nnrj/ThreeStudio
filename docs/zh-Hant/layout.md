[English](../en/layout.md) | [简体中文](../zh-Hans/layout.md) | [繁體中文](./layout.md) | [日本語](../ja/layout.md) | [Français](../fr/layout.md) | [Русский](../ru/layout.md)

# ThreeStudio · 控制項配置

## 選取與移動

從表單空白處往任意方向拖曳，與選取框相交的控制項都會被選取。按住 Ctrl 或 Shift 再按一下可切換選取狀態，按住其中一個鍵再框選可加入更多控制項。Ctrl+A 全選同一容器、同一頁的同層控制項。拖曳其中一個，整組會一起移動，碰到邊界就停下。方向鍵移動 1 像素，Shift 加方向鍵移動 8 像素。Esc 取消拖曳，Ctrl+Z 復原上一次編輯。

移動控制項或拖曳右下角調整大小時，紫色虛線表示已對齊。多選時以整組外框對齊。智慧對齊優先於 8 像素格線，兩者可以個別關閉。按住 Alt 可暫時略過兩者。

## 排列一列按鈕

1. 先選擇位置正確的按鈕，再選其餘按鈕。實線框標出參考控制項，可在**屬性**面板切換。
2. 按**頂端對齊**，視需要統一寬度、高度或兩者。選取至少三個控制項後即可使用水平等距分佈。兩端的按鈕維持原位，間距以相鄰邊緣計算。若空間不足，先將兩端拉開。
3. 在表單內將整組置中，群組內的相對位置會保持不變。

透過快顯功能表或 Ctrl+C / X / V 在同一專案的表單之間複製、剪下與貼上。設計工具使用獨立剪貼簿，保留 Windows 剪貼簿中的文字。Ctrl+D 直接建立副本。副本使用新 ID 並沿用原事件處理函式。剪下後貼上會盡可能保留原 ID。指向自身等無效表單連結會自動清除。刪除控制項會保留原始碼，請一併檢查程式引用的 ID。

## 視窗縮放錨定

開啟 [LineTidy](../../Examples/LineTidy/project.three)，切換至 `Options`，按 F4，放大視窗並觀察右下角的按鈕。選取一或多個控制項，在**視窗縮放錨定**中分別設定兩個方向，再按**套用**。多選時可只變更一個方向。

- `anchorX` 可用 `left`、`center`、`right`、`stretch`。`anchorY` 可用 `top`、`center`、`bottom`、`stretch`。
- 靠邊會保持與該邊的距離，置中會保持與表單中心的原始偏移量，伸縮會保留兩端邊距。如需精確置中，請先將按鈕移到表單正中央。
- 舊專案的 `stretchX` 和 `stretchY` 仍然有效。錨定會套用於設計工具中變更表單大小、原生預覽和編譯後的應用程式。

## 在 PowerShell 中重現配置

在 `three.exe` 所在目錄開啟 PowerShell。請使用尚不存在的 `LayoutDemo` 資料夾。預覽不需要 Rust。拉高視窗，檢查三個按鈕的下邊距。

```powershell
$p = Join-Path $HOME "LayoutDemo"
.\three.exe new $p --name LayoutDemo --lang rust
.\three.exe add $p --kind Button --id save  --text Save  --x 24  --y 316
.\three.exe add $p --kind Button --id clear --text Clear --x 175 --y 310
.\three.exe add $p --kind Button --id more  --text More  --x 448 --y 316
.\three.exe arrange $p --ids "save,clear,more" --action top
.\three.exe arrange $p --ids "save,clear,more" --action spaceX
.\three.exe anchor $p --ids "save,clear,more" --anchorY bottom
.\three.exe preview $p
```

關閉預覽後，三個按鈕的 X 座標為 24、236、448，Y 座標都是 316。將下列陣列放到 [`project.check` 的 `args.commands`](./automation.md)，專案路徑設為新建的資料夾。這會預演將整組上移 8 像素，並設定中間和右側按鈕的水平錨定。

```json
[
  {"op":"layout.move","args":{"ids":["save","clear","more"],"dy":-8}},
  {"op":"layout.anchor","args":{"ids":["clear"],"anchorX":"center"}},
  {"op":"layout.anchor","args":{"ids":["more"],"anchorX":"right"}}
]
```

`layout.arrange`、`layout.move`、`layout.copy`、`layout.anchor` 與 `layout.remove` 接受同一表單的 `ids` 陣列。第一個 ID 是對齊和統一尺寸的參考。`move --form` 將控制項移到另一個現有表單並保留 ID，`copy --form` 建立副本。同時指定 `--x` 和 `--y` 可設定整組的左上角。執行 `.\three.exe discover --json` 查看所有參數和動作。

## 容器、索引標籤與列

開啟 [ListMaker](../../Examples/ListMaker/project.three)，選取 `tabs`。按一下分頁標題即可切換編輯中的頁面，**啟動分頁**設定維持不變。在專案樹狀檢視中選取子控制項，也會切換至對應分頁。將工具箱中的控制項拖入容器，或先選取容器再按一下工具箱。您也可以透過屬性變更現有控制項的**所屬容器**與**所屬分頁**。

`Panel`、`GroupBox` 與 `TabControl` 支援巢狀配置。`parent` 指定同一表單中的容器 ID。座標相對於容器內容區的左上角。面板各邊保留 2 像素，群組方塊各邊 8 像素、上方 24 像素，索引標籤各邊 6 像素、上方 32 像素。啟動分頁 `value` 及直接子控制項的 `page` 從 0 開始。錨定以父容器為準。複製、移動或刪除容器時，所有分頁及子控制項都會一併處理。`move --parent "@form"` 可把控制項移回表單。

每個表單可各有一個 `MenuBar`、`ToolBar` 和 `StatusBar`，自動停駐在設計區外。屬性中每行輸入一項。功能表支援一層下拉命令，例如 `檔案>開啟`。功能表分隔線使用 `檔案>-`，工具列分隔線使用 `-`。命令列和 JSON 以 `|` 分隔各項。功能表列與工具列各有一個按一下事件。用 `value` 讀取從 0 開始的索引，分隔線也算一項。用 `text` 讀取標題，透過文字設定函式更新狀態列。程式切換分頁時會保留輸入內容，且不觸發選取事件。

在 `three.exe` 所在目錄開啟 PowerShell，使用新的 `TabsDemo` 目錄。預覽可切換分頁，不執行事件程式碼。[ListMaker 測試步驟](../../Examples/ListMaker/steps.json)示範如何用 `setValue` 切換分頁、以 `click` 和 `index` 執行命令，以及用 `expect` 檢查 `visible`。

```powershell
$p = Join-Path $HOME "TabsDemo"
.\three.exe new $p --name TabsDemo --lang rust
.\three.exe add $p --kind TabControl --id tabs --text "Input|Result" --width 540 --height 340
.\three.exe add $p --kind TextArea --id input --parent tabs --page 0 --text Hello
.\three.exe add $p --kind Label --id output --parent tabs --page 1 --text Result
.\three.exe add $p --kind MenuBar --id menu --text "File>Open|File>-|File>Save"
.\three.exe add $p --kind ToolBar --id tools --text "Open|-|Save"
.\three.exe add $p --kind StatusBar --id status --text Ready
.\three.exe preview $p
```

[文件索引](../README.md) · [第一個小工具](./README.md) · [命令列與 AI 自動化](./automation.md) · [編譯與發佈](./publishing.md) · [多表單](./forms.md) · **控制項配置**
