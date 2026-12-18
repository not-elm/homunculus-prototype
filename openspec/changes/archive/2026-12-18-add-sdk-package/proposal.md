# Proposal

## Why

拡張（MOD）の作者は、自分の Unity プロジェクトで、アプリと同じ約束のアセンブリを参照してコードを書く。今、その約束は `Assets/Scripts/` にあり、ほかのプロジェクトに入れられない。これから作る行動や会話の約束も拡張に見せるので、数が増える前に、配れる置き場所を作る。

## What Changes

- 拡張の作者に配る SDK のパッケージ `com.notelm.homunculus.sdk` を、`Packages/` に作る。版は 0.1.0 にする。
- ペルソナと計画の約束（`Hmcs.Memory`）と、AI への頼み方の約束（`Hmcs.Llm`）を、パッケージに移す。アセンブリの名前、名前空間、型、振る舞いは変えない。
- パッケージに、UniTask への依存を宣言する。UniTask を入れていないプロジェクトでは、足りないパッケージの名前と版が分かるエラーになる。
- 以前の決定を 1 つ改める。`decouple-persona-storage` の設計は、ほかのプロジェクトで使う予定がないとして、`Packages/` に分ける案を採らなかった。拡張の作者のプロジェクトで使うことが決まったので、分ける。

この変更に含めないもの:

- 行動、AI の道具、UI を拡張から足すための定義。ハーネスの部品を作る変更で、このパッケージの中に作る。
- 拡張をビルドするエディター拡張と、アプリが拡張を読み込む処理、マニフェスト（`mod.json`）。
- 計画を作る処理（`Hmcs.Planning`）を拡張に見せること。
- 拡張が、保存先や AI の接続先を差し替えること。拡張は、約束を呼ぶだけにする。
- 互換性の約束。版が 0.x の間は、約束の形を変えることがある。
- SDK の配り方（Git のタグ、導入の手引き）。

## Capabilities

### New Capabilities

- `mod-sdk`: 拡張の作者が自分のプロジェクトに入れる SDK。拡張に見せる約束の範囲と、SDK だけで拡張のコードを書けることを決める。

### Modified Capabilities

なし。`persona-storage`、`daily-planning`、`language-model` の振る舞いは変わらない。

## Impact

- フォルダー: `Assets/Scripts/Memory/Src/` を `Packages/com.notelm.homunculus.sdk/Runtime/Memory/` に、`Assets/Scripts/Llm/Src/` を `Packages/com.notelm.homunculus.sdk/Runtime/Llm/` に移す。`.meta` ごと移し、GUID を変えない。
- アセンブリ: `Hmcs.Memory` と `Hmcs.Llm` の名前と参照は変えない。これらを名前で参照している `Hmcs.Memory.Sqlite`、`Hmcs.Llm.OpenAI`、`Hmcs.Planning`、テストの asmdef は、書き換えなくてよい。
- 使う側: 実装（`Assets/Scripts/Memory/Sqlite/`、`Assets/Scripts/Llm/OpenAI/`）、計画（`Assets/Scripts/Planning/`）、テストは、置き場所もコードも変えない。
- 公開の範囲: パッケージに入れた公開の型は、拡張のコードから使える。コードを含む拡張は、利用者の AI を呼ぶことと、ペルソナと計画を読み書きすることができるようになる。
- 依存: 新しく入れるパッケージはない。`Packages/manifest.json` も変えない。`Packages/` の下のフォルダーは、Unity が自動でパッケージとして読む。
- IDE の設定: `homunculus.sln.DotSettings` に、パッケージのフォルダーを名前空間に数えない設定を足す。Rider が、移したファイルの名前空間を誤りと見なさないようにするためである。
- 開発の決まり: `Assets/Scripts/.editorconfig` は `Packages/` に効かないので、パッケージにも置く。`.claude/rules/csharp.md` の `.editorconfig` の節を、2 か所にあることに合わせて直す。
