---
title: モジュール
description: コードの分け方、それぞれのアセンブリの役割、依存の向き。
---

# モジュール

アプリは、小さなアセンブリに分かれています。支えているのは、次の 3 つの決まりです。

1. **アプリは、約束だけを知っている。** 言語モデル、埋め込み、保存先は、どれもインターフェースです。その後ろに、OpenAI、PC の中の埋め込みモデル、SQLite があります。
2. **モジュールは、自分をつながない。** 計画の部品は、誰が 1 日を回すかを知らず、記憶の部品は、誰が内省するかを知りません。すべてを作ってつなぐのは `Hmcs.App` です。
3. **拡張には、SDK だけを見せる。** 拡張が使ってよいものは、独立したパッケージに置いています。組み込みの拡張も、ほかの人の拡張とまったく同じ手順でビルドし、同じように読み込みます。

```mermaid
flowchart TB
    app["<b>Hmcs.App</b><br/>すべてを作って、つなぐ"]

    subgraph ui["画面"]
        direction LR
        menu["Menu"]
        talk["Talk"]
        planview["PlanView"]
        account["Account"]
    end

    subgraph mind["キャラクター"]
        direction LR
        living["Living"]
        planning["Planning"]
        remembering["Remembering"]
        reacting["Reacting"]
        conversation["Conversation"]
    end

    subgraph body["行動と体"]
        direction LR
        host["Actions.Host"]
        characters["Characters"]
        modshost["Mods.Host"]
    end

    subgraph sdk["SDK のパッケージ（約束だけ）"]
        direction TB
        actions["Actions"]
        llm["Llm"]
        memory["Memory"]
        mods["Mods"]
    end

    subgraph outside["約束の後ろ"]
        direction LR
        openai["Llm.OpenAI"]
        ruri["Llm.Ruri"]
        sqlite["Memory.Sqlite"]
    end

    app --> ui
    app --> mind
    app --> body
    app --> outside
    mind --> sdk
    body --> sdk
    outside --> sdk
```

図では、一部の線を省いています。下の表には、依存をすべて載せました。名前の頭の `Hmcs.` は省いています。

## SDK のパッケージ {#sdk-package}

`Packages/com.notelm.homunculus.sdk`

| アセンブリ | 中身 | 依存先 |
| --- | --- | --- |
| `Actions` | `ActionDefinition`、`IActionContext`、`ICharacterBody` | – |
| `Llm` | `ILanguageModel`、`IEmbeddingModel`、頼み、答え、失敗の種類 | – |
| `Memory` | ペルソナ、計画、発言、ログの記録と、それぞれの保存先のインターフェース | – |
| `Mods` | 拡張の目録と、利用者の拡張を置くフォルダーの名前 | – |
| `Mods.Editor` | Unity エディターで拡張をビルドする道具 | Actions、Mods |

## キャラクター {#the-character}

`Assets/Scripts`

| アセンブリ | 役割 | 依存先 |
| --- | --- | --- |
| `Living` | 1 日を回す。計画 → 分ける → 行動 → 次の予定。ログを記録し、行動を観察にする | Memory、Llm、Actions、Actions.Host、Planning、Remembering |
| `Planning` | 計画を立てる、作り直す、予定を行動に分ける | Actions、Memory、Llm、Prompting |
| `Remembering` | 記憶を足す、選び出す、会話をまとめる、考える、内省する、目標を書き換える | Memory、Llm、Prompting |
| `Reacting` | 自分から話しかけるか、計画を変えるかを決める | Memory、Llm、Prompting、Remembering |
| `Conversation` | 返事を書き、そこから何が決まるかを確かめる | Memory、Llm、Prompting、Remembering |
| `Prompting` | ペルソナ、計画、時刻を、プロンプトの文にする | Memory |

## 行動と体 {#actions-and-body}

| アセンブリ | 役割 | 依存先 |
| --- | --- | --- |
| `Actions.Host` | 行動の登録簿と、1 つずつ実行する部品 | Actions |
| `Actions.BuiltIn` | `idle` と `sleep` の中身 | Actions |
| `Characters` | 読み込んだ VRM を動かし、クリックのための当たり判定を付ける | Actions |
| `Mods.Host` | 拡張を読み込む。先に DLL、次にアセット | Actions、Mods |
| `Mods.BuiltIn` | `eat` と `think` が入った組み込みの拡張。場所は `Assets/Mods` | Actions |

## 画面 {#on-screen}

| アセンブリ | 役割 | 依存先 |
| --- | --- | --- |
| `Menu` | 右クリックのメニュー | Overlay |
| `Talk` | 吹き出しと入力欄 | Overlay |
| `PlanView` | 計画のパネルとログ | Memory、Overlay |
| `Account` | ChatGPT のパネル | Llm.OpenAI、Overlay |
| `Overlay` | キャラクターの頭と胴の横に、置く場所を見つける | – |

UI は UI Toolkit で作っています。見た目の決まりは [`DESIGN.md`](https://github.com/not-elm/homunculus-prototype/blob/main/DESIGN.md) にあります。

## 約束の後ろ {#behind-the-contracts}

| アセンブリ | 役割 | 依存先 |
| --- | --- | --- |
| `Llm.OpenAI` | ChatGPT でサインインし、Responses API とやり取りする | Llm |
| `Llm.Ruri` | 埋め込みを PC の中で計算する | Llm |
| `Memory.Sqlite` | すべてを 1 つの SQLite ファイルに保存する | Memory、Remembering |

## 決まりごと {#conventions}

- **スレッド:** 公開のメンバーは、Unity のメインスレッドで呼び、続きもメインスレッドに戻ります。HTTP、SQL、埋め込みのモデルは、その外で動かします。
- **非同期:** 時間のかかるものは `UniTask` を返し、最後の引数に `CancellationToken` を取ります。キャンセルされたら `OperationCanceledException` で終わります。
- **ログ:** 利用者や AI が書いた文、トークン、メールアドレスを、コンソールに出しません。出すのは、種類、件数、ID、フォルダーのパスなどです。アプリの画面で見るログは別のもので、データベースに保存しています。

コードを読むなら、すべてをつないでいる [`EntryPoint.Living.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/EntryPoint.Living.cs) と、1 日を回している [`DayLoop.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/DayLoop.cs) から始めるのがおすすめです。
