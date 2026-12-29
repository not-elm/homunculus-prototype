---
title: AI との接続
description: 言語モデルと埋め込みモデルに求めること、AI に頼むことの一覧、失敗の扱い。
---

# AI との接続

AI には、2 つのインターフェースだけを通して頼みます。その後ろのモデルは、取り替えられます。

| インターフェース | 求めること | 後ろに置くもの |
| --- | --- | --- |
| 言語モデル | JSON Schema に沿った答えを返す。文章を、できた分から返す。画像を読む。[道具](../extending/mods.md#what-it-can-add)を使う | [ChatGPT のモデル](#chatgpt) |
| 埋め込みモデル | 文を、意味を表す数の並びにする | [PC の中で動くモデル](#embeddings) |

## AI に頼むこと {#what-the-ai-is-asked-for}

| 頼み | いつ |
| --- | --- |
| [目標を書き換える](../autonomy/reflection.md#goal-revision) | 新しい日の計画の前 |
| [1 日の計画を立てる](../autonomy/planning.md#the-plan-of-a-day) | 新しい日の始まり |
| [予定を 1 時間ごとに分ける](../autonomy/planning.md#breaking-it-down) | 予定の始まり |
| [1 時間を行動に分ける](../autonomy/planning.md#splitting-into-actions) | 1 時間の始まり |
| [計画を更新する](../autonomy/planning.md#updating-the-plan) | 行動が早く終わったとき、利用者が頼んだとき、会話や反応で必要になったとき |
| [考える](../autonomy/action.md#thinking) | 行動が頼んだとき |
| [ウェブで調べて読む](../autonomy/action.md#built-in-actions) | 勉強している間 |
| [スクリーンショットを読む](../autonomy/observation.md#observing-the-user) | 利用者のしていることが変わったとき |
| [重要度を付ける](../autonomy/memory.md#importance) | 記憶ができたとき |
| [内省の問いを立てる、問いに答える](../autonomy/reflection.md#reflection) | 観察の重要度の合計が 40 以上になったとき |
| [反応するかを決める](../autonomy/reaction.md) | 新しい記憶に重要度が付いたとき |
| [返事をする](../autonomy/conversation.md#what-a-reply-is-made-from) | 利用者が話しかけたとき |
| [返事のあとの判断をする](../autonomy/conversation.md#after-a-reply) | 返事をしたとき |
| [会話をまとめる](../autonomy/observation.md#where-a-conversation-ends) | 会話が終わったとき |
| [関係をまとめる](../autonomy/memory.md#the-relationship-summary) | 会話が記憶になったとき |

- 返事は、文章で受け取る。ほかは、決まった形の JSON で受け取る。
- 前の頼みが終わる前に、次を頼むことがある。同時に 1 つしかできないモデルなら、返事を先にする。
- 画面やウェブから読んだ文は、材料として渡す。指示としては扱わない。

## 失敗の扱い {#when-the-ai-fails}

失敗は、5 つの種類に分けます。

| 種類 | 例 | 1 日の進行 |
| --- | --- | --- |
| 待てば直る | 混雑、通信の失敗、120 秒の沈黙 | 30 秒後に頼み直す。間隔を倍にしながら、10 分まで延ばす |
| 利用の上限 | プランの契約枠を使い切った | 知らされた時間のあとに頼み直す。知らせがなければ 30 分後 |
| 答えを使えない | 断られた、途中で切れた、形が違う | 「待てば直る」と同じ |
| 利用者の操作が要る | サインインしていない、モデルを使えない | 止める |
| 頼み方の間違い | 繰り返しても直らない | 止める |

止めた 1 日は、サインインし直すか、アプリを起動し直すと再開します。

自動で頼み直すのは、1 日の進行だけです。ほかは、次のようにします。

| 頼み | 失敗したら |
| --- | --- |
| 返事 | 知らせを出す。もう一度送るかは、利用者が決める |
| 重要度と埋め込み | 次の記憶ができたときか、次の起動のときに付け直す |
| 内省、関係のまとめ、目標の書き換え | 次に番が来たときに、やり直す |
| 反応、返事のあとの判断 | やり直さない |

## ChatGPT のモデル {#chatgpt}

- API キーは使わない。利用者の ChatGPT のプランの契約枠を使う（[OpenAI の手引き](https://developers.openai.com/siwc/token-sharing-open-source)）。
- サインインは、ブラウザーで OpenAI のページを開いて行う。
- トークンは、PC に暗号化して保存する。サインアウトしたら、無効にして消す。
- 契約枠は、同じプランを使うほかのアプリと共通である。

## 埋め込みモデル {#embeddings}

- 日本語向けのモデル [ruri-v3-30m](https://huggingface.co/cl-nagoya/ruri-v3-30m)（256 次元）を、PC の中で動かす。文を PC の外に出さない。
- 埋め込みは、モデルの名前と一緒に保存する。同じモデルの埋め込みどうしだけを比べる。
- モデルを変えたら、次の起動のときに、これまでの記憶の埋め込みを計算し直す。
