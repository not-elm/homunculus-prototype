---
title: 会話
description: 返事を何から作り、返事のあとに何をするか。
---

# 会話

利用者は、文字を打ってキャラクターに話しかけます。キャラクターは、今日の予定を知り、大事なことを覚えている、その人物として答えます。

## 返事の材料 {#what-a-reply-is-made-from}

| 材料 | 中身 |
| --- | --- |
| ペルソナ | [8 項目](../architecture/data.md#persona)すべて |
| 今 | 日付、曜日、時刻と、前の発言があった時刻。間が空いていれば、続きではなく、新しく話し始める |
| 今日の計画 | すべての予定。計画であって、そのとおりになったとは限らない、と添える |
| 記憶 | [すべての記憶から選び出した](./memory.md#who-asks-what)、30 件まで。利用者との関係に関わるものと、今話していることに関わるもの |
| これまでの会話 | 最新の 40 個の発言 |

返事は、届いた分から順に出ます。話し言葉で 1〜3 文にすること、知らないことは知らないと言うこと、利用者についての自分の考えを、事実のように言わないことを求めています。

記憶を選び出せなかったら、記憶なしで返事を書きます。返事そのものに失敗したら、利用者の発言は残したまま、待てば直るのかどうかが分かる知らせを出します。自動で送り直すことはしません。

## 返事のあと {#after-a-reply}

返事を出し終えたら、最後の 10 個の発言について、もう 1 回 AI に頼みます。会話を待たせることはありません。聞くのは 3 つです。

1. **利用者の発言で、新しい会話が始まったか。**
2. **この返事で、会話が終わったか。** この 2 つで、会話を[記憶](./observation.md#where-a-conversation-ends)にする区切りを決めます。
3. **今日の残りの計画を、変える必要があるか。** 時刻を約束したときや、頼みを引き受けたときなどです。あれば、時刻の入った理由を書かせて、計画を[更新します](./planning.md#updating-the-plan)。

「9 時に星を見よう」のような約束は、特別な操作をしなくても、計画に入ります。ただし、この判断に失敗してもやり直しはしないので、そのときの約束は計画に入りません。

## コードの場所 {#where-to-look}

| | |
| --- | --- |
| 返事 | [`Conversationalist.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Conversation/Src/Conversationalist.cs)、[`ConversationPrompt.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Conversation/Src/ConversationPrompt.cs) |
| 返事のあとの判断 | [`ReplyJudge.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Conversation/Src/ReplyJudge.cs) |
| 会話の画面 | [`Hmcs.Talk`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Scripts/Talk/Src) |
| 仕様 | [conversation](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/conversation/spec.md)、[conversation-ui](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/conversation-ui/spec.md) |
