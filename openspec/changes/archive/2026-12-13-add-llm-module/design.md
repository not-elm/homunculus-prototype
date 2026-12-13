# Design

## Context

動機と範囲は `proposal.md`、満たすべき振る舞いは `specs/language-model/spec.md` にある。ここでは、作り方に効く事実だけを書く。

- アセンブリの分け方は、`Hmcs.Memory` と `Hmcs.Memory.Sqlite` で決めた形（約束と実装を分け、実装を知るのは `Hmcs.App` だけ）にそろえる。
- 使う側はまだ 1 つもない。製品の配布もしていない。
- 配布先は Windows と macOS。今のプレイヤーは Mono で動く。
- OpenAI の API の形は、公式の定義（`openai/openai-openapi` の `openapi.yaml` 2.3.0）と、公式の Structured Outputs の説明で確かめた。
- 起動中の Unity エディター（Mono 6.13）で、PC の中の偽のサーバーを相手に、`HttpClient` の動きを測った。

| 確かめたこと | 結果 |
|---|---|
| 300 ミリ秒ごとに送られる部分 | 届くたびに読める |
| 応答の始まりを待つ間の取り消し | `CancellationToken` だけで、すぐ終わる |
| 本文が止まっている間の取り消し | `CancellationToken` は**効かない**。応答を `Dispose` すると、すぐ終わる |
| 終わりの知らせがないまま切れた接続 | 少しずつ届く本文では `WebException` になる。長さ（`Content-Length`）が決まっている本文では**エラーにならず**、そこで終わったことになる。届いた長さを比べて見つける |
| つながる途中の取り消し | `CancellationToken` だけで、すぐ終わる |
| 終わりまで読まずに閉じる操作 | 待たされず、接続先の側もすぐ閉じたと分かる |
| 同時につなげる数 | 初めは 2。`HttpClientHandler.MaxConnectionsPerServer` は `NotImplementedException`。`ServicePoint.ConnectionLimit` を 16 にすると、8 つが同時に届く |

## Goals / Non-Goals

**Goals:**

- 計画、会話、記憶のモジュールが OpenAI に依存しないことを、コンパイラに確かめさせる。
- 文章と埋め込みを、あとで別々の会社に移せるようにする。
- 取り消しと時間切れを、Mono でも確実に効かせる。

**Non-Goals:**

- どの会社にも使える、共通の HTTP の土台を作ること。2 社目を足すときに、重なる所を見てから決める。
- JSON の答えを C# の型に変えること。最初の使う側ができてから、その側で決める。
- OpenAI の機能をすべて使えるようにすること。

## Decisions

### 1. OpenAI を呼ぶ部分は自分で書く

使うのは `POST /v1/responses` と `POST /v1/embeddings` の 2 つだけなので、`HttpClient` と `Newtonsoft.Json` の上に小さく書く。

採らなかった案:

- **`com.openai.unity` 8.8.9。** 実行時のコードが約 29,800 行あり、音声や WebSocket の部品も付いてくる。失敗したときの例外の文に、送った本文がそのまま入る作りになっている（コードを読んで確かめた。動かしてはいない）。プロンプトをログに出さない、という決まりを守りにくい。
- **OpenAI 公式の .NET SDK 2.15.0。** Unity 用の配布がなく、依存する DLL を手で集めて、版を合わせ続けることになる。
- **`UnityWebRequest`。** 少しずつ受け取るには、受信の部品を自分で作る必要がある。呼び出しもメインスレッドに限られる。

### 2. アセンブリを、約束と実装の 2 つに分ける

```
              Hmcs.App  (creates the connection, later)
               |     |
               |     +-------------+
               v                   v
           Hmcs.Llm  <-----  Hmcs.Llm.OpenAI -----> Newtonsoft.Json
               ^
               |
  Planning, Conversation, Memory ... (later)
```

| アセンブリ | 置き場所（`Assets/Scripts/` から） | 公開する型 | 参照 |
|---|---|---|---|
| `Hmcs.Llm` | `Llm/Src/` | `ILanguageModel`、`IEmbeddingModel`、`LanguageModelRequest`、`ChatMessage`、`ChatRole`、`JsonAnswerFormat`、`LanguageModelAnswer`、`EmbeddingResult`、`TokenUsage`、`LlmException`、`LlmFailureKind` | `UniTask` |
| `Hmcs.Llm.OpenAI` | `Llm/OpenAI/Src/` | `OpenAIConnection` だけ | `Hmcs.Llm`、`UniTask`、`Newtonsoft.Json` |

