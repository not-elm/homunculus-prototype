---
title: AI との接続
description: AI に何を頼むか、ChatGPT でのサインイン、埋め込み、モデルの取り替え方。
---

# AI との接続

アプリが AI に求めるものは 2 つです。言語モデルと、埋め込みです。どちらも、SDK のインターフェースの後ろにあります。

| インターフェース | メンバー | 今の実装 |
| --- | --- | --- |
| [`ILanguageModel`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/ILanguageModel.cs) | `GenerateJsonAsync`: JSON Schema に沿った答え<br/>`StreamTextAsync`: 届いた分から渡す文章 | `Hmcs.Llm.OpenAI`。モデルは `gpt-6.2-sol` |
| [`IEmbeddingModel`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/IEmbeddingModel.cs) | `EmbedAsync`: 文を数の並びにする | `Hmcs.Llm.Ruri`。PC の中で動く |

## AI に頼むこと {#what-the-ai-is-asked-for}

頼みは 13 種類あります。返事のほかは、すべて決まった形の JSON で答えさせ、使う前にアプリが確かめます。

| 頼み | いつ | プロンプト |
| --- | --- | --- |
| 目標を書き換える | 新しい日の計画の前 | `GoalRevisionPrompt` |
| 1 日の計画を立てる | 1 日に 1 回 | `DailyPlanPrompt` |
| 予定を行動に分ける | 予定の時刻になったとき。起動し直したとき、計画を作り直したときも | `DecompositionPrompt` |
| 計画を作り直す | 利用者が頼んだとき、約束をしたとき、反応したとき | `ReplanPrompt` |
| 考える | 行動が頼んだとき。5 分以上空ける | `ThinkingPrompt` |
| 重要度を付ける | 記憶 1 件ごと | `ImportancePrompt` |
| 内省の問いを立てる | 重要度の合計が 40 になったとき | `ReflectionQuestionPrompt` |
| 問いに答える | 1 回の内省で 3 回まで | `ReflectionInsightPrompt` |
| 反応するか決める | 行動や考えのあと（多くても 1 時間に 1 回）と、内省のあと | `ReactionPrompt` |
| 返事をする | 利用者の発言ごと。文章で、届いた分から出す | `ConversationPrompt` |
| 返事のあとの判断 | 返事ごと | `ReplyJudgePrompt` |
| 会話をまとめる | 会話が終わったとき | `ConversationSummaryPrompt` |
| 関係をまとめる | 会話が記憶になったとき | `RelationshipPrompt` |

プロンプトは、それを使うモジュールの中に、文字列の定数で書いてあります。言語は日本語です。

答えは、どれもコードで検査します。読めない時刻の予定、存在しない行動、渡していない記憶を根拠にした気づきなど、使えないものは捨てて、残りで続けます。

