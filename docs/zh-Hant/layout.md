[English](../en/layout.md) | [简体中文](../zh-Hans/layout.md) | [繁體中文](./layout.md) | [日本語](../ja/layout.md) | [Français](../fr/layout.md) | [Русский](../ru/layout.md)

# ThreeStudio · 控制項配置

## 選取與移動

從表單空白處往任意方向拖曳，與選取框相交的控制項都會被選取。按住 Ctrl 或 Shift 再按一下可切換選取狀態，按住其中一個鍵再框選可加入更多控制項。Ctrl+A 全選目前表單。拖曳其中一個，整組會一起移動，碰到邊界就停下。方向鍵移動 1 像素，Shift 加方向鍵移動 8 像素。Esc 取消拖曳，Ctrl+Z 復原上一次編輯。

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

[文件索引](../README.md) · [第一個小工具](./README.md) · [命令列與 AI 自動化](./automation.md) · [編譯與發佈](./publishing.md) · [多表單](./forms.md) · **控制項配置**
