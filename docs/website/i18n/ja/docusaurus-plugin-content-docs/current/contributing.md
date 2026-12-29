---
title: 開発に参加する
description: リポジトリの中身、テストの走らせ方、このドキュメントの直し方。
---

# 開発に参加する

続きを作ってくれる人を探しています。フォークを歓迎します。アイディアを 1 つだけ持っていって、別のものを作ってもかまいません。ライセンスは、すべて [MIT](https://github.com/not-elm/homunculus-prototype/blob/main/LICENSE) です。キャラクターの `Elmer.vrm` だけは、[CC BY 4.0](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/StreamingAssets/Characters/LICENSE.txt) です。

## リポジトリの中身 {#the-repository}

| パス | 中身 |
| --- | --- |
| `Assets/Scripts` | アプリ。[モジュール](./architecture/modules.md)ごとに 1 つのフォルダー。コードは `Src`、テストは `Tests` |
| `Assets/Mods/BuiltIn` | 組み込みの拡張 |
| `Assets/Scenes/SampleScene.unity` | ただ 1 つのシーン |
| `Assets/StreamingAssets/Characters` | キャラクターの Elmer |
| `Packages/com.notelm.homunculus.sdk` | [拡張](./extending/mods.md)のための SDK |
| `openspec/specs` | アプリがしなければならないこと。機能ごとに 1 つ、28 の仕様 |
| `openspec/changes/archive` | そうなった経緯。変更ごとに、提案、理由と測定の入った設計、タスク |
| `PRODUCT.md`、`DESIGN.md` | どんな製品を目指していたかと、UI の見た目の決まり |
| `.claude/rules` | コードを書くときに守っていた決まり |
| `docs/website` | このドキュメント |

画像、音声、DLL、フォントと、ほとんどの形式の 3D モデルは、Git LFS に入れる設定です（`.gitattributes`）。今は 1 つも入っていないので、足すときまで Git LFS は要りません。VRM は、クローンしただけでキャラクターが揃うように、わざと外しています。

:::tip 設計のメモから読んでください
なぜこうなっているのか分からないときは、それを作った変更の `design.md` を見てください。試したこと、測ったこと、選ばなかったことが書いてあります。自律について知りたいなら、`add-memory-retrieval`、`add-reflection`、`add-goal-revision`、`add-reaction`、`replace-think-action` が役に立ちます。
:::

## テスト {#tests}

Unity の **Window → General → Test Runner** で走らせます。どのテストも、本物の AI には頼みません。

- **EditMode**: 約 1,700 件、6 分ほど。
- **PlayMode**: 約 230 件。先に組み込みの拡張をビルドしてください。画面に出ている Game ビューが要るテストが少しあり、`-batchmode` では失敗します。
- 埋め込みのモデルを[用意](./getting-started.md#2-prepare-what-is-not-in-git)していないと、モデルのテストは飛ばされます。

EditMode のテストは、コマンドラインからも走らせられます。先に、エディターでプロジェクトを閉じてください。

```bash
"C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log
```

コンパイルのまま止まることがあります。パッケージがプロジェクトの設定に足した定義 `SENTIS_ANALYTICS_ENABLED` を、`-batchmode` が取り除くためです。そのときは、プロジェクトの写しでこの定義を外し、そこで走らせてください。

テストを走らせると、`ProjectSettings` や `Assets/Settings` のファイルが書き換わることがあります。前後で `git status` を比べてください。

キャラクターの出来のよさは、テストでは分かりません。設計のメモには、うまくいった確かめ方が残っています。いくつかの場面を用意し、本物のプロンプトを送り、答えを読む、というものです。

## このドキュメントを直す {#editing-these-docs}

サイトは [Docusaurus](https://docusaurus.io/) で作っています。Node.js 20 以降が要ります。

```bash
cd docs/website
npm ci
npm start              # 英語版
npm run start:ja       # 日本語版
```

| | |
| --- | --- |
| 英語のページ | `docs/website/docs` |
| 日本語のページ | `docs/website/i18n/ja/docusaurus-plugin-content-docs/current` |

2 つの言語には、同じ名前のファイルが同じように並んでいます。ページを直すときは、両方を直してください。片方の言語しか書けないときは、プルリクエストにそう書いてください。

送る前に、次を実行してください。

```bash
npm run check          # 2 つの言語のページがそろっているか、リポジトリへのリンク先があるか
npm run build          # 両方の言語をビルドする。リンク切れがあると失敗する
```

変更が `main` に入ると、GitHub Actions のワークフローがサイトを公開します。

## 質問 {#questions}

Discord の **@not_not_elm** に聞いてください。どのくらい答えられるかは、[README](https://github.com/not-elm/homunculus-prototype/blob/main/README.ja.md) に書いてあります。
