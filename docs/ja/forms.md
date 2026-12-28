[English](../en/forms.md) | [简体中文](../zh-Hans/forms.md) | [繁體中文](../zh-Hant/forms.md) | [日本語](./forms.md) | [Français](../fr/forms.md) | [Русский](../ru/forms.md)

# ThreeStudio · 2 つのフォームでツールを作る

## テンプレートを試す

1. **Ctrl+N** を押し、**Rust** と **2 つのフォーム · 挨拶と結果** を選択して、新しいフォルダーに保存します。デザイナー上部のタブで `MainForm` と `ResultForm` を切り替えます。
2. `MainForm` を選択して **F4** を押し、**Say hello** をクリックします。プレビューではボタンによる画面の切り替えを確認できます。イベントコードは実行されないため、結果には初期値が表示されます。プレビューのメインウィンドウを閉じます。
3. [Rust のビルド環境](./publishing.md)を用意して **F5** を押します。`Ada` と入力し、**Say hello** をクリックします。`on_go` が `output` に `Hello, Ada` を書き込んでから結果画面が開きます。**Back** で結果画面を隠し、メインウィンドウを閉じて終了します。
4. **F9** でデバッグを開始します。アプリでボタンをクリックし、**F10** を押します。右側のパネルで各フォームの表示状態と `output` の変更前後の値を確認できます。**F5** で続行し、**Shift+F5** で停止します。

## 設定画面を追加する

**Ctrl+Shift+N** でフォームを追加し、ID を `Options` に変更して適用します。`MainForm` にボタンを追加し、**クリック後** を `Options` に設定します。`Options` にもボタンを追加し、**このフォームを隠す**（`@hide`）を選択します。実行時にサブウィンドウの閉じるボタンを押しても、ウィンドウは非表示になり、入力した値はアプリの終了まで保持されます。

すべてのフォームが 1 つのイベントファイルを共有します。コントロールの ID はプロジェクト全体で一意です。非表示のフォームにある設定も ID で読み取れます。[LineTidy](../../Examples/LineTidy/project.three) の [Rust コード](../../Examples/LineTidy/main.rs)と[テスト手順](../../Examples/LineTidy/steps.json)を参照してください。次の関数にはフォーム ID を渡します。

| 言語 | 表示 | 非表示 | 表示状態の取得 |
| --- | --- | --- | --- |
| C / C++ / MASM x64 | `ui_show_form` | `ui_hide_form` | `ui_form_visible` |
| Rust / Python | `show_form` | `hide_form` | `form_visible` |
| C# / VB.NET | `ShowForm` | `HideForm` | `FormVisible` |
| Java | `showForm` | `hideForm` | `formVisible` |

[JSON インターフェイス](./automation.md)で `form.add`、`form.set`、`form.remove` を使えます。`component.add` の `form` で配置先を指定し、ボタンの `targetForm` で開くフォームを指定します。フォーム名を変更するとボタンのリンクも更新されます。削除すると、そのフォームのコントロールと関連するリンクが削除されます。ソースコードは保持されるので、参照先の ID を確認してください。

## 画面の切り替えを自動テストする

`three.exe` があるディレクトリで PowerShell を開き、未使用のフォルダーにプロジェクトを作成します。

```powershell
.\three.exe new "$HOME\HelloForms" --name HelloForms --lang rust --template forms
```

次の配列を UTF-8 で `$HOME\HelloForms\steps.json` に保存します。最後の 2 ステップで **Back** を押すと結果画面が非表示になることを確認します。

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

テストを実行します。成功すると `result.passed` が `true` になります。

```powershell
.\three.exe test "$HOME\HelloForms" --steps "$HOME\HelloForms\steps.json" --json
```

---

[ガイド一覧](../README.md) · [最初のツールを作る](./README.md) · [CLI と AI による自動化](./automation.md) · [ビルドと配布](./publishing.md) · **複数のフォーム**
