[English](../en/automation.md) | [简体中文](../zh-Hans/automation.md) | [繁體中文](../zh-Hant/automation.md) | [日本語](./automation.md) | [Français](../fr/automation.md) | [Русский](../ru/automation.md)

# ThreeStudio · CLI と AI による自動化

CLI は保存済みのプロジェクトを操作します。外部ツールで編集する前に IDE で変更を保存してください。ここではカウンターの例とは別に Rust の挨拶アプリを作ります。AI サービスの設定は不要です。

## 1. サンプルを作成してリビジョンを取得する

`three.exe` のあるフォルダーで PowerShell を開きます。コマンドはホームディレクトリに移動します。以降も同じセッションを使います。`StudioDemo` が既にある場合は、すべての例で別の名前に置き換えてください。

```powershell
$cli = (Resolve-Path .\three.exe).Path
& $cli discover --json
Set-Location $HOME
& $cli new .\StudioDemo --name StudioDemo --lang rust --sample
& $cli inspect .\StudioDemo --json
```

`discover` は操作、引数、コントロールの一覧を返します。`inspect` は `project.get` に対応します。応答の `result.project` にフォーム定義、`result.code` にイベントのソース、`result.revision` にリビジョンが入ります。

## 2. 保存前に変更を確認する

次の JSON を UTF-8 で `$HOME\StudioDemo\edit.json` に保存します。プロジェクトの相対パスはプロセスの作業ディレクトリを基準に解決されます。この例では `$HOME` です。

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

`project.check` はメモリ上で変更を検証します。`result.candidate` と `result.code` を元の内容と比較します。保存するには `op` を `project.apply` に変更し、先ほど取得したリビジョンを最上位の `baseRevision` に指定して、同じコマンドを実行します。競合した場合は再度読み込んで差分を確認します。`code.set` はイベントのソース全体を置き換えます。

## 3. 実際のアプリをテストする

次のリクエストを `$HOME\StudioDemo\test.json` に保存します。テストではアプリをビルドし、非表示のネイティブウィンドウで文字を入力して `go` をクリックし、結果を検証します。[Rust のビルド環境](./publishing.md)が必要です。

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

成功すると `result.passed` が `true` になります。失敗時の動作を試すには、期待値を `Hello, Ben` に変更します。エラーに `output.text` の不一致が表示され、終了コードはゼロ以外になります。

スクリプトでは `three json -` の標準入力に UTF-8 のリクエストを 1 件送ります。標準出力には `ok` と `result` または `error` が返り、ログは標準エラー出力に書き込まれます。`test --steps` に指定するファイルには[手順の配列](../../Examples/TextMeter/steps.json)だけを保存します。

## AI アシスタントを使う場合

「設定」で Chat Completions の完全な URL、モデル名、キーを格納する環境変数の名前を指定します。HTTPS を使用してください。ループバックアドレスでは HTTP も使えます。環境変数を設定したら IDE を再起動します。「AI アシスタント → 変更案を生成」を押すと、指示、フォーム、ソース、言語バインディング、API の説明が指定先に送信されます。適用前に特に `code.set` の内容を確認してください。ビルドとテストではローカルでコードが実行されます。

---

[ガイド一覧](../README.md) · [最初のツールを作る](./README.md) · **CLI と AI による自動化** · [ビルドと配布](./publishing.md) · [複数のフォーム](./forms.md) · [コントロールの配置](./layout.md)
