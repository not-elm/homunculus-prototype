---
title: 観察
description: キャラクターが何に気づき、何に気づかないか。新しい観察の足し方。
---

# 観察

観察は、起きたことの記憶です。ほかのものは、すべて観察から始まります。観察がなければ、内省も反応もなく、成長もありません。作者は特に重要な要素だと考えていますが、このプロトタイプが観察できることは、わずかです。

## 観察すること {#what-it-observes}

| もと | いつ | 書くこと |
| --- | --- | --- |
| 自分の行動 | 行動を始めたとき | [すること](./planning.md#splitting-an-entry-into-actions)の文をそのまま。例:「オリオン座の形を思い出す」 |
| 利用者との会話 | 会話が終わったとき | キャラクターの側から見た 2〜3 文のまとめ。利用者について覚えておくとよいことも書く |
| 返事がなかったこと | 自分から話しかけて、返事がなかったとき | 話しかけた文と、返事がなかったこと |

- 行動は、始めたことだけを記録します。プロンプトでは、始めたことは、終えたこととは限らない、と AI に伝えています。
- 行動がログに書いた行は、記憶になりません。ログは利用者のため、記憶の流れはキャラクターのためのものです。

### 会話の区切り {#where-a-conversation-ends}

チャットには、はっきりした終わりがありません。そこで AI に決めさせます。返事をするたびに、最後の 10 個の発言を見て、2 つのことに答えます。利用者の今の発言で、新しい会話が始まったか。この返事で、会話が終わったか。区切りから区切りまでが、1 つの観察になります。

アプリが会話を区切ることも、2 つあります。キャラクターが自分から話しかける直前と、会話の途中でアプリを閉じて、次に起動したときです。

## 観察しないこと {#what-it-does-not-observe}

- 利用者が PC の前にいるか
- PC で何をしているか（ウィンドウ、キーボード、マウス）
- 画面に何が映っているか

もともとは、利用者が何をしているかを Windows API のイベントフックで大まかにつかみ、詳しいことはスクリーンショットを AI に見せて知る、という考えでした。これは作っていません。クラウドの AI では、デスクトップのスクリーンショットが PC の外に出ます。ローカルの AI では、画面を読めるモデルを、作業の間ずっとメモリに置くことになります。詳しくは[課題](../open-problems.md#security)に書いています。

## 新しい観察を足す {#adding-a-new-source}

技術的な手間は、それほど多くありません。

1. 出来事に気づき、`MemoryKeeper.AddObservation(source, text, created)` を呼ぶ部品を書く。[`ActionObserver.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/ActionObserver.cs) がいちばん短い例です。
2. [`MemorySource`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/MemorySource.cs) に値を足す。この値で分けている所にも、それぞれ書き足します。保存の形を決める `MemoryRow.cs`、[重要度](./memory.md#importance)を付けるときの例を選ぶ `ImportancePrompt.cs`、AI に何の記憶だと伝えるかを決める `MemoryLines.cs` です。`memories` の表もこの値を検査しているので、データベースの版を 1 つ上げて、表を作り直します。内省を足した版 7 が、[`MemoryDatabaseSchema.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Memory/Sqlite/Src/MemoryDatabaseSchema.cs) に、同じことをした例として残っています。どれかが抜けても、コンソールに警告が出るだけです。
3. [`EntryPoint.Living.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/EntryPoint.Living.cs) でつなぐ。

ここから先は、ほかの観察と同じように、点が付き、思い出され、内省され、反応のきっかけになります。1 件ごとに、重要度のために少なくとも 1 回 AI に頼むので、1 日に何件になるかを考えておいてください。

## コードの場所 {#where-to-look}

仕様: [memory-stream](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/memory-stream/spec.md)
