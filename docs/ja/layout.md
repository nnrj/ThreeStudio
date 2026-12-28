[English](../en/layout.md) | [简体中文](../zh-Hans/layout.md) | [繁體中文](../zh-Hant/layout.md) | [日本語](./layout.md) | [Français](../fr/layout.md) | [Русский](../ru/layout.md)

# ThreeStudio · コントロールの配置

## 選択と移動

フォームの空白部分から任意の方向にドラッグすると、枠に触れたコントロールが選択されます。Ctrl または Shift を押しながらクリックすると選択状態が切り替わります。同じキーを押しながら枠で囲むと選択に追加できます。Ctrl+A で現在のフォーム全体を選択します。選択したコントロールをドラッグすると、全体がフォームの端まで一緒に移動します。矢印キーで 1 ピクセル、Shift と矢印キーで 8 ピクセル移動します。Esc でドラッグを中止し、Ctrl+Z で直前の編集を元に戻せます。

移動中や右下のハンドルでサイズを変えるときに紫の破線が表示されると、位置が揃っています。複数選択では全体の外枠が基準です。ガイドは 8 ピクセルのグリッドより優先されます。個別にオフにするか、Alt を押して一時的に両方を無効にできます。

## ボタンを横一列に並べる

1. 正しい高さのボタンを最初に選択し、ほかのボタンを追加します。実線の枠が基準です。**プロパティ**で基準コントロールを変更できます。
2. **上揃え**を選び、必要に応じて幅や高さを揃えます。3 個以上を選択すると水平方向に等間隔で配置できます。両端はそのままで、幅が違っても隣り合う辺の間隔が揃います。余白が足りない場合は両端を広げてください。
3. フォーム内で中央に配置すると、全体が相対位置を保って移動します。

同じプロジェクトのフォーム間では、右クリックメニューや Ctrl+C / X / V でコピー、切り取り、貼り付けができます。デザイナー専用のクリップボードを使うので、Windows のクリップボードにあるテキストは残ります。Ctrl+D で複製します。コピーには新しい ID が付き、イベントハンドラーは共通です。切り取った場合は、使用可能なら元の ID が維持されます。自分自身を開くなど無効なリンクは解除されます。削除してもソースは残るため、ID の参照を確認してください。

## ウィンドウのサイズ変更

[LineTidy](../../Examples/LineTidy/project.three) の `Options` を開き、F4 でプレビューします。ウィンドウを広げて右下のボタンを確認してください。コントロールを選び、**サイズ変更時の配置**で各方向を指定して**適用**を押します。複数選択でも片方の軸だけ変更できます。

- `anchorX` は `left`、`center`、`right`、`stretch`、`anchorY` は `top`、`center`、`bottom`、`stretch` に対応します。
- 端に固定すると余白が保たれます。中央はフォームの中心からのずれを保ち、伸縮は両端の余白を保ちます。正確に中央へ置くには、先にフォーム内で中央に配置してください。
- 従来の `stretchX` と `stretchY` も使用できます。設定はデザイナーでフォームの寸法を変更したとき、ネイティブプレビュー、ビルドしたアプリに反映されます。

## PowerShell で再現する

`three.exe` のあるフォルダーで PowerShell を開きます。`LayoutDemo` には未使用のフォルダーを指定してください。プレビューに Rust は不要です。ウィンドウを縦に広げて下の余白を確認してください。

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

プレビューを閉じると、ボタンの X 座標は 24、236、448、Y 座標はすべて 316 です。次の配列を [`project.check` の `args.commands`](./automation.md) に指定し、作成したプロジェクトのパスを使います。全体を上へ 8 ピクセル移動し、中央と右のボタンの水平方向の配置を変更した結果を保存前に確認できます。

```json
[
  {"op":"layout.move","args":{"ids":["save","clear","more"],"dy":-8}},
  {"op":"layout.anchor","args":{"ids":["clear"],"anchorX":"center"}},
  {"op":"layout.anchor","args":{"ids":["more"],"anchorX":"right"}}
]
```

`layout.arrange`、`layout.move`、`layout.copy`、`layout.anchor`、`layout.remove` には同一フォームの `ids` 配列を渡します。最初の ID が整列とサイズの基準です。`move --form` で ID を保って別の既存フォームに移動し、`copy --form` で複製できます。`--x` と `--y` を一緒に指定すると全体の左上の位置を決められます。`.\three.exe discover --json` ですべての引数と操作を確認できます。

[ガイド一覧](../README.md) · [最初のツールを作る](./README.md) · [CLI と AI による自動化](./automation.md) · [ビルドと配布](./publishing.md) · [複数のフォーム](./forms.md) · **コントロールの配置**
