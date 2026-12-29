---
title: データ
description: PC に何を保存するか、データベースの表、AI に何を送るか。
---

# データ

データは、すべて PC の中の、[データの場所](../getting-started.md#where-your-data-is)に書いたフォルダーに保存します。アプリ専用のサーバーはありません。

## PC の外に出るもの {#what-leaves-the-pc}

| OpenAI に送る | 送らない |
| --- | --- |
| ペルソナ、計画、行動の説明 | 画面、ファイル、ほかのアプリのこと。今のコードは見ていない |
| 利用者とキャラクターの発言 | 埋め込みにする文。PC の中で計算する |
| 頼みのために選び出した記憶 | データベースそのもの |

:::caution 目指す形では、画面も送ることになります
[利用者を観察する](../autonomy/observation.md#observing-the-user)ようにすると、デスクトップのスクリーンショットを AI に見せることになります。その AI がクラウドにあれば、画面に映っているものが PC の外に出ます。
:::

頼みには、保存しないように求める指定（`store: false`）を付けています。その先でデータがどう扱われるかは、OpenAI の規約と、ChatGPT の設定によります。

コンソールのログには、利用者や AI が書いた文も、トークンも、メールアドレスも出しません。ただし、フォルダーのパスは出るので、Windows の利用者名が入ります。不具合の報告に付ける前に、中を確かめてください。

## ペルソナ {#persona}

ペルソナは 8 つの項目でできています。どの頼みでも、すべてを AI に渡します。

| 項目 | 例 |
| --- | --- |
| 名前 | ミナ |
| 年齢 | 20 歳。不明でもよい |
| 性別 | 男性、女性、どちらでもない、不明 |
| 一人称 | わたし |
| 生まれつきの性格 | 物静かで、こつこつ続ける |
| 今の特徴 | 星に興味がある |
| 生活習慣 | 8 時に起きて、23 時に寝る |
| 今の目標 | 冬の星座を 10 個覚える。キャラクターが[自分で書き換える](../autonomy/reflection.md#goal-revision) |

例は、初めて起動したときにアプリが作る、仮のペルソナです。編集する画面はまだありません。別の人物にするには、[`ProvisionalPersona.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/ProvisionalPersona.cs) を変えて `memory.db` のない状態で起動するか、アプリを閉じている間に、SQLite の道具で表を書き換えます。

## 表 {#tables}

`memory.db` は 1 つの SQLite ファイルです。

```mermaid
erDiagram
    personas ||--o{ plan_entries : "計画する"
    personas ||--o{ chat_utterances : "話す"
    personas ||--o{ activity_records : "ログ"
    personas ||--o{ memories : "覚える"
    personas ||--o| relationship_summaries : "利用者との関係"
    personas ||--o{ goal_revisions : "目標を変える"
    activity_records ||--o{ activity_record_details : "詳しい中身"
    memories ||--o{ reflection_evidence : "根拠"
    goal_revisions ||--o{ goal_revision_evidence : "根拠"
```

| 表 | 中身 |
| --- | --- |
| `personas` | 8 つの項目 |
| `plan_entries` | 日ごとの計画。始まる時刻と文。作り直すと、その日の行を入れ替える |
| `chat_utterances` | すべての発言。誰が、いつ言ったか |
| `activity_records`、`activity_record_details` | 計画のパネルに出るログ。利用者が読むためのもので、キャラクターは使わない |
| `memories` | [記憶の流れ](../autonomy/memory.md)。重要度、埋め込み、埋め込みのモデルの名前も入る |
| `conversation_ends`、`memory_chat_marks` | 会話の区切りと、どこまでを記憶にしたか |
| `relationship_summaries` | ペルソナごとに 1 つのまとめ |
| `reflection_evidence`、`reflection_marks` | 内省がどの記憶をもとにしたかと、どこまでの観察を数えたか |
| `goal_revisions`、`goal_revision_evidence` | 日ごとの、前の目標と新しい目標と、その理由 |

表の定義は [`MemoryDatabaseSchema.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Memory/Sqlite/Src/MemoryDatabaseSchema.cs) にあります。今は版 8 で、古い版のデータベースは、開いたときに新しくします。表を変えるときは、`Migrations` の最後に手順を足し、前の手順には触らないでください。
