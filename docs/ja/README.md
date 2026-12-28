[English](../en/README.md) | [简体中文](../zh-Hans/README.md) | [繁體中文](../zh-Hant/README.md) | [日本語](./README.md) | [Français](../fr/README.md) | [Русский](../ru/README.md)

# ThreeStudio · 最初のツールを作る

挨拶のサンプルを文字数カウンターに変更します。`A 你 🌐` と入力してボタンを押すと `3` と表示されます。フォームの設計とプレビューはコンパイラがなくても試せます。

## フォームを開く

1. Windows 10 または 11 の x64 環境に .NET 10 Desktop Runtime x64 をインストールします。配布時のフォルダー構成を保ったまま `ThreeStudio.exe` を起動します。既定の表示言語は Windows と同じです。変更するには「設定 → 表示言語」を開きます。
2. **Ctrl+N** を押し、アプリ名に `CountText` と入力します。**Rust** と「挨拶とボタンイベント」を選びます。**Ctrl+S** で新しいプロジェクトフォルダーを指定します。
3. ボタンを選択し、プロパティでテキストを「数える」に変更して「適用」を押します。入力欄、ボタン、結果ラベルの ID は `name`、`go`、`output` のままにします。コードは ID を使って各コントロールを参照するので、表示する文字列だけを翻訳できます。
4. **F4** でプレビューを開き、ウィンドウのサイズを変えて配置を確認します。プレビューではイベントコードは実行されません。閉じるとデザイナーに戻ります。

## クリックイベントの実装とデバッグ

実行前に [Rust のビルド環境](./publishing.md)を用意します。ボタンをダブルクリックし、`main.rs` の既存の `on_go` 関数を次のコードに置き換えます。`text` と `set_text` はテンプレートに含まれています。

```rust
fn on_go() {
    let input = text("name");
    let count = input.chars().filter(|c| !c.is_whitespace()).count();
    set_text("output", &count.to_string());
}
```

**F5** で実行し、`A 你 🌐` と入力して「数える」を押します。空白を除いた Unicode スカラー値の個数が表示されます。画面上の 1 文字が複数のスカラー値から成ることもあります。

アプリを閉じて **F9** を押し、同じ操作を繰り返します。出力パネルで `before` を確認し、**F10** でイベント処理を実行します。`after` の `controls.output.text` と比較してください。**F5** で続行、**Shift+F5** で停止します。ステップ実行ではイベント処理の前後に停止します。

## 複数行の入力を試す

[TextMeter](../../Examples/TextMeter/project.three) は入力のたびに集計を更新します。[Rust のソース](../../Examples/TextMeter/main.rs)と[テスト手順](../../Examples/TextMeter/steps.json)も参照してください。`three.exe` のあるフォルダーで PowerShell を開きます。`$HOME\TextMeter` にコピー済みなら 1 行目は省略します。

```powershell
Copy-Item -LiteralPath .\Examples\TextMeter -Destination "$HOME\TextMeter" -Recurse
.\three.exe test "$HOME\TextMeter" --steps "$HOME\TextMeter\steps.json" --json
```

テストでは 2 行の入力と集計結果を確認し、クリアボタンを押してすべての値がゼロに戻ることを検証します。成功すると `result.passed` が `true` になります。**Ctrl+O** でコピー先の `project.three` を開いて編集できます。

---

[ガイド一覧](../README.md) · **最初のツールを作る** · [CLI と AI による自動化](./automation.md) · [ビルドと配布](./publishing.md) · [複数のフォーム](./forms.md) · [コントロールの配置](./layout.md)

## サンプルを試す

右上の **サンプル** から例を選び、書き込み可能なフォルダーにコピーします。**Ctrl+F6** でビルドし、`steps.json` のテストを実行します。**Ctrl+J** で補完、**Ctrl+M** で折りたたみ、**Ctrl+F9** でイベントのブレークポイントを選択できます。

[CaseTools](../../Examples/CaseTools/main.bas) はクラシック VB のフォームイベントで英字の大小を変換します。[ShapeLab](../../Examples/ShapeLab/main.rs) はグラフと 3D モデルの例です。**F4** でモデルをプレビューし、**F5** で描画コードを実行します。
