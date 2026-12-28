[English](../en/publishing.md) | [简体中文](../zh-Hans/publishing.md) | [繁體中文](../zh-Hant/publishing.md) | [日本語](./publishing.md) | [Français](../fr/publishing.md) | [Русский](../ru/publishing.md)

# ThreeStudio · ビルドと配布

## 必要なツールを選ぶ

IDE には .NET 10 Desktop Runtime x64 が必要です。作成したアプリの実行環境は言語ごとに異なります。右上の「ツールを検出」で認識されたツールを確認し、選択した言語に必要なものを用意します。

| 言語と CLI の ID | 開発環境 | 配布先 |
| --- | --- | --- |
| C++20 `cpp`、C17 `c` | MSVC x64 と Windows SDK | ネイティブ EXE |
| Rust `rust` | `x86_64-pc-windows-msvc` 向けの `rustc`、MSVC リンカー、Windows SDK | ネイティブ EXE |
| MASM x64 `asm` | `ml64.exe`、`link.exe`、Windows SDK | ネイティブ EXE |
| C# `csharp`、VB.NET `vbnet` | .NET Framework 4.x の 64 ビット版 `csc` または `vbc` | .NET Framework 4.x と同梱の `ThreeUI.dll` |
| VB6 構文の一部 `vb6` | .NET Framework 4.x · `vbc` x64 | .NET Framework 4.x · `ThreeUI.dll` |
| Python `python` | 64 ビット版 Python 3。`python.exe` と `pythonw.exe` に PATH を通す | 64 ビット版 Python 3、PATH 上の `pythonw.exe`、配布ファイル一式 |
| Java `java` | 64 ビット版 JDK 22 以降。`javac.exe` に PATH を通す | 64 ビット版 Java 22 以降、PATH 上の `javaw.exe`、配布ファイル一式 |

F4 でプレビューできても F5 に失敗する場合は、「出力」の最初のコンパイルエラーを確認します。Rust で `link.exe` が見つからない場合は、MSVC デスクトップ開発ツールと Rust のターゲットを確認してください。PATH を変更したら IDE を再起動します。

## アプリを配布する

1. フォームのプロパティでアプリ名、タイトル、バージョンを確認します。アプリ名は EXE のファイル名とインストーラーのアプリ ID に使われます。更新版も同じアプリ名にすると既存のインストールを識別できます。
2. **F6** でビルドします。ZIP のみなら「配布 → ポータブル ZIP」を選び、ZIP とインストーラーの両方を作る場合は **F7** を押します。インストーラーには Inno Setup 7 を使います。自動検出に失敗したら「設定」で `ISCC.exe` の場所を指定します。
3. プロジェクトの `out/<アプリ名>-<バージョン>-<ID>/` を開きます。ビルドごとに別のフォルダーが作られます。空のフォルダーに ZIP を展開して起動し、別の PC でも必要なランタイムを確認しておきます。

`three.exe` のあるフォルダーで目的に合ったコマンドを実行します。パスは自分のプロジェクトに変更するか、[StudioDemo の例](./automation.md)を使います。ビルドやパッケージ作成のたびに再コンパイルされます。

```powershell
.\three.exe tools --json
.\three.exe build "$HOME\StudioDemo" --json
.\three.exe zip "$HOME\StudioDemo" --json
.\three.exe package "$HOME\StudioDemo" --json
```

JSON の `result.exe`、`result.zip`、`result.installer` に出力先が返ります。作成を要求しなかったファイルのパスは `null` です。

## ライセンス

ThreeStudio と ThreeUI には [MIT ライセンス](../../LICENSE)が適用されます。ライセンス文はネイティブ EXE または `ThreeUI.dll` の Windows リソース `RCDATA 502` に埋め込まれます。ZIP やインストーラーの配布時には `ThreeUI-LICENSE.txt` を残してください。自分のコードには別のライセンスを指定できます。依存ライブラリ、フォント、モデル素材の利用条件も確認してください。

## IDE 自体をソースからビルドする

.NET 10 SDK x64、Visual Studio の C++ デスクトップビルドツール、Windows SDK を用意し、リポジトリのルートで実行します。最初のコマンドは実行可能な `dist` を作成します。次のコマンドは全テストを実行して ZIP とインストーラーも生成するため、Inno Setup 7 と表のすべてのツールが必要です。

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -NoInstaller
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

`dist` には IDE、CLI、SDK、ドキュメント、サンプルが入ります。再ビルド時の上書きを避けるため、自分のプロジェクトは `dist` の外に保存してください。

---

[ガイド一覧](../README.md) · [最初のツールを作る](./README.md) · [CLI と AI による自動化](./automation.md) · **ビルドと配布** · [複数のフォーム](./forms.md) · [コントロールの配置](./layout.md)