- `rootNamespace` は、ほかの asmdef と同じ `Hmcs` にする。
- `Llm` や `OpenAI` という名前の型は作らない。名前空間の最後の部分と同じ名前になり、コンパイルエラー（CS0118）の元になる。
- `Newtonsoft.Json` は、`Packages/manifest.json` に直接の依存として書く。今は開発用の `com.unity.pipeline` に付いてきているだけなので、それを外すとコンパイルできなくなる。
- `Newtonsoft.Json` の型は、`Hmcs.Llm` の公開するメンバーに出さない。

### 3. 文章と埋め込みの約束を分ける

```csharp
public interface ILanguageModel
{
    UniTask<LanguageModelAnswer> GenerateJsonAsync(
        LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken);

    UniTask<LanguageModelAnswer> StreamTextAsync(
        LanguageModelRequest request, Action<string> onText, CancellationToken cancellationToken);
}

public interface IEmbeddingModel
{
    UniTask<EmbeddingResult> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
}
```

| 型 | 中身 |
|---|---|
| `LanguageModelRequest` | 指示の文と、`ChatMessage` の並び。並びは作るときに写し取り、あとから変わらない |
| `ChatMessage` | 話し手（`ChatRole.User` か `ChatRole.Assistant`）と文 |
| `JsonAnswerFormat` | 形の名前と、JSON Schema の文字列。名前の決まりは作るときに確かめる |
| `LanguageModelAnswer` | 全文（JSON のときは JSON の文）と `TokenUsage` |
| `EmbeddingResult` | 文章と同じ順番の `float[]` の並びと `TokenUsage` |

- 1 つの `ILanguageModel` は、接続とモデルの名前の組である。「会話用」「計画用」のような用途の一覧は作らない。`Hmcs.App` が、使う所ごとにモデルを選んで渡す。
- 少しずつ届く文章は、`Action<string>` で渡す。
- JSON Schema も JSON の答えも、文字列で受け渡す。

採らなかった案:

- **`IUniTaskAsyncEnumerable<string>` で文章を返す。** 終わったあとの全文とトークン数を返す場所がなくなる。
- **2 つの約束を 1 つにまとめる。** 会話だけを、埋め込みのない会社に移すことができなくなる。
- **JSON を `JObject` で受け渡す。** 約束に外の部品の型が出て、使う側もその部品に依存する。

### 4. `OpenAIConnection` が接続の持ち主になる

```csharp
public sealed class OpenAIConnection : IDisposable
{
    public OpenAIConnection(string apiKey);
    public ILanguageModel CreateLanguageModel(string modelName);
    public IEmbeddingModel CreateEmbeddingModel(string modelName, int dimensions);
    public void Dispose();
}
```

- `HttpClient` を 1 つだけ持ち、作ったモデルのすべてで使い回す。
- `Dispose` は、途中の頼みを取り消してから `HttpClient` を閉じる。`ILanguageModel` と `IEmbeddingModel` に閉じる操作は入れない。借りて使うモジュールが、ほかのモジュールの接続を閉じられないようにするためである。
- API キーは、見える ASCII 文字だけでできているかを先に確かめる。Mono の `HttpClient` は、改行や日本語を含むキーもエラーにせず、そのままヘッダーに入れることを確かめた。貼り付けの誤りに気付けず、改行の後ろが別のヘッダーとして送られるおそれもある。
- 接続先の URL と、待つ時間の上限を変えられるコンストラクターは `internal` にし、テストだけで使う。
- `AllowAutoRedirect` を切る。API キーを、知らない接続先に送らないためである。
- `ServicePoint.ConnectionLimit` を、頼むたびに 16 にする。仕様は、同時に 8 つまで待たせないことを求めている。接続を作るときに 1 回だけ設定しても、100 秒ほど使わないでいると 2 に戻ることを確かめた。

### 5. JSON の答えも、少しずつ受け取って組み立てる

文章も JSON の答えも、`stream: true` で頼む。JSON のときは、届いた部分をつなぎ、最後にまとめて返す。公式の説明は、JSON の形を指定した答えを少しずつ受け取ることを認めている。

- 読み方が 1 通りになる。まとめて受け取る形だと、答えと失敗の読み方をもう 1 組作ることになる。
- 長い計画の答えでも、届いている間は時間切れにならない。まとめて受け取る形だと、作り終わるまで何も届かないので、120 秒の上限にかかることがある。

届いた知らせは、次のように扱う。

