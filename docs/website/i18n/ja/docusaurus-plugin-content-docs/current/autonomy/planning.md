---
title: 計画
description: 1 日の計画の立て方、行動への分け方、途中での作り直し方。
---

# 計画

計画は 2 段になっています。**計画**は、1 日をいくつかの予定に分けて、短い文で書いたものです。**行動の並び**は、そのうち今の予定だけを、アプリが実行できる行動に分けたものです。どちらも手では書きません。AI が書き、アプリが確かめます。

```mermaid
flowchart TD
    start(["4:00 に新しい日になる<br/>または、その日初めて起動する"])
    goal["記憶に理由があれば<br/>今の目標を書き換える"]
    plan["計画を立てる<br/>予定は 5〜8 個"]
    split["今の予定を<br/>1〜8 個の行動に分ける"]
    run["時刻に沿って行動する"]
    over{"1 日が終わった？"}

    start --> goal --> plan --> split --> run
    run -- "予定が終わる" --> over
    over -- "いいえ" --> split
    over -- "はい" --> start
```

## 1 日の計画 {#the-plan-of-a-day}

- **1 日は 4:00 から次の日の 4:00 まで**です（PC の現地時刻）。夜更かしをしても、同じ日のうちに入ります。
- 計画は 1 日に 1 つです。保存してあればそれを使い、AI には頼みません。アプリを閉じて開き直しても変わりません。
- 昼に立てた計画は、昼から 4:00 までの分だけになります。

AI に渡すもの:

| 材料 | 理由 |
| --- | --- |
| [ペルソナ](../architecture/data.md#persona)の 8 項目 | 性格、生活習慣、目標に合った 1 日にするため |
| 日付、曜日、計画する範囲 | |
| できること。登録されているすべての行動の説明 | できることだけを計画させるため |
| 前の計画。そのとおりに過ごしたとは限らない、と添える | 同じ 1 日を繰り返さないため |

返ってくるのは、始まる時刻と文の並びです。予定は次の予定が始まるまで続くと決めているので、すき間や重なりを直す必要がありません。読めない時刻や空の文など、使えない予定は捨てます。1 つも残らなかったときだけ、失敗とします。

:::info ここでは記憶を使いません
計画を立てるときに、記憶は直接渡しません。キャラクターが知ったことや気づいたことは、[目標](./reflection.md#goal-revision)を通して計画に届きます。
:::

## 予定を行動に分ける {#splitting-an-entry-into-actions}

予定の時刻になったら、その予定を行動に分けます。AI は、登録された行動の一覧から選び、1 つごとに次を書きます。

- 始まる時刻
- 行動の ID
- **すること（detail）**: 今回は具体的に何をするかの 1 文。例:「オリオン座の形を思い出し、ベテルギウスの位置を考える」

行動の種類が少なくても幅が出るのは、この「すること」のおかげです。「すること」は行動に渡され、行動を始めたときに、そのまま記憶になります。

分けた結果は保存しません。起動し直したら、残りの時間を分け直します。

## 時刻に沿って進める {#following-the-clock}

- 行動は 1 つずつ、終わりの時刻まで実行します。早く終わったり失敗したりしたら、その時刻まで待ちます。
- 終わりの時刻を過ぎた行動は飛ばします。PC がスリープしていたときなどです。
- AI につながらないときは 30 秒後に頼み直し、間隔を倍にしながら、10 分まで延ばします。利用の上限に達したときは、OpenAI が知らせた時間だけ待ちます。知らせがなければ 30 分です。
- 待っても直らない失敗（サインインしていない、頼み方が間違っている）なら、1 日を止めて、理由をコンソールに出します。

## 計画を作り直す {#remaking-the-plan}

計画は途中で変わります。作り直すのは、今より先だけです。過ぎた予定は残し、今の予定はそこで区切って、新しい計画につなぎます。

| きっかけ | 気づき方 |
| --- | --- |
| 計画のパネルの**作り直す**を押した | 理由がないので、残りを前と違うものにするように頼む |
| 会話の中で、変える必要が出た | 返事のたびに、計画を変える必要があるかを AI に聞く。約束をしたときなど。理由も一緒に渡し、関わりのない予定は残すように伝える |
| [反応](./reaction.md) | キャラクター自身が、ほかのことをしたくなった。多くても 2 時間に 1 回 |

新しい計画ができるまで、今の行動は続きます。作り直しに失敗したら、前の計画がそのまま続きます。

## コードの場所 {#where-to-look}

| | |
| --- | --- |
| 計画を立てる、作り直す | [`Hmcs.Planning/DailyPlanner.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Planning/Src/DailyPlanner.cs)、`DailyPlanPrompt.cs`、`ReplanPrompt.cs` |
| 予定を分ける | [`PlanDecomposer.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Planning/Src/PlanDecomposer.cs)、`DecompositionPrompt.cs` |
| 時刻に沿って進める | [`Hmcs.Living/DayLoop.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/DayLoop.cs) |
| 仕様 | [daily-planning](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/daily-planning/spec.md)、[plan-decomposition](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/plan-decomposition/spec.md)、[day-loop](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/day-loop/spec.md)、[replanning](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/replanning/spec.md) |
