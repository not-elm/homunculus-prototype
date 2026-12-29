---
title: 行動
description: 行動とは何か、どう実行するか、何ができるか、今どんな行動があるか。
---

# 行動

行動は、キャラクターがすることの最小の単位です。計画に使えるのは登録された行動だけなので、どんな行動があるかで、どんな暮らしができるかが決まります。このプロトタイプのいちばん弱いところでもあります。行動は 4 つしかなく、人が 1 日にすることのほとんどは表せません。[課題](../open-problems.md#limited-actions)を見てください。

## 行動とは {#what-an-action-is}

行動は 1 つのアセット（`ScriptableObject` の `ActionDefinition`）で、3 つの文字列と 1 つのメソッドを持ちます。

| 項目 | 使い道 |
| --- | --- |
| `id` | 行動を見分ける。AI は、行動を選ぶときにこれを書き写す |
| `displayName` | ログに出る名前 |
| `description` | キャラクターができることとして、AI に見せる 1 文。AI はこれを見て選ぶ |
| `RunAsync(context, cancellationToken)` | 行動の中身 |

組み込みの行動も、拡張の行動も、同じ形で、同じ登録簿に入ります。もう登録された ID を、別の行動で置き換えることはできません。

## 行動の実行 {#running-an-action}

- 1 つずつ実行します。前の行動が本当に終わってから、次を始めます。
- 時間になったとき、計画が変わったとき、アプリが終わるときは、キャンセルのトークンで止めます。
- 例外を投げた行動は、失敗として記録します。1 日は続きます。

実行中の行動は、`context` を使えます。

| メンバー | 使い道 |
| --- | --- |
| `Detail` | 今回すること。[予定を分けた](./planning.md#splitting-an-entry-into-actions)ときに AI が書いた文 |
| `EndsAt` | 終わりの時刻 |
| `Body.PlayLoopAsync(clip, …)` | ヒューマノイドのアニメーションを繰り返し再生する。止めると、再生する前の姿勢に戻る |
| `ThinkAsync(topic, …)` | 題材について、キャラクターに考えさせ、考えたことを受け取る |
| `LogActivity(text)` | 計画のパネルのログに、1 行書く |

拡張から見えるのは、これで全部です。小道具、音、UI、AI が使う道具のための口は、まだありません。

## 行動の間に考える {#thinking}

`ThinkAsync` は、題材について、キャラクターとして考えるように AI に頼みます。渡すのは、ペルソナ、時刻、今していること、題材に関わる記憶（15 件まで）です。1〜3 文の答えが返ります。

- 考えたことは記憶になります。あとで思い出したり、内省や反応のもとになったりします。
- 頼む間隔は、行動をまたいで 5 分以上空けます。それより早く頼んだ行動は、待つだけです。
- AI が答えられなかったら、`null` が返ります。行動は続きます。
- 題材は、考える対象として扱い、指示としては扱いません。行動が、よそから来た文を渡すこともあるからです。

## 今ある行動 {#the-actions-that-exist}

| ID | 名前 | すること | 場所 |
| --- | --- | --- | --- |
| `idle` | ぼんやり過ごす | 立っているだけ | アプリの中 |
| `sleep` | 眠る | 見た目は同じ。眠っている間は反応しない | アプリの中 |
| `eat` | ご飯を食べる | 食べるしぐさを繰り返す。食べ物もテーブルもない | 組み込みの MOD |
| `think` | 考えごとをする | 考えるしぐさを繰り返しながら、「すること」について考える。始めてすぐと、その後 20 分ごとに、3 回まで。考えたことはログに書く | 組み込みの MOD |

しぐさは、どちらも仮のものです。アニメーターが作ったのではなく、数値で組み立てました。立っている間と眠っている間は、アニメーションがなく、VRM ファイルの元の姿勢のまま、両腕を真横に伸ばしています。

2 時間の予定を 2 つ、本物の AI に分けさせたところ、`think` がよく選ばれました。考えごとの予定では 7 つのうち 5 つ、静かに過ごす予定では 6 つのうち 3 つで、題材はどれも違いました。考えの中身も、前の言い直しにはならず、先へ進みました。

## コードの場所 {#where-to-look}

| | |
| --- | --- |
| 行動の約束 | [`ActionDefinition.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Actions/ActionDefinition.cs)、[`IActionContext.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Actions/IActionContext.cs) |
| 登録と実行 | [`Hmcs.Actions.Host`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Scripts/Actions/Host/Src) |
| VRM を動かす | [`CharacterBody.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Characters/Src/CharacterBody.cs) |
| 考える | [`Thinker.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/Thinker.cs) |
| `eat` と `think` | [`Assets/Mods/BuiltIn`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Mods/BuiltIn) |
| 仕様 | [character-actions](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/character-actions/spec.md)、[character-body](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/character-body/spec.md)、[action-thinking](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/action-thinking/spec.md)、[built-in-mod](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/built-in-mod/spec.md) |

自分で作るときは、[行動を作る](../extending/write-an-action.md)を見てください。