| 知らせ | 扱い |
|---|---|
| `response.output_item.added` | `phase` が `commentary` の発言なら、その番号を覚えて、以後の文章を捨てる |
| `response.output_text.delta` | 文章の部分として渡す |
| `response.refusal.delta` | 断られたと覚える。断りの文は、エラーに入れない |
| `response.completed` | トークン数を読んで終える。断られていたか、文章が空なら、使えない答えにする |
| `response.incomplete` | トークン数を読み、使えない答えにする |
| `response.failed`、`error` | 6 の表で種類を決める |
| ほか | 読み飛ばす。届いたことは、時間の数え直しに使う |

終わりの知らせを読んだら、接続が閉じるのを待たずに終える。終わりの知らせがないまま本文が尽きたら、待てば直る失敗にする。知らせが JSON として読めなければ、使えない答えにする。

トークン数が欠けているか、数として読めないときは、使った量を 0 ではなく `null`（分からない）にする。

`store` は、毎回 `false` を送る。書かないと、OpenAI は既定でやり取りを 30 日以上保存する。

### 6. 失敗を 4 種類に分け、接続先の説明の文は使わない

```csharp
public sealed class LlmException : Exception
{
    public LlmFailureKind Kind { get; }
    public TimeSpan? RetryAfter { get; }
    public TokenUsage Usage { get; }
}
```

| 種類 | 当てはまるもの |
|---|---|
| `Temporary`（待てば直る） | つながらない、途中で切れた、時間切れ、3xx、408、409、5xx、下の行に当てはまらない 429。届いている途中の `server_error`、`rate_limit_exceeded`、`server_is_overloaded`、`slow_down` |
| `NeedsUserAction`（利用者の手当てが要る） | 401、403、404。状態コードによらず、`insufficient_quota`、`credit_balance_exhausted`、`billing_not_active` と、名前が `_spend_limit_exceeded` か `_usage_limit_exceeded` で終わるもの |
| `InvalidRequest`（頼み方の誤り） | そのほかの 4xx。届いている途中の `invalid_prompt` |
| `UnusableAnswer`（使えない答え） | 断られた、途中で終わった、空、JSON として読めない、埋め込みの数か長さが違う。届いている途中の、どれにも当てはまらない失敗 |

- 届いている途中の知らない失敗は、待てば直るとは言えないので、`UnusableAnswer` にする。
- 例外の文には、種類、状態コード、`code`、`param` だけを入れる。`code` と `param` は、英数字と `_ . [ ] -` だけの 100 文字以下のときに限る。
- 接続先の `message` は、例外にもログにも入れない。API キーの一部や、頼んだ文章が入ることがある。
- `JsonReaderException` は `InnerException` に入れない。読めなかった文字と項目の名前が、例外の文に出ることを確かめた。通信の例外は、原因を調べるために入れる。
- このモジュールは、ログを書かない。何を知らせるかは、呼ぶ側が決める。

引数の誤りは `ArgumentException`、メインスレッドの外からの呼び出しは `InvalidOperationException`、閉じたあとの呼び出しは `ObjectDisposedException`、取り消しは `OperationCanceledException` にする。`Hmcs.Memory` と同じ分け方である。

- 別の案: 種類ごとに例外の型を分ける。呼ぶ側は種類で動きを変えるだけなので、`Kind` を見れば足りる。

### 7. 通信と読み取りはメインスレッドの外で行い、文章はメインスレッドで渡す

```
main thread                     worker thread
-----------                     -------------
check thread, state, args
start  ----------------------->  build JSON, send, read events
onText(piece) <---- queue -----  enqueue piece
return answer <----------------  terminal event
```

- 届いた部分は `ConcurrentQueue` に入れる。メインスレッドは、受信が終わるまで 1 フレームに 1 回、たまっている部分をすべて取り出して渡す。1 フレームに 1 個ずつにはならない。
- `onText` が投げた例外は、受信を打ち切ってから、そのまま呼んだ側に返す。
- 取り消されたあとは、たまっている部分が残っていても渡さない。

採らなかった案:

- **UniTask の `Channel` で渡す。** 書く側と待つ側のスレッドが違うと、待ち直す瞬間に知らせがぶつかることがある。2,000 個の受け渡しを繰り返すと、`Channel` の中で `InvalidOperationException` が出ることを確かめた。
- **メインスレッドで 1 行ずつ `await` して読む。** 続きが次のフレームに回るので、細かく届く文章ほど遅れがたまる。
- **`UniTask.Post` で `onText` を呼ぶ。** `onText` の例外が呼んだ側に届かない。

### 8. 取り消し、時間切れ、閉じる操作は、応答を捨てて止める