表は、今のコードのものです。[目指す形](../status.md#docs-and-code)にするには、1 時間ごとの計画、スクリーンショットを読むこと、勉強のための頼みが加わります。今の頼み（[`LanguageModelRequest`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/LanguageModelRequest.cs)）には文しか入らないので、スクリーンショットを読むには、画像も渡せるようにする必要があります。

### 大きさと速さ {#size-and-speed}

`gpt-6.2-sol` で、それぞれ 1〜3 回（考えるのは 8 回）測った値です。

| 頼み | 入力トークン | 出力トークン | 時間 |
| --- | --- | --- | --- |
| 1 日の計画 | 609〜872 | 187〜474 | 2.6〜6.4 秒 |
| 予定を分ける（20 分〜5 時間） | 880〜891 | 68〜553 | 1.5〜8.1 秒 |
| 返事（記憶なし） | 348〜547 | 29〜93 | 最初の言葉まで 1〜3 秒 |
| 考える（記憶は 4 件まで） | 504〜871 | 82〜108 | – |

1 日に何回頼むことになるかは、[課題](../open-problems.md#cost)にまとめています。

## ChatGPT でのサインイン {#signing-in-with-chatgpt}

API キーの代わりに、利用者の ChatGPT のプランの契約枠を使います。[OpenAI のオープンソースアプリ向けの手引き](https://developers.openai.com/siwc/token-sharing-open-source)に沿っています。リポジトリには、キーも秘密の値も入っていません。

- ブラウザーで OpenAI のページを開きます。結果は、この PC からしか届かない `127.0.0.1` のポートに返ってきます。
- トークンは 1 つのファイルに保存します。Windows では DPAPI で、OS の利用者ごとに暗号化します。macOS では、ファイルの権限だけで守ります。
- トークンは期限の前に新しくします。サインアウトすると、トークンを無効にして、ファイルから消します。
- 契約枠は埋め込みには使えません。そのため、埋め込みは PC の中で計算します。
- 上限は、同じプランを使うすべてのアプリで共通です。残りは、アプリからは分かりません。ChatGPT のパネルの **利用状況を見る** を押すと、それが出る ChatGPT のページが開きます。アプリごとの上限も、そこで決められます。
- ChatGPT のクレジットを持っていると、プランの契約枠のほかに、それも使われることがあります。
- ほかのアプリから契約枠を使う仕組みは、OpenAI がまだ試用版（プレビュー）として出しているもので、変わるかもしれません。サインインと、その失敗の分け方は、`Hmcs.Llm.OpenAI` の中にまとめています。

## 埋め込み {#embeddings}

[ruri-v3-30m](https://huggingface.co/cl-nagoya/ruri-v3-30m)（Apache 2.0）を、Unity の Inference Engine で、CPU で動かします。Windows での実測です。

| | |
| --- | --- |
| モデルのファイルの大きさ | 147 MB |
| 1 文にかかる時間 | 17 ミリ秒。そのうちメインスレッドは約 1 ミリ秒 |
| アプリのメモリの増え方 | 約 0.3〜0.4 GB |
| 元の実装との違い | 見えない。20 文でコサイン類似度 1.00000 |

重みを小さくしたもの（Float16、Uint8）も試しました。ディスクは節約できますが、メモリはほとんど減らず、メインスレッドを使う時間が延びたので、元の重みのまま使っています。

モデルを変えると、次の起動のときに、これまでの記憶の埋め込みを計算し直します。どのモデルで計算したかをデータベースに残し、同じモデルの埋め込みどうしだけを比べます。

## 別のモデルを使う {#replacing}

このアイディアには[ローカルのモデル](../open-problems.md#conclusion)が要る、というのが作者の結論です。アプリは取り替えられる形にしてありますが、まだ誰も試していません。必要なのは次の 3 つです。

1. **`ILanguageModel` を実装する。** `GenerateJsonAsync` は、渡されたスキーマに沿った JSON を返す必要があります。出力をスキーマに従わせられる実行環境を使うと、ずっと楽になります。失敗は、[5 つの種類](./running.md#when-the-ai-fails)に分けてください。頼み直すかどうかが、これで決まります。
2. **差し替える。** [`EntryPoint.Living.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/EntryPoint.Living.cs) の `connection.CreateLanguageModel(ModelName)` を、作ったものに替えます。
3. **サインインの条件を外す。** 同じファイルの `LiveWhileSignedInAsync` と、`EntryPoint.Talk.cs`、`EntryPoint.Plan.cs`、`EntryPoint.Account.cs` のメニューの項目にあります。`EntryPoint.Account.cs` の `InviteToSignInAsync` は、起動のたびにサインインのパネルを開くので、これも外します。

使うサーバーが OpenAI と互換の Responses API を持っているなら、`Hmcs.Llm.OpenAI` のほとんどは、そのまま使えると思います。変える必要があるのは `OpenAIConnection` です。接続先が定数で、頼むたびに ChatGPT のトークンを求めるからです。どちらも外から渡せる内部用のコンストラクターがあり、テストでは、それを使ってローカルのサーバーにつないでいます。本物のサーバーでは試していません。

頼みは、いくつか同時に進むことがあります。裏で内省している間の返事などです。同時に 1 つしかできないモデルなら、返事を先にしてください。

:::tip
混ぜて使うこともできます。返事と計画には良いモデルを、重要度のように、数が多くて単純な頼みには小さなローカルのモデルを、という形です。`ILanguageModel` は部品ごとに渡しているので、変えるのはつなぐ所だけで済みます。
:::
