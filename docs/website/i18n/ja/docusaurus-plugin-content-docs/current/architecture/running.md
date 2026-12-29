---
title: 起動から 1 日が回るまで
description: 起動のとき、サインインとサインアウトのとき、AI が失敗したとき、ウィンドウが後ろにあるときに起きること。
---

# 起動から 1 日が回るまで

## 起動 {#start-up}

VRM の読み込みと、キャラクターの暮らしの準備は、同時に始まります。暮らしのほうが体を待つのは、体が要るときだけです。

```mermaid
flowchart TD
    launch(["起動"])
    vrm["VRM を読み込む"]
    body["キャラクターが現れ、<br/>右クリックのメニューが使える"]
    register["idle と sleep を登録する"]
    restore["保存したサインインを読む"]
    mods["同梱の拡張、次に<br/>利用者の拡張を読み込む"]
    signed{"サインイン<br/>している？"}
    open["データベースを開く"]
    refresh["モデルが変わっていれば、<br/>埋め込みを計算し直す"]
    parts["記憶、内省、会話を<br/>動かし始める"]
    day["1 日を回す"]

    launch --> vrm --> body --> day
    launch --> register --> restore --> mods --> signed
    signed -- "するまで待つ" --> open --> refresh --> parts --> day
```

記憶と会話の準備ができれば、すぐに話せます。1 日が失敗で止まっているときも話せます。

## サインインとサインアウト {#signing-in-and-out}

キャラクターが暮らすのは、サインインしている間だけです。サインアウトすると、途中の頼みを取り消し、1 日を止め、データベースを閉じます。もう一度サインインすると、起動し直さなくても、データベースを開くところからやり直し、今日の計画の続きに戻ります。

## AI が失敗したとき {#when-the-ai-fails}

失敗は、状態コードではなく、呼んだ側が何をすればよいかで分けます。アプリ全体が、この 5 つの種類（[`LlmFailureKind`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/LlmFailureKind.cs)）を頼りにしています。

| 種類 | 意味 | 1 日はどうするか |
| --- | --- | --- |
| `Temporary` | 待てば直る。混雑、通信の失敗、120 秒の沈黙 | 30 秒後に頼み直す。間隔を倍にしながら、10 分まで延ばす |
| `UsageLimitReached` | プランの上限に達した | OpenAI が知らせた時間のあとに頼み直す。知らせがなければ 30 分後 |
| `UnusableAnswer` | 断られた、途中で切れた、頼んだ形になっていない | `Temporary` と同じように頼み直す |
| `NeedsUserAction` | サインインしていない。アカウントやモデルが使えない | 止まる |
| `InvalidRequest` | 頼み方が間違っている。繰り返しても直らない | 止まる |

止まった 1 日は、自分では動き出しません。サインインし直すか、アプリを起動し直してください。

自分で頼み直すのは、1 日の進行だけです。ほかは静かにあきらめて、次の機会を待ちます。

- 返事に失敗したら、知らせを出します。もう一度送るかは、利用者が決めます。
- 点の付いていない記憶は、次の記憶が届いたときか、次の起動のときに付け直します。
- 内省、関係のまとめ、目標は、次に番が来たときに試し直します。

このどれが失敗しても、1 日と会話は止まりません。

## 動いているかを確かめる {#watching-it-run}

キャラクターは PC の時計に沿って暮らします。早送りはありません。何が動いたかは、コンソールで分かります。ビルドしたアプリでは `Player.log` です。

| 行の始まり | 起きたこと |
| --- | --- |
| `[App] 計画を用意した` | 1 日の計画ができた |
| `[App] 予定を分けた` | 今の予定を行動に分けた |
| `[App] 行動を始めた` | 行動を始めた |
| `[Memory] 考えた` | 行動の間に、何かについて考えた |
| `[Reacting] 反応を判断した` | 反応するかを AI が決めた。どう決めたかも出る |
| `[Memory] 内省した` | 内省した |
| `[Memory] 目標を書き換えた`、`[Memory] 目標はそのままにした` | 目標を書き換えた、または変えなかった |

部品は、時刻を、`EntryPoint` が渡した関数 `() => DateTime.Now` から読みます。速く進む時計に替えるなら、ここです。`PlanPanel` と `TalkView` だけは、自分の `Clock` を持っています。開発の初めには、この方法で、9 時間を 9 分で進めて試しました。

## ウィンドウが後ろにあるとき {#in-the-background}

ウィンドウがほかの画面の後ろにあっても、暮らしは続きます。最小化していても続くように作りましたが、確かめていません。前面にない間は、描画を 1 秒に 30 回までに抑えます。Windows、GeForce RTX 5070 Ti、960×720 での実測です。

| | 1 秒の描画回数 | CPU（1 コアを 100% として） | GPU |
| --- | --- | --- | --- |
| 30 回に抑える | 30 | 24% | 3% |
| 抑えない | 約 1,000 | 477% | 21% |

前面にある間の制限は、まだありません。

## コードの場所 {#where-to-look}

| | |
| --- | --- |
| つなぐ所 | [`EntryPoint*.cs`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Scripts/App/Src)。関心事ごとに 1 ファイル |
| どの VRM を読み込むか | [`CharacterFile.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/CharacterFile.cs) |
| サインインしている間だけ暮らす | [`SignedInPeriods.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/SignedInPeriods.cs) |
| 頼み直すまでの間隔 | [`RetryPace.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/RetryPace.cs) |
| 仕様 | [day-loop](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/day-loop/spec.md)、[chatgpt-sign-in](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/chatgpt-sign-in/spec.md) |