Mono では、本文を読んでいる間の `CancellationToken` が効かない。そこで、次の 3 つを 1 つの `CancellationTokenSource` にまとめ、取り消されたら応答を `Dispose` する。

| 止めた理由 | 結果 |
|---|---|
| 呼ぶ側の取り消し | `OperationCanceledException` |
| 接続の `Dispose` | `OperationCanceledException` |
| 120 秒のあいだ何も届かない | `LlmException`（`Temporary`） |

- 120 秒は、`CancelAfter` を、何か届くたびに掛け直して数える。500 ミリ秒の上限で試し、300 ミリ秒ごとに届く応答は最後まで読め、止まった応答は約 500 ミリ秒で終わることを確かめた。
- 応答を捨てると、読んでいる側には `WebException`、`IOException`、`ObjectDisposedException` のどれかが出る。例外の型ではなく、どの理由で止めたかを見て結果を決める。理由が重なったら、上の表の順で決める。
- `HttpClient.Timeout` は無期限にする。全体の時間を数えるので、長い答えを途中で切ってしまう。

### 9. JSON は、日付に変えずに読む

`Newtonsoft.Json` は、日付の形をした文字列を、既定で日付に変えて読む。`2026-12-13T09:00:00+09:00` という文章が `12/13/2026 09:00:00` に変わることを確かめた。計画の答えや会話で起きうるので、受け取る JSON はすべて `DateParseHandling.None` で読む。読む所は 1 か所にまとめる。

読み書きには `JObject` などの木の型を使い、自分の型への自動の変換は使わない。IL2CPP で使われないコードが消されても、壊れにくい。

### 10. テストは、PC の中の偽のサーバーを相手にする

- `Hmcs.Llm.Tests.Player` に、`127.0.0.1` で待つ小さな偽のサーバーを置く。送る部分と間隔を決められ、届いた頼みを記録する。`Hmcs.Llm.Tests.Editor` は、このアセンブリを参照して同じものを使う。
- フレームの進みに関わるシナリオ（画面を止めない、300 個の部分、同時の頼み、止まっている間の取り消しと時間切れ）は `Tests/Player` に、ほかは `Tests/Editor` に置く。
- `Hmcs.Llm.OpenAI` の `AssemblyInfo.cs` で、2 つのテストのアセンブリに `InternalsVisibleTo` を付ける。URL と時間の上限を変える `internal` のコンストラクターを使うためである。
- 本物の OpenAI を使う確認は、自動のテストに入れない。API キーと料金が要るためである。実装の最後に利用者に聞き、行わないと決めた（2026-12-13）。**本物の OpenAI では未確認**である。

別の案: 偽の `HttpMessageHandler` を使う。速いが、この設計でいちばん壊れやすい、取り消しと接続の数を確かめられない。

## Risks / Trade-offs

- [OpenAI の API が変わると、自分で直すことになる] → 使う入口は 2 つで、知らない知らせは読み飛ばす。直す所は `Hmcs.Llm.OpenAI` の中に収まる。
- [モデルが長く考えている間、120 秒以上何も届かないかもしれない] → 公式の定義からは分からず、本物の OpenAI でも測っていない。使い始めて足りなければ、定数を 1 つ変える。
- [頼んだ文章は、`store: false` でも OpenAI に送られる] → 利用者への説明は、API キーを入力する画面を作るときに行う。
- [取り消しても、OpenAI の側では料金がかかることがある] → 取り消したときは、使った量も分からない。利用量の集計を作るときに扱う。
- [埋め込みは、一度に 2,048 個、合わせて 30 万トークンまでしか頼めない] → 分けて送る仕組みは作らない。超えると頼み方の誤りになる。記憶を作るときに、1 回の数を決める。
- [`onText` の処理に時間がかかると、その間は画面が止まる] → 渡すのはメインスレッドだと、ドキュメントコメントに書く。
- [プロキシを通る環境では、同時につなげる数が 2 のままになるかもしれない] → `ServicePoint` は接続先の URL から探しているので、プロキシ用のものには効かないおそれがある。確かめていない。3 つ目からの頼みが遅れるだけで、失敗にはならない。
- [IL2CPP と macOS では、動かして確かめられない] → 手元にないので、未確認のまま残す。Windows の Mono のプレイヤーでは確かめる。

## Open Questions

- 考える深さ（`reasoning.effort`）と、答えの長さの上限を、どのモデルで指定するか。`CreateLanguageModel` に引数を足すだけで済み、約束もほかの決定も変わらないので、使うモデルを選ぶときに決める。
