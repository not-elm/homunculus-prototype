# Design

## Context

動機と範囲は `proposal.md`、満たすべき振る舞いは `specs/character-actions/spec.md` にある。ここでは、作り方に効く事実だけを書く。

- 拡張については、次のことが決まっている（`PRODUCT.md`）。行動は、拡張が足せるものの 1 つである。拡張の宣言は、SDK が用意した型のアセットで行う。組み込みと拡張は、同じ登録簿を使う。
- SDK のパッケージ（`Packages/com.notelm.homunculus.sdk/`）には、`Hmcs.Memory` と `Hmcs.Llm` の約束がある。アプリも拡張も、同じ名前のアセンブリを参照する。
- `DailyPlanner` は、キャラクターにできることを、文の並び（`abilities`）で受け取る。予定（`PlanEntry`）は、PC の現地の時刻の開始時刻を持ち、次の予定の開始時刻まで続く。
- 時間のかかるメンバーは `UniTask` を返し、取り消されたら `OperationCanceledException` で終わる決まりである。
- コードを含む拡張は、アプリと同じ権限で動き、アプリからは止められない。

これまでに確かめたこと:

| 確かめたこと | 結果 | どこで |
|---|---|---|
| 拡張の DLL で定義した `ScriptableObject` の派生の型を、アセットから読んで、基の型のメソッドとして呼ぶ | 派生の側の実装が動く | 試作 `hmcs-mod-spike`、Windows のプレイヤー（Mono と CoreCLR） |
| 拡張の DLL の `[RuntimeInitializeOnLoadMethod]` | 呼ばれない。拡張が自分で登録する形は取れない | 同上 |
| 拡張で定義した `[Serializable]` のクラスと構造体のフィールド | 黙って落ちる。SDK で定義した型は残る | 同上 |
| `ScriptableObject.CreateInstance` で派生の型を作り、`JsonUtility.FromJsonOverwrite` で `private` の `[SerializeField]` に値を入れる | 作った直後は `null`。入れた値を、基の型のプロパティで読める | 起動中の Unity エディター（2026-12-14） |

| エディットモードのテストの中で、フレームを 3 回待つ（`UniTask.Yield`）。ほかのスレッドに移ってから、メインスレッドに戻る | どちらも進み、テストが通る | 実装の最初のタスク（2026-12-14） |
| SDK と UniTask だけを入れた外のプロジェクト（`hmcs-mod-spike/sdk-check`）で、`ActionDefinition` を継いだ行動をコンパイルする | エラーなしで終わる。できた DLL は `Hmcs.Actions` を参照している | 実装のタスク 2.2（2026-12-14） |

確かめていないこと:

- macOS と IL2CPP。これまでと同じく、未確認のまま残す。

## Goals / Non-Goals

**Goals:**

- 拡張の作者が書くものを、1 つの型を継いで 1 つのメソッドを書くだけにする。
- あとで行動に渡すもの（体の口、AI への頼み、記憶）を足しても、すでにある拡張を作り直さずに済む形にする。
- 2 つの行動が重なって動かないことを、実行の部品 1 か所で守る。

**Non-Goals:**

- 行儀の悪い行動からアプリを守ること。止まらない行動を打ち切ることも、行動の中の重い処理を別のスレッドに逃がすこともしない。
- 行動の並びを実行すること。次に何をするかは、実行を頼む側（あとで作る、1 日を回す部分）が決める。

## Decisions

### 1. 定義の型は SDK に、登録簿と実行はアプリに置く

```
        Hmcs.App  (later)
            |
            v
     Hmcs.Actions.Host          MOD code (later)
            |                       |
            v                       v
        Hmcs.Actions  <-------------+
```

