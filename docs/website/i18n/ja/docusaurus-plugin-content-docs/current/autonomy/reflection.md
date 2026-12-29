---
title: 内省と目標
description: 出来事をどう気づきに変え、気づきをどう新しい目標に変えるか。
---

# 内省と目標

観察は、起きたことしか伝えません。内省は、それをもっと広いことに変えます。利用者が何を好きか、自分が何を大事にしているか、といったことです。目標の書き換えは、それを次の日につなげます。

## 内省 {#reflection}

```mermaid
sequenceDiagram
    participant M as 記憶の流れ
    participant R as Reflector
    participant AI
    M->>R: 新しい観察の重要度の合計が 40 になる
    R->>AI: 最新の 100 件の記憶
    AI-->>R: 3 つの問い
    loop 問いごとに
        R->>M: 記憶を 15 件選び出す
        R->>AI: 問いと、番号を付けた記憶
        AI-->>R: 気づき 1 つと、もとにした記憶の番号
        R->>M: 根拠とつないで、内省として残す
    end
```

- **いつ:** まだ内省していない観察の重要度の合計が 40 になったとき。考えと内省は数えません。内省が次の内省を呼び続けることはありません。
- **問い:** 利用者か自分についての問いを 3 つ。いくつかの記憶を合わせないと答えられない問いにさせます。
- **気づき:** 問いごとに 1 つ、1〜2 文。もとにした記憶の番号も答えさせます。正しい根拠のない気づきは捨てます。
- **裏で進む:** 会話も 1 日の進行も、内省を待ちません。気づきは書けるたびに保存し、1 つの問いで失敗しても、残りの問いは続けます。1 つも残せなかったときだけ、次の観察に点が付いたときか、次の起動のときに、また試します。

気づきは、ほかの記憶と同じように扱います。会話で思い出され、次の内省の根拠になり、[反応](./reaction.md)のきっかけにもなります。

内省を見る画面は、まだありません。`memories` の表に入っていて、根拠は `reflection_evidence` にあります。

:::note プロンプトについて分かったこと
本物の AI で最初に試したときは、3 つの「気づき」がどれも、1〜2 件の記憶の言い直しでした。今の指示では、いくつかの記憶が要る問いにすること、起きたことを言い直さないことを求めています。
:::

## 目標の書き換え {#goal-revision}

ペルソナは、**今の目標**を 1 文で持っています。「冬の星座を 10 個覚える」のようなものです。計画を立てるときに見るのはペルソナで、記憶は見ません。そのため、記憶が 1 日の過ごし方を変える道は、この目標です。

- **いつ:** 新しい日の計画を立てる直前。多くても 1 日に 1 回です。前回から記憶が増えていなければ、しません。
- **材料:** 前回からあとの内省（30 件まで）と、今の目標を問いにして選び出した 15 件の記憶。
- **答え:** 目標を変えないか、新しい目標とその根拠。記憶に理由があるときだけ変えるように伝えています。目標を果たした、興味が移った、続けたいことが見つかった、といった理由です。
- **検査:** 1 行で 60 文字まで。正しい根拠が 1 つ以上。満たさなければ、前の目標のままです。

新しい目標は、その日の計画から使い、ログには前の目標と新しい目標を並べて出します。変わるのは目標だけで、ペルソナの性格は変わりません。

利用者の手伝いを目標の中心にしないように、とも伝えています。このキャラクターには、自分の暮らしを持っていてほしいからです。

## コードの場所 {#where-to-look}

| | |
| --- | --- |
| 内省 | [`Reflector.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/Reflector.cs)、`ReflectionQuestionPrompt.cs`、`ReflectionInsightPrompt.cs` |
| 目標の書き換え | [`GoalReviser.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/GoalReviser.cs)、`GoalRevisionPrompt.cs` |
| 仕様 | [reflection](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/reflection/spec.md)、[goal-revision](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/goal-revision/spec.md) |
