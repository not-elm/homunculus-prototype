---
title: 反応
description: いつ自分から話しかけ、いつ自分で計画を変えるか。やりすぎないように、どう抑えているか。
---

# 反応

:::note このページは、目指す形を書いたものです
今のコードは、まだすべてがこうなってはいません。違いは[資料とコードの違い](../status.md#docs-and-code)にまとめています。
:::

論文のエージェントは、時間が 1 歩進むたびに周りを見て、反応するかを決めます。ここでいう反応は、キャラクターが**頼まれていないこと**をする瞬間です。利用者に話しかけるか、その日の残りを変えます。

難しいのは、反応させることよりも、反応させすぎないことです。判断のたびに AI に頼むことになりますし、1 日中話しかけてくるキャラクターは、閉じられてしまいます。

## 記憶から反応まで {#from-a-memory-to-a-reaction}

```mermaid
flowchart TD
    memory["新しい記憶に点が付く<br/>（利用者の様子、行動、<br/>考え、内省）"]
    quiet["次の記憶が 15 秒<br/>届かなくなるまで待つ"]
    allowed{"今、反応して<br/>よいか？"}
    ask["AI に聞く:<br/>話しかける？ 計画を変える？"]
    nothing(["何もしない"])
    speak["自分から話しかける"]
    replan["計画を更新する"]

    memory --> quiet --> allowed
    allowed -- "いいえ" --> nothing
    allowed -- "はい" --> ask
    ask -- "ふだんの答え" --> nothing
    ask --> speak
    ask --> replan
```

きっかけには、[利用者の様子](./observation.md#observing-the-user)も入ります。会話は、反応のきっかけにしません。返事のあとには、[専用の判断](./conversation.md#after-a-reply)がもうあるからです。

AI には、きっかけになった記憶に加えて、それに関わる記憶と、利用者との関係に関わる記憶を渡します。どちらも、[すべての記憶から選び出します](./memory.md#who-asks-what)。

AI に聞くのは、そのときできることだけです。できないことは、指示からも、答えの形からも外します。きっかけが内省でなければ、話しかけてよいときにしか聞きません。計画を変えるかどうかだけを聞くのは、内省のあとだけです。

## 制限 {#limits}

決めるのは AI ではなくアプリなので、AI が何と答えても守られます。

| 制限 | 値 |
| --- | --- |
| 内省のほかをきっかけにした判断 | 多くても 1 時間に 1 回。話しかけてよいときだけ |
| 内省をきっかけにした判断 | 制限なし。回数が少なく、反応する意味がいちばん大きいため |
| 自分から話しかける | どちらかの最後の発言から 1 時間後 |
| … 前回、返事がなかったら | 2 時間後 |
| … 2 回以上続けて、返事がなかったら | 4 時間後。利用者が何か言えば、1 時間に戻る |
| 反応で計画を更新する | 多くても 2 時間に 1 回 |
| ID が `sleep` の行動をしている間、今日の計画がないとき | しない |
| 利用者が PC の前にいない間、返事を書いている間、利用者が入力している間、前に話しかけた吹き出しが出ている間 | 話しかけない |

話しかける間隔は、保存した会話から計算するので、アプリを起動し直しても元に戻りません。判断と更新の間隔は保存していないので、起動し直すと数え直しになります。

## AI に伝えていること {#what-the-ai-is-told}

- ふだんは、何もしない。
- 話しかけるのは、伝えたいことや聞きたいことが、はっきりあるときだけ。話し言葉で 1〜2 文。
- 最近話したことを繰り返さない。返事がないことを責めず、催促もしない。
- 予定しているだけのことを、もうしたように言わない。
- 手伝いの申し出を、話の中心にしない。自分の 1 日と、自分の考えから話す。

用意した 10 の場面を本物の AI で試したところ、話しかけたのは 2 つでした。現実の 1 日を通して、どのくらい話しかけるかは測っていません。

## 自分から話しかける {#speaking-first}

話しかけた文は、キャラクターの横の吹き出しに、**返事をする**のボタンと一緒に出ます。音は鳴らさず、前面にも出ず、キーボードの入力先も変えません。吹き出しは、アプリが前面にある時間の合計が 10 分になるか、遅くとも 4 時間たつと消えます。話しかけたときに、ウィンドウが隠れていることも多いからです。

話しかけた文は、ふつうの発言として保存するので、返事をすれば会話の続きになります。返事がなかったら、それも[記憶](./observation.md#what-it-observes)になります。

## コードの場所 {#where-to-look}

| | |
| --- | --- |
| 判断 | [`Reactor.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Reacting/Src/Reactor.cs)、[`ReactionPrompt.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Reacting/Src/ReactionPrompt.cs) |
| 話しかける間隔 | [`ReactionPace.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Reacting/Src/ReactionPace.cs) |
| 仕様（今のコードのもの） | [reaction](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/reaction/spec.md)、[conversation-ui](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/conversation-ui/spec.md) |