| アセンブリ | 置き場所 | 加える型 | 参照 |
|---|---|---|---|
| `Hmcs.Actions`（新規） | `Packages/com.notelm.homunculus.sdk/Runtime/Actions/` | `ActionDefinition`、`IActionContext`（公開） | `UniTask` |
| `Hmcs.Actions.Host`（新規） | `Assets/Scripts/Actions/Host/Src/` | `ActionRegistry`、`ActionRunner`、`ActionResult`、`ActionOutcome`（公開）、`ActionContext`（`internal`） | `Hmcs.Actions`、`UniTask` |
| `Hmcs.Actions.Tests.Editor`（新規） | `Assets/Scripts/Actions/Tests/Editor/` | テストと、テスト用の行動 | `Hmcs.Actions`、`Hmcs.Actions.Host`、`Hmcs.Memory.Tests.Editor`、`UniTask`、テストの部品 |

- `rootNamespace` は、ほかの asmdef と同じ `Hmcs` にする。名前空間は `Hmcs.Actions` と `Hmcs.Actions.Host` になる。
- 登録簿と実行は、拡張に見せない。拡張の行動を登録するのは、あとで作る読み込みの部品である。拡張が自分で登録する形は、試作で取れないと分かっている。
- `ActionRegistry` と `ActionRunner` のインターフェースは作らない。差し替える予定がない。
- `Hmcs.Memory.Tests.Editor` の `AsyncAssert` を使う。そのために、`Hmcs.Memory.Tests.Editor` の `AssemblyInfo.cs` に `InternalsVisibleTo` を 1 行足す。`Hmcs.Planning.Tests.Editor` と同じ形である。

採らなかった案:

- **登録簿も SDK に置く。** 拡張のコードが、ほかの行動を探したり、自分で登録したりできる。今は使い道がなく、公開すると変えにくい。要るようになったら、読むだけの約束を SDK に足す。
- **`Hmcs.Planning` に入れる。** 行動の実行は AI を呼ばない。計画の部品が、実行の状態まで持つことになる。

### 2. 行動は、`ScriptableObject` を継いだ型にし、することを 1 つのメソッドで書く

```csharp
public abstract class ActionDefinition : ScriptableObject
{
    public string Id { get; }
    public string Description { get; }
    public abstract UniTask RunAsync(IActionContext context, CancellationToken cancellationToken);
}
```

- `Id` と `Description` は、`private` の `[SerializeField]` を読むだけのプロパティにする。値は、アセットに入れる。
- `Description` は、キャラクターにできることを書いた 1 つの文である。`DailyPlanner` の `abilities` に、そのまま渡せる。
- `RunAsync` は、メインスレッドで呼ばれる。行動が自分で終わるなら、そこで返る。取り消しを受けたら、片付けて、`OperationCanceledException` で終わるか、そのまま返る。
- 1 つのアセットを、何度も実行する。実行のたびに変わる値は、フィールドではなく、`RunAsync` の中のローカル変数に置く。この決まりを `///` に書く。
- 型は `abstract` にする。この変更の SDK には、そのままアセットにできる行動の型がない。コードなしで作れる型（アニメーションを再生する行動）は、体の口と一緒に足す。

採らなかった案:

- **行動をインターフェース（`IAction`）にし、定義のアセットが実行用のオブジェクトを作る。** 実行ごとの状態を置く場所はできるが、作者が書く型が 2 つになる。状態は `async` のメソッドのローカル変数で足りる。
- **識別子と説明を、`abstract` のプロパティにする。** コードに書くことになり、コードなしの行動で、アセットごとに変えられない。
- **することを、文字列のコマンドやデータで表す。** 小道具や外部サービスを使う行動を表せない。

### 3. 行動に渡すものは、アプリだけが実装するインターフェースにまとめる

```csharp
public interface IActionContext
{
    DateTime EndsAt { get; }
}
```

- 今あるのは、持ち時間の終わり（`EndsAt`。PC の現地の時刻）だけである。行動は、残りの時間に合わせて、することを決められる。
- 拡張は、このインターフェースを呼ぶだけで、実装しない。アプリがメンバーを足しても、すでにある拡張は動く。この決まりを `///` に書く。
- 体の口、予定の文、ペルソナ、AI への頼みは、使う部品を作る変更で足す。今は使う側がないので、入れない。
- 引数を今から取っておくのは、あとで `RunAsync` の引数を増やすと、すべての拡張が作り直しになるからである。

