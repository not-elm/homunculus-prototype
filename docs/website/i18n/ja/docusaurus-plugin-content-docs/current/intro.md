---
title: 全体像
description: 生成 AI の力で、自分で 1 日を過ごすデスクトップキャラクターの仕様です。
slug: /
---

# homunculus-prototype の仕様

生成 AI の力で、自分で 1 日を過ごすデスクトップキャラクターの仕様です。キャラクターは 3D のモデル（[VRM](https://vrm.dev/)）で、現実の時刻に沿って暮らします。自律の仕組みは、論文 [Generative Agents: Interactive Simulacra of Human Behavior](https://arxiv.org/abs/2304.03442) を元にしています。

## 自律の仕組み {#autonomy}

キャラクターは、目標と記憶をもとに計画を立て、計画に沿って行動し、起きたことを覚えます。覚えたことについて考え、それが次の目標と計画を変えます。

```mermaid
flowchart TD
    persona["<b>ペルソナ</b><br/>性格、生活習慣、<br/>今の目標"]
    plan["<b>計画</b><br/>1 日 → 1 時間ごと → 行動"]
    action["<b>行動</b><br/>時刻に沿って 1 つずつ"]
    talk["<b>会話</b><br/>利用者と"]
    watch["<b>観察</b><br/>利用者が PC でしていること"]
    memory[("<b>記憶の流れ</b><br/>観察、行動、会話、<br/>考え、内省")]
    reflection["<b>内省</b>"]
    reaction["<b>反応</b>"]
    goal["<b>目標の書き換え</b><br/>新しい日の前に"]

    persona --> plan --> action
    action -- "早く終わった" --> plan
    memory -- "目標に<br/>関わる記憶" --> plan
    action -- "したこと、<br/>考えたこと" --> memory
    watch -- "見たこと" --> memory
    talk -- "話した<br/>こと" --> memory
    memory -- "思い出した<br/>こと" --> talk
    memory --> reflection -- "気づいた<br/>こと" --> memory
    memory --> reaction
    reaction -- "計画を<br/>更新する" --> plan
    reaction -- "自分から<br/>話しかける" --> talk
    talk -- "約束、頼まれごと" --> plan
    memory --> goal --> persona
```

| 要素 | 役割 |
| --- | --- |
| [計画](./autonomy/planning.md) | 1 日を大まかに決め、1 時間ごと、行動、と細かくする |
| [行動](./autonomy/action.md) | 登録された行動を、1 つずつ実行する |
| [観察](./autonomy/observation.md) | 利用者が PC でしていることを知り、記憶に残す |
| [記憶](./autonomy/memory.md) | すべての記憶に点を付け、関わりのあるものを選び出す |
| [内省と目標](./autonomy/reflection.md) | 記憶から気づいたことを残し、目標を書き換える |
| [反応](./autonomy/reaction.md) | 自分から話しかけるか、計画を変えるかを決める |
| [会話](./autonomy/conversation.md) | その人物として返事をする |

## 方針 {#principles}

- キャラクターは、自分の興味で暮らす。利用者の手伝いを、目標や、自分からする話の中心にしない。
- 興味は、何をするかではなく、何について学び、考えるかで表す。することの幅は、[拡張](./extending/mods.md)で広げる。
- 話しかける間隔などの制限は、アプリが決める。AI が決めるのは、そうしたいかどうかだけ。
- AI の答えは、使う前にアプリが検査する。使えない部分は捨て、残りで続ける。
- 話したことと、したことは、先に保存する。AI が失敗しても、失わない。
