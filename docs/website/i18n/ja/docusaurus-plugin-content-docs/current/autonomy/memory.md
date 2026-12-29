---
title: 記憶
description: 1 件の記憶が何でできていて、役に立つ記憶をどう選び出すか。
---

# 記憶

ペルソナの記憶は、できた順に並ぶ 1 本の長いリストです。これを**記憶の流れ**と呼びます。毎回すべてを AI に送ることはできないので、今に関わる少しだけを選び出します。

## 記憶の中身 {#what-a-memory-consists-of}

| 項目 | 意味 |
| --- | --- |
| 種類 | **観察**（起きたこと）、**考え**（行動の間に考えたこと）、**内省**（気づいたこと） |
| 文 | ふつうの言葉で 1〜3 文 |
| 作った時刻 | それが起きたとき |
| 最後に使った時刻 | 最後に選び出されたとき |
| 重要度 | 1〜10。AI が付ける |
| 埋め込み | 文の意味を表す 256 個の数。PC の中で計算する |

文を先に保存します。重要度と埋め込みは後から付け、失敗したら、あとで付け直します。AI につながらなくても記憶は失われませんが、両方がそろうまでは選び出せません。付けるのは古い記憶からで、失敗するとそこで止まります。どうしても点を付けられない記憶が 1 つあると、それより新しい記憶は、すべて待つことになります。

### 重要度 {#importance}

AI が、キャラクターから見た重要度を付けます。両端の例を見せています。

| 対象 | 1 の例 | 10 の例 |
| --- | --- | --- |
| 行動 | 歯をみがく、ベッドを整える | 別れ、合格 |
| 会話 | 朝のあいさつ | 別れ話、けんか |
| 考えと内省 | 「朝の散歩は気持ちがいい」 | 「自分がいちばん大事にしているのは、利用者と過ごす時間だ」 |

ふだんの行動は、1 か 2 になります。

## 記憶の取り出し {#retrieval}

問い（どんな文でもよい）に対して、それぞれの記憶に 3 つの点を付けます。

| 点 | 計算 |
| --- | --- |
| 新しさ | 0.995 の、最後に使ってからの時間（単位は 1 時間）乗 |
| 重要度 | 付けた点 |
| 関わりの深さ | 問いと記憶の、埋め込みのコサイン類似度 |

3 つの点を、候補の中で 0〜1 にそろえてから足し、合計の高い順に選びます。論文の式と同じで、ゲーム内の時間の代わりに現実の時間を使います。選んだ記憶は、今使ったことになります。よく思い出すことは、思い出しやすいままになります。

:::note 論文の公開コードは、本文と違います
公開されているコードは、時間を測る代わりに最後に使った順番を使い、いちばん最近使った記憶の新しさが最も低くなる向きに計算しています。重みも、新しさ 0.5、関わりの深さ 3、重要度 2 です。このプロトタイプは、本文に従っています。
:::

### 使う場面と問い {#who-asks-what}

| 場面 | 問い | 件数 |
| --- | --- | --- |
| 返事 | (1) 関係のまとめ、(2) 最後の 4 つの発言 | 15 件ずつ |
| 反応 | (1) 関係のまとめ、(2) 反応のきっかけ | 15 件ずつ |
| 考え | 題材 | 15 件 |
| 内省 | 自分に立てた 3 つの問い | 15 件ずつ |
| 目標の書き換え | 今の目標 | 15 件 |
| 関係のまとめ | 「利用者」 | 50 件 |

選んだ記憶は、起きた順に並べ、日付、時刻、種類を付けて AI に渡します。日付は大事です。このキャラクターは何か月も暮らすかもしれず、日付がないと、先月のことを今のことのように話してしまいます。

### 関係のまとめ {#the-relationship-summary}

利用者とキャラクターの関係を、キャラクターの側から 2〜3 文で書いたものです。会話が記憶になるたびに、裏で書き直します。使うのは記憶を選び出す問いとしてだけで、返事を書く AI には見せません。

副作用が 1 つあります。このとき選んだ 50 件も、今使ったことになります。記憶が 50 件を超えるまでは、まとめのたびに、新しさの差がなくなります。

## 埋め込み {#embeddings}

埋め込みは、日本語向けの小さなモデル [ruri-v3-30m](https://huggingface.co/cl-nagoya/ruri-v3-30m) を、Unity の Inference Engine で動かして、PC の中で計算します。このために文が PC の外に出ることはありません。実測の数値は [AI との接続](../architecture/ai-connection.md#embeddings)にあります。

:::caution
日本語向けのモデルです。ほかの言語で話すキャラクターにするなら、取り替えてください。
:::

## コードの場所 {#where-to-look}

| | |
| --- | --- |
| 記憶を足す | [`MemoryKeeper.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/MemoryKeeper.cs) |
| 選び出す | [`MemoryRetriever.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/MemoryRetriever.cs) |
| 関係のまとめ | [`RelationshipKeeper.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/RelationshipKeeper.cs) |
| 仕様 | [memory-stream](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/memory-stream/spec.md)、[memory-retrieval](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/memory-retrieval/spec.md)、[text-embedding](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/text-embedding/spec.md) |