### 4. 識別子の決まりは、登録のときに確かめる

- 決まり: 英小文字、数字、`-`、`_`、`.` だけの 1〜64 文字で、英小文字か数字で始まる（`\A[a-z0-9][a-z0-9._-]{0,63}\z`）。
- 理由: 識別子は、あとで、AI の答えの中に書かれ、記録にも残る。AI が写し間違えにくく、大文字と小文字や全角と半角の違いで食い違わない形に絞る。
- 説明は、空と空白だけを断る。長さは絞らない。
- アセットの値は Inspector で入れるので、型の中では確かめられない。登録簿が、入口で確かめる。
- 断るときは `ArgumentException` にし、どの識別子のどこが合わないかを文に書く。

### 5. 登録簿は、登録した順の一覧と、識別子の表を持つ

| メンバー | 振る舞い |
|---|---|
| `Register(ActionDefinition action)` | 決まりに合えば、一覧の最後に足す。`null` と、破棄されたアセットは `ArgumentNullException`。決まりに合わない値と、同じ識別子は `ArgumentException` |
| `TryFind(string id, out ActionDefinition action)` | 見つかれば `true`。`null` や登録のない識別子は `false` |
| `All` | 登録した順の、読むだけの一覧 |

- どのメンバーも、メインスレッドから呼ぶ。外から呼ぶと `InvalidOperationException` になる。`DailyPlanner` と同じ決まりである。
- 同じ識別子は、先に登録したものが勝つ。アプリは、組み込みを先に、拡張をあとに登録する。
- 登録の取り消しは作らない。拡張を外す仕組みを作るときに足す。

### 6. 実行は 1 つずつで、終わり方を値で返す

```csharp
public sealed class ActionRunner
{
    public ActionRunner(Func<DateTime> clock);
    public bool IsRunning { get; }
    public UniTask<ActionResult> RunAsync(
        ActionDefinition action, DateTime endsAt, CancellationToken cancellationToken);
}
```

| 起きたこと | 結果 |
|---|---|
| 行動が自分で終わった | `ActionOutcome.Completed` |
| 始める前から、持ち時間が過ぎていた | 行動を呼ばずに `ActionOutcome.TimeLimitReached` |
| 持ち時間が来た | 行動に取り消しを伝え、終わるのを待って `ActionOutcome.TimeLimitReached`。行動がどう終わったかは問わない |
| 頼んだ側が取り消した | 行動に取り消しを伝え、終わるのを待って `OperationCanceledException`。行動がどう終わったかは問わない |
| 行動が例外で終わった | `ActionOutcome.Failed` と、`ActionResult.Error` にその例外 |
| 取り消しを伝えていないのに、行動が `OperationCanceledException` で終わった | `ActionOutcome.Failed` |
| 実行中に、もう 1 つ頼まれた | `InvalidOperationException`。実行中のものは続く |
| 引数が合わない、メインスレッドの外 | `ArgumentException` の仲間か `InvalidOperationException`。行動は呼ばない |

- 行動に渡す取り消しは、頼んだ側の取り消しと、持ち時間の両方で発火する 1 つにする。行動は、どちらで止められたかを知らなくてよい。
- 行動の例外は、値で返す。拡張のコードの失敗は、起こりうることとして、頼んだ側が続きを決める。ログは、頼んだ側が書く。実行の部品は書かない。
- 行動が終わったあと、メインスレッドに戻ってから結果を返す。行動がほかのスレッドで終わっても、頼んだ側の続きはメインスレッドで動く。
- 持ち時間が来たことは、毎フレーム、時計を読んで確かめる。タイマーに頼らないので、PC がスリープから戻ったときも、次のフレームで気づく。
- 時計は、作るときに `Func<DateTime>` で受け取る。アプリは `() => DateTime.Now` を渡し、テストは手で進める時計を渡す。
- `endsAt` は、`Kind` が `Utc` なら断る。`DailyPlanner` の `now` と同じ決まりである。
- 行動の並びは受け取らない。1 つ終わるたびに次を決めるのは、頼む側の仕事である。
- `ActionResult` の決まった結果は、静的なフィールドに置かず、読むたびに作る。静的なフィールドに置くと、Unity の解析が警告（UAL0010、UAL0013）を出す。`DailyPlanPrompt.AnswerFormat` と同じ形である。

