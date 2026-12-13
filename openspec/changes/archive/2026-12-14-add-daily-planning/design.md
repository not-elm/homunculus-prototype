# Design

## Context

動機と範囲は `proposal.md`、満たすべき振る舞いは `specs/` の 2 つの仕様にある。ここでは、作り方に効く事実だけを書く。

- 使えるものは、ペルソナの保存（`IPersonaStore`、`MemoryDatabase`）と、AI への頼み（`ILanguageModel`）である。行動と記憶の仕組みはまだない。
- `Hmcs.Memory` と `Hmcs.Llm` は、どちらも約束と実装を分けてあり、実装を知るのは `Hmcs.App` だけにする決まりである。
- `ILanguageModel` は、失敗しても自動で送り直さない。受け取った答えの件数や値の範囲は、頼んだ側が確かめる決まりである。
- データベースの版は 1 で、版を上げるのはこの変更が初めてである。製品の配布はまだしていない。
- 元にする論文（[Generative Agents](https://ar5iv.labs.arxiv.org/html/2304.03442) の 4.3 節）は、人物の要約と前日の要約から、1 日の計画を 5〜8 個の大まかな塊で作る。起きることと寝ることは、その中の普通の予定として書かれている。

起動中の Unity エディターで、次のことを確かめた。

| 確かめたこと | 結果 |
|---|---|
| 壊れた絵文字を 1 つ含む JSON の答え | `JsonUtility` は全体を読めずに例外になる。`Newtonsoft.Json` は読め、ほかの予定も取り出せる。壊れた文字は `U+FFFD` に置き換わる |
| 開始時刻の読み取り（`HH:mm` と `H:mm`） | `09:00` と `9:00` は読める。`24:00`、`9時`、`09:00:00`、全角の数字、空、null は読めないと分かる |
| `RunInTransaction` の途中の失敗 | 前の行がすべて残り、次の保存もできる |
| `?1` を 2 回使う問い合わせ | 同じ値が両方に入る |
| `SemaphoreSlim` を待つ間の取り消し | `OperationCanceledException` になり、次に待っているものが入れる。続きはメインスレッドで動く |

## Goals / Non-Goals

**Goals:**

- 計画を作る部分が、SQLite にも OpenAI にも依存しないことを、コンパイラに確かめさせる。
- あとで、予定を行動に分ける処理、作り直し、記憶を足すときに、保存した計画の形を変えずに済むようにする。

**Non-Goals:**

- AI の答えの質を、コードで保証すること。できることに合わない予定を、機械的に見つけることもしない。
- 計画の部品を差し替えられるようにすること。

## Decisions

### 1. 計画の型と保存の約束は `Hmcs.Memory` に、作る処理は `Hmcs.Planning` に置く

```
                  Hmcs.App  (later)
                 /    |    \
                v     v     v
   Hmcs.Llm.OpenAI  Hmcs.Planning  Hmcs.Memory.Sqlite
            |        /        \        |
            v       v          v       v
            Hmcs.Llm            Hmcs.Memory
```

| アセンブリ | 置き場所（`Assets/Scripts/` から） | 加える型 | 参照 |
|---|---|---|---|
| `Hmcs.Memory` | `Memory/Src/` | `DailyPlan`、`PlanEntry`、`IDailyPlanStore`（公開）、`StorableText`（`internal`） | 変えない |
| `Hmcs.Memory.Sqlite` | `Memory/Sqlite/Src/` | `SqliteDailyPlanStore`、`PlanEntryRow`（`internal`） | 変えない |
| `Hmcs.Planning`（新規） | `Planning/Src/` | `DailyPlanner`（公開）、`DailyPlanPrompt`、`DailyPlanAnswer`（`internal`） | `Hmcs.Memory`、`Hmcs.Llm`、`UniTask`、`Newtonsoft.Json` |

- `rootNamespace` は、ほかの asmdef と同じ `Hmcs` にする。
- `DailyPlanner` のインターフェースは作らない。差し替えたい外の部品は、受け取る `ILanguageModel` と `IDailyPlanStore` で切り離してある。

採らなかった案:

- **計画の型と約束を `Hmcs.Planning` に置く。** `Hmcs.Memory.Sqlite` が `Hmcs.Planning` を参照し、その先の `Hmcs.Llm` にもつながる。保存の部品が、AI への頼み方を知ることになる。
- **`Hmcs.Planning.Sqlite` を作る。** `MemoryDatabase` の接続を使う入口（`RunAsync`）を公開することになる。

### 2. 計画は、日付と、開始時刻を持つ予定の並びにする

```csharp
public sealed class PlanEntry
{
    public PlanEntry(DateTime start, string activity);
    public DateTime Start { get; }
    public string Activity { get; }
}

public sealed class DailyPlan
{
    public DailyPlan(Guid personaId, DateTime date, IReadOnlyList<PlanEntry> entries);
    public static DateTime DateAt(DateTime localTime);
    public static DateTime EndOf(DateTime date);
    public Guid PersonaId { get; }
    public DateTime Date { get; }
    public DateTime End { get; }
    public IReadOnlyList<PlanEntry> Entries { get; }
}
```

- 時刻は、PC の現地の時刻を `DateTime` で持つ。`Kind` は `Unspecified` にそろえる。保存して読み戻しても、同じ値になるようにするためである。
- `PlanEntry.Start` は分までとし、秒以下があれば断る。保存する形も AI の答えも分までなので、読み戻したときに食い違わない。
- 午前 4 時の決まりは `DailyPlan` だけが持つ。`DateAt` がその時刻の日付を、`EndOf` がその日付の 1 日の終わりを、`End` が計画の終わりを返す。`EndOf` は、計画を作る前に、AI へ渡す範囲の終わりを知るために要る。`End` は、最後の予定の終わりと、次の計画を頼む時刻を知るために、使う側が要る。
- `DailyPlan` は、予定が 1 つ以上あること、開始時刻が重ならずに早い順に並ぶこと、どれも日付の午前 4 時から `End` の前までに始まることを、作るときに確かめる。
- `PlanEntry.Activity` は、空白だけの文と、正しく保存できない文を断る。`Persona` にある同じ検査を `StorableText` に切り出し、両方で使う。

採らなかった案:

- **予定に長さか終わりの時刻を持たせる。** 論文はこの形だが、予定の間の空きと重なりを、AI の答えのたびに直すことになる。
- **開始時刻を、時と分だけで持つ。** 次の日の 1 時の予定が、日付の 1 時と見分けられない。読む側がみな、午前 4 時の決まりを知る必要が出る。
- **計画に行動の ID を入れる。** 行動の作り方も ID の付け方も決まっていない。予定の時刻が来たときに、その時点で使える行動から選べばよい。

### 3. 保存の約束は、置き換えと「ある日までの最新」の 2 つにする

```csharp
public interface IDailyPlanStore
{
    UniTask SaveAsync(DailyPlan plan, CancellationToken cancellationToken);
    UniTask<DailyPlan> FindLatestAsync(Guid personaId, DateTime date, CancellationToken cancellationToken);
}
```

`FindLatestAsync` は、指定した日以前で、いちばん新しい計画を返す。なければ null にする。返った計画の日付が今日なら今日の計画、今日より前なら前回の計画である。計画を作る側に要る 2 つの問いに、1 回の読み込みで答えられる。PC の時計が進んでいた間に作られた、先の日付の計画があっても、それを今日の計画と取り違えない。

- 呼ぶスレッド、取り消し、例外の約束は `IPersonaStore` と同じにし、ドキュメントコメントに書く。
- 採らなかった案: `FindAsync`（その日の計画）と `FindLatestBeforeAsync`（前回の計画）に分ける。2 回読むことになり、使う側が今は 1 つしかない。

### 4. 予定 1 つを 1 行にし、版 2 で表を足す

```sql
CREATE TABLE plan_entries (
  persona_id TEXT NOT NULL,
  plan_date  TEXT NOT NULL,
  start      TEXT NOT NULL,
  activity   TEXT NOT NULL CHECK (trim(activity) <> ''),
  PRIMARY KEY (persona_id, plan_date, start)
) STRICT, WITHOUT ROWID
```

- `plan_date` は `2026-12-13`、`start` は `2026-12-14T01:00` の形にする。文字の順番が時刻の順番と同じになるので、そのまま並べ替えと比較に使える。書式には、必ず `CultureInfo.InvariantCulture` を使う。PC の言語の設定で、区切りの文字や暦が変わるのを防ぐためである。
- 計画には予定が 1 つ以上あるので、計画だけの表は作らない。
- 保存は `RunInTransaction` の中で、その日の行を消してから入れ直す。
- 読むときは、行を `DailyPlan` に組み立てる。形や決まりに合わなければ `IOException` に包む。`PersonaRow` と同じ扱いである。
- `MemoryDatabaseSchema.Migrations` の末尾に、版 1 を 2 にする要素を足す。今ある要素は変えない。
- `PlanEntryRow` のプロパティには、`PersonaRow` と同じ理由で、すべて `[Column]` を付ける。

採らなかった案:

- **1 つの計画を 1 行にし、予定を JSON で入れる。** 保存は 1 文で済むが、保存の部品が JSON を扱うことになり、中身を SQL で調べることもできない。
- **`personas` への外部キーを張る。** SQLite は、接続ごとに有効にしないと確かめない。ペルソナを消す操作もまだない。消す操作を作るときに、計画の扱いと一緒に決める。

### 5. `DailyPlanner` の操作は 1 つだけにする

```csharp
public sealed class DailyPlanner
{
    public DailyPlanner(ILanguageModel languageModel, IDailyPlanStore plans);

    public UniTask<DailyPlan> GetOrCreateAsync(
        Persona persona,
        IReadOnlyList<string> abilities,
        DateTime now,
        CancellationToken cancellationToken);
}
```

```
check thread and arguments
wait for the earlier request of the same persona
FindLatestAsync(persona, DateAt(now))
   |-- plan of today      --> return it
   |-- older plan or null --> GenerateJsonAsync --> read entries --> SaveAsync --> return
```

- 今の時刻は引数で受け取る。テストで時刻を決められ、午前 4 時の前後も確かめられる。`Kind` が `Utc` の時刻は、渡し間違いなので断る。
- 同じキャラクターの頼みは、`SemaphoreSlim` をキャラクターごとに 1 つ持って順番に通す。後の頼みは、先の頼みが保存した計画を読んで返す。先の頼みが失敗していたら、自分で AI に頼む。
- 順番待ちは `DailyPlanner` の中にあるので、1 つのデータベースに `DailyPlanner` を 2 つ作ると効かない。1 つだけ作ることを、ドキュメントコメントに書く。
- 失敗は、`ILanguageModel` の `LlmException` と、`IDailyPlanStore` の `IOException` をそのまま通す。使える予定が 1 つもないときは、`LlmFailureKind.UnusableAnswer` の `LlmException` に、使った量を付けて投げる。頼んだ側は、AI の失敗を 1 つの型で受けられる。
- ログは書かない。何を知らせるかは、呼ぶ側が決める。

採らなかった案:

- **使ったトークン数を、計画と一緒に返す。** 集計は、`ILanguageModel` を包む部品を `Hmcs.App` に置けば、どの使う側も変えずにできる。
- **先の頼みの結果を、後の頼みと分け合う。** 先の頼みが取り消されたときに、後の頼みまで取り消しになる。
- **答えが使えないときに、1 回だけ頼み直す。** LLM のモジュールで、頼み直すかは呼ぶ側が決めると決めた。ここで黙って頼み直すと、料金が倍になることに呼ぶ側が気付けない。

### 6. AI には、決まりを指示に、材料を発言に分けて渡す

指示（`LanguageModelRequest.Instructions`）には、次のことを書く。

- 渡された人物の、始まりから終わりまでの大まかな計画を立てる。
- 丸 1 日なら 5〜8 個の予定にする。残りの時間が短ければ、少なくてよい。
- 予定は「できること」だけで組み立てる。眠ることも、できることに入っていれば予定にする。
- 人物の特徴、ライフスタイル、現在の目標に合わせる。
- 前回の計画は、予定であって、そのとおりに過ごしたとは限らない。同じ計画を繰り返さない。
- 開始時刻は 24 時間表記の `HH:mm` で書く。0 時を過ぎた予定も、`01:00` のように書く。最初の予定は、始まりの時刻にする。
- することは、日本語の 1 文で書く。

材料は、1 つの利用者の発言にまとめる。項目ごとに見出しを付け、人物、日付と曜日、計画する範囲、できること、前回の計画の順に並べる。曜日は、文化の設定に頼らず、決まった 7 文字から選ぶ。

答えの形の名前は `daily_plan` とし、JSON Schema は次のものにする。

```json
{
  "type": "object",
  "properties": {
    "entries": {
      "type": "array",
      "items": {
        "type": "object",
        "properties": {
          "start_time": { "type": "string" },
          "activity": { "type": "string" }
        },
        "required": ["start_time", "activity"],
        "additionalProperties": false
      }
    }
  },
  "required": ["entries"],
  "additionalProperties": false
}
```

時刻の形と予定の数は Schema に書かない。接続先によって、守らせられる決まりが違うためである。予定が 8 個を超えても、そのまま使う。

### 7. 答えは、予定ごとに読み、長さのない予定を捨てる

1. `Newtonsoft.Json` の木の型で、`DateParseHandling.None` を指定して読む。既定のままだと、日付の形をした文が日付に変わる。
2. 予定ごとに、`start_time` を `HH:mm` か `H:mm` として読む。午前 4 時より前なら次の日、以後ならその日の時刻にする。読めない予定と、`PlanEntry` が断る予定は捨てる。壊れた文字は、読むときに `U+FFFD` へ置き換わって `PlanEntry` では見つけられないので、`U+FFFD` を含む予定もここで捨てる。
3. 開始時刻の順に並べる。同じ時刻なら、答えの順のままにする。
4. 始まりより前の開始時刻は、始まりに繰り下げて考える。次の予定の開始時刻まで長さがない予定を捨てる。同じ時刻の予定は、あとのものだけが残る。
5. 最初の予定の開始時刻を、計画の始まり（頼まれた時刻の秒以下を切り捨てたもの）にする。

4 は、予定は次の予定まで続くという 2 の決まりを、そのまま当てはめたものである。頼まれた時刻に途中だったはずの予定が、捨てられずに残る。

- 採らなかった案: 始まりより前の予定をすべて捨てる。14 時 20 分に頼んで `14:00` と丸めて答えられると、今の予定だけが消える。
- 採らなかった案: `JsonUtility` で読む。壊れた絵文字が 1 つあるだけで、答えの全体を失う。

### 8. テストは、偽の AI と本物の SQLite のファイルで行う

| 置き場所 | 確かめること |
|---|---|
| `Memory/Tests/Editor` | 計画の型の決まり、保存と読み込み、版 1 のファイルの引き継ぎ |
| `Memory/Tests/Player` | プレイヤーの中で、計画を保存して読み戻せること |
| `Planning/Tests/Editor`（新規） | 計画を作る、返す、断る、待つ、取り消す |

- 偽の AI は、`ILanguageModel` を実装した小さな型にする。受け取った頼みを覚え、答え、失敗、待たせるタイミングをテストから決める。
- `Hmcs.Planning.Tests.Editor` は、`Hmcs.Memory.Tests.Editor` の一時フォルダ、ペルソナの見本、例外の検査を使う。`Hmcs.Memory.Tests.Editor` に `InternalsVisibleTo` を付ける。`Hmcs.Llm` のテストと同じ形である。
- `Planning/Tests/Player` は作らない。フレームの進みやプレイヤーに関わる部分は、保存と LLM のモジュールのテストが受け持っている。
- 版 1 のファイルは、版 1 の表を作る SQL をテストの中に写して作る。今のコードから作ると、版 1 の表を間違って変えたことに気付けない。
- AI の答えの質は、自動のテストでは分からない。利用者の了承を得て、本物の OpenAI で試した。結果は 9 に書く。

### 9. 本物の OpenAI で試した結果

2026-12-14 に、エディターの中で、`gpt-6.2-sol` に 3 回だけ頼んだ。推論の強さは指定していない。ペルソナは架空で、8 時に起きて 23 時に寝る、冬の星座を 10 個覚えたい、という人物である。できることは 8 つ渡した。

| 頼み方 | 予定の数 | 始まり | 眠る予定 | 入力 / 出力のトークン | 時間 |
|---|---|---|---|---|---|
| 朝 8 時、前回の計画なし | 7 | 8:00 | 23:00 | 609 / 321 | 6.4 秒 |
| 次の日の朝 8 時、前の日の計画あり | 8 | 8:00 | 23:00 | 872 / 474 | 6.0 秒 |
| 夜 22 時 30 分、前回の計画なし | 4 | 22:30 | 23:00 | 609 / 187 | 2.6 秒 |

- 3 回とも、答えのすべての予定がそのまま使えた。捨てた予定も、時刻を動かした予定もない。
- 予定は、どれも渡したできることの範囲に収まり、ライフスタイルと目標に合っていた。
- 次の日の計画は、前の日に覚える予定だった星座を確かめ直す内容になった。朝の過ごし方と時刻は、前の日とよく似ている。
- 夜の計画は、眠るまでの 30 分を 5〜15 分の予定に分けた。大まかな計画としては細かいが、困らないので指示は変えない。
- 1 回ずつしか頼んでいないので、答えのばらつき、ほかのモデル、ほかのペルソナでの質は分からない。

## Risks / Trade-offs

- [AI が、できることに合わない予定や、ライフスタイルに合わない時刻を答えるかもしれない] → 本物の 3 回の試しでは起きなかった（9）。起きたときは、指示の文を直す。
- [前回の計画を、AI が本当にあったこととして扱うかもしれない] → 指示と材料の両方に、予定だったと書く。記憶ができたら、実際の出来事に替える。
- [午前 4 時の直前に頼むと、数分だけの計画のために AI を呼ぶ] → 料金は 1 回分で、ほかに害がないので、特別な扱いをしない。
- [できることやペルソナを変えても、その日は反映されない] → 仕様どおりである。作り直しを作るときに扱う。
- [午前 4 時の決まりを変えると、保存済みの計画が決まりに合わず、読めなくなる] → 変えるときは、版を上げて行を直す。
- [PC のタイムゾーンを変えると、計画の時刻が、その土地の時刻として読まれる] → 朝 9 時の予定は、移った先でも朝 9 時になる。暮らしの計画としては自然なので、そのままにする。
- [計画が増え続ける] → 1 体につき 1 日に数百バイトなので、消す仕組みは作らない。
- [macOS と IL2CPP では、動かして確かめられない] → これまでと同じく、未確認のまま残す。

## Migration Plan

版 1 のファイルは、開いたときに版 2 へ上がる。途中で失敗したら、SQLite がファイルを開く前の状態に戻す。配布していないので、版 2 を版 1 に戻す手段は用意しない。開発中のファイルを戻したいときは、ファイルを消して作り直す。