採らなかった案:

- **終わり方をすべて例外で表す。** 持ち時間が来ることは、毎回起きる普通の終わり方である。
- **取り消しも値（`Stopped`）で返す。** 取り消されたら `OperationCanceledException` で終わる、という全体の決まりから外れる。
- **実行中に頼まれたら、順番を待つ。** 頼む側が、今の行動を止めるか待つかを決められなくなる。
- **取り消しを伝えたら、行動の終わりを待たずに返す。** 止まりきっていない行動と、次の行動が重なって動く。

### 7. SDK の版を 0.2.0 に上げる

- 公開の型が増えるので、2 番目の数字を上げる。
- まだ配っていないので、上げなくても困る人はいない。それでも上げるのは、あとで拡張とアプリの版を突き合わせるときに、型が増えたことを版で分かるようにしておくためである。
- 版を上げる決まりそのものは、`add-sdk-package` の Open Questions のままである。

### 8. テストは、テスト用の行動と、手で進める時計で行う

| 置き場所 | 確かめること |
|---|---|
| `Actions/Tests/Editor`（新規） | 登録、探す、断る、実行、持ち時間、取り消し、失敗、同時の頼み |
| 外のプロジェクト `hmcs-mod-spike/sdk-check` | SDK と UniTask だけで、行動を定義するコードがコンパイルできること |

- テスト用の行動は、`ActionDefinition` を継いだ小さな型にする。始まった回数、受け取った `EndsAt`、取り消しが伝わったかを覚え、終わるタイミングと終わり方をテストから決める。
- テスト用の行動の識別子と説明は、`JsonUtility.FromJsonOverwrite` で入れる。作ったアセットは、テストの終わりに破棄する。
- 時計は、テストが持つ変数を返す。変数を進めてから、フレームを 1 つ以上待って、結果を見る。
- `Actions/Tests/Player` は作らない。エディットモードのテストでフレームを待てることを、実装の最初に確かめた。

## Risks / Trade-offs

- [取り消しを聞かない行動があると、実行が終わらず、次の行動に進めない] → この変更では待ち続ける。コードを含む拡張はアプリから止められない、という決まりのとおりである。打ち切るかどうかは、拡張の読み込みを作るときに決める。
- [行動が `RunAsync` の中でメインスレッドを長く止めると、アプリが固まる] → 防がない。`///` に、時間のかかることを待たずにしないよう書く。
- [行動が、実行のたびに変わる値をフィールドに置くと、次の実行に残る] → `///` に書く。コードでは防げない。
- [登録したあとで、アセットが破棄されるかもしれない（拡張のアセットをまとめたファイルを閉じたとき）] → 実行の部品は、破棄されたアセットを `null` として断る。登録簿から外す仕組みは、拡張を外す仕組みと一緒に作る。
- [PC の時計やタイムゾーンを変えると、持ち時間の終わりがずれる] → 計画の時刻と同じく、PC の現地の時刻に従う。特別な扱いをしない。
- [`IActionContext` にメンバーを足すと、これを実装している型が壊れる] → 実装するのはアプリだけ、と決める。テストも、実装せずに、実行の部品を通して受け取る。
- [体の口がないので、この変更だけでは、見た目に何も起きない] → 仕様どおりである。行動の型と実行の決まりを先に固め、体の口は、再生の方法を確かめてから足す。
- [macOS と IL2CPP では、動かして確かめられない] → これまでと同じく、未確認のまま残す。

## Open Questions

- 行動が、止められた理由（持ち時間か、取り消しか）を知る必要があるか。要るようになったら、`IActionContext` に足す。
- 止まらない行動を、打ち切るかどうか。拡張の読み込みを作るときに決める。
