# Design

## Context

動機と範囲は `proposal.md`、満たすべき振る舞いは `specs/persona-storage/spec.md` にある。ここでは、作り方に効く事実だけを書く。

- `Hmcs.Memory` は空のアセンブリである。あとで記憶（メモリーストリーム）も、同じデータベースに入れる見込みである。
- SQLite のパッケージは `com.gilzoide.sqlite-net` 1.3.3（アセンブリの名前は `Gilzoide.SqliteNet`、名前空間は `SQLite`）。
- `.claude/rules/csharp.md` が、SQL をメインスレッドで実行しないこと、非同期は `UniTask` で書き、`CancellationToken` を最後の引数に取ることを決めている。
- 前作 `desktop-homunculus2` は、今の値を JSON に、変更の履歴を SQLite に分けて書いていた。片方だけ書けたときのために、開くたびに両方を比べて直す処理が要った。今回は 1 つのデータベースだけに書くので、この処理は要らない。

## Goals / Non-Goals

**Goals:**

- `App` が、SQLite のことを知らずにペルソナを保存し、読めるようにする。
- あとで記憶の表を足すときに、接続と版の扱いを作り直さずに済むようにする。

**Non-Goals:**

- どんな表にも使える、汎用の保存の仕組み（リポジトリの抽象、インターフェース）を作ること。使う側が 1 つもないうちは、形を決められない。
- 2 つのアプリが同じファイルを同時に使うこと。データは壊れないが、片方が待たされ、5 秒を超えるとエラーになることはある。
- 暗号化と、バックアップ。

## Decisions

### 1. 型の分け方

```
 App (later)
    |
    v
 +--------------+      +----------------+      +----------------------+
 | PersonaStore | ---> | MemoryDatabase | ---> | MemoryDatabaseSchema |
 |   (public)   |      |   (internal)   |      |      (internal)      |
 +--------------+      +-------+--------+      +----------------------+
    |        \                 |
    v         \                v
 +---------+   \       one SQLiteConnection
 | Persona |    +--> PersonaRow (internal)
 +---------+
```

| 型 | 受け持つこと |
|---|---|
| `Persona`、`PersonaGender` | 項目と、値の決まり。作ったあとは変わらない |
| `PersonaStore` | ペルソナの SQL。`OpenAsync`、`SaveAsync`、`FindAsync`、`ListAsync`、`DisposeAsync` |
| `MemoryDatabase` | 接続を 1 本持ち、仕事を 1 つずつ行い、閉じる |
| `MemoryDatabaseSchema` | 版を確かめ、表を作り、古い版を上げる |
| `PersonaRow` | 表の 1 行と `Persona` の間の変換 |
| `SQLiteConnectionExtensions` | パッケージに足りない操作を補う。今は、読み取りのエラーを捨てない問い合わせ（`QueryToEnd`）だけ |

`public` にするのは `Persona`、`PersonaGender`、`PersonaStore` の 3 つだけである。`MemoryDatabase` を分けるのは、記憶の保存を足すときに、同じ接続を渡して使うためである。

公開するメンバー:

```csharp
public sealed class PersonaStore : IUniTaskAsyncDisposable
{
    public static UniTask<PersonaStore> OpenAsync(string databasePath, CancellationToken cancellationToken);
    public UniTask SaveAsync(Persona persona, CancellationToken cancellationToken);
    public UniTask<Persona> FindAsync(Guid id, CancellationToken cancellationToken);   // ないときは null
    public UniTask<IReadOnlyList<Persona>> ListAsync(CancellationToken cancellationToken);
    public UniTask DisposeAsync();
}
```

- パスは呼ぶ側が絶対パスで渡す。`PersonaStore` は `Application.persistentDataPath` を知らない。絶対パスに限るのは、SQLite が空の文や `:memory:` を、閉じると消えるデータベースとして開き、保存に成功したように見えるためである。
- `DisposeAsync` が `CancellationToken` を取らないのは、`IUniTaskAsyncDisposable` の形に合わせるためである。閉じる処理を途中でやめる意味もない。
- どのメンバーも、メインスレッドから呼ぶ。終わったあとも、メインスレッドに戻る。

### 2. 値の決まりは `Persona` のコンストラクターで確かめる

決まりに合わない `Persona` を、そもそも作れないようにする。合わないときは `ArgumentException`（またはその派生）を投げ、`ParamName` で項目を示す。値を変えるときは、新しい `Persona` を作る。

- 別の案: `SaveAsync` で確かめる。保存するまで誤りに気付けず、読んだ側も「正しい値か」を疑う必要が残るので採らない。
- 表の `CHECK` にも、同じ決まりを書く。外のツールで書き換えられた値や、将来の SQL の誤りに対する、最後の守りである。
- NUL 文字と、片方だけのサロゲート（途中で切れた絵文字など）を含む文も断る。SQLite に渡すと、NUL より後ろは黙って消え、片方だけのサロゲートは別の文字に変わり、「保存したときと同じ値で返す」を守れないためである（実装中に、実際に起きることを確かめた）。
- 文字数の上限は決めない。AI に渡す量の都合で決まるもので、今は根拠がない。

ID は `Guid` とし、作る側が `Guid.NewGuid()` で付ける。表には、小文字のハイフン付きの文字列で入れる。

### 3. 表

```sql
CREATE TABLE personas (
  seq            INTEGER PRIMARY KEY,
  id             TEXT    NOT NULL UNIQUE,
  name           TEXT    NOT NULL CHECK (trim(name) <> ''),
  age            INTEGER CHECK (age >= 0),
  gender         TEXT    NOT NULL CHECK (gender IN ('male', 'female', 'neither', 'unknown')),
  first_person   TEXT    NOT NULL CHECK (trim(first_person) <> ''),
  innate_traits  TEXT    NOT NULL,
  current_traits TEXT    NOT NULL,
  lifestyle      TEXT    NOT NULL,
  current_goal   TEXT    NOT NULL
) STRICT;
```

- **1 行が 1 体**である。キャラクターを 1 体にするか複数体にするかは `PRODUCT.md` で未定だが、どちらになっても表を変えずに済む。
- **作った順は `seq` で持つ。** 作った時刻で並べると、同じミリ秒に 2 体作ったときや、PC の時計を戻したときに順番が崩れる。作った時刻そのものは、使う所がないので持たない。
- **年齢の不詳は `NULL`** である。
- **性別は決めた語で入れる。** C# の enum の名前や番号をそのまま入れると、コードで名前を変えただけで、保存済みのデータが読めなくなる。
- `STRICT` は、列の型に合わない値を断る。

表はパッケージの `CreateTable<T>` ではなく、手で書いた SQL で作る。`CreateTable<T>` は `CHECK` と `STRICT` を書けず、型を変えると黙って列を足すので、版の管理と合わない。

`PersonaRow` のプロパティには、すべて `[Column]` を付ける。この属性は Unity の `PreserveAttribute` を継いでいるので、ビルドのときに、使われていないコードとしてプロパティが削られるのを防げる。

### 4. 上書きは `INSERT … ON CONFLICT (id) DO UPDATE` で行う

1 つの文なので、途中まで書けた状態は残らない。

- 別の案: `INSERT OR REPLACE`（パッケージの `InsertOrReplace`）。今ある行を消してから入れ直すので `seq` が変わり、一覧の順番が崩れる。あとで記憶の表が外部キーで `personas` を指すと、ペルソナを保存しただけで記憶が消えるおそれもある。採らない。

### 5. 仕事は `ConcurrentExclusiveSchedulerPair` の排他の側で 1 つずつ行う

`MemoryDatabase` は、同期の `SQLiteConnection` を 1 本持つ。開く、読む、書く、閉じるのすべてを、.NET 標準の `ConcurrentExclusiveSchedulerPair.ExclusiveScheduler` に渡し、`AsUniTask()` で `UniTask` にして返す。

起動中の Unity 6000.7 で、次を確かめた（300 個の仕事を続けて渡した）。

| 要ること | 結果 |
|---|---|
| 頼んだ順に行う | 300 個とも順番どおり |
| 同時に 2 つ行わない | 重なりは 0 回 |
| メインスレッドで行わない | メインスレッドで動いた仕事は 0 個 |
| 始める前の取り消しは、仕事を行わない | 行われず、取り消しで終わった |
| 始めたあとの取り消しは、結果を捨てない | 最後まで行われ、結果が返った |

採らなかった案:

- **`SQLiteAsyncConnection`（パッケージの非同期の接続）。** 初めの案だったが、パッケージのコードを読んで 2 つの問題が見つかった。
  - 接続をアプリ全体で共有する置き場所に入れるため、`CloseAsync` のあとに呼ぶと、エラーにならず、黙って接続を開き直す。
  - 既定の設定では錠を取らないので、トランザクションの途中に、ほかの書き込みが入り込める。
- **専用のスレッドと待ち行列を自作する。** 前作の形である。1 つで約 260 行あり、6 つのモジュールに同じものを写していた。標準の仕組みで足りる。
- **`SemaphoreSlim` と `UniTask.RunOnThreadPool`。** `SemaphoreSlim` は、待っている順に通すことを約束していない。また `RunOnThreadPool` に `CancellationToken` を渡すと、書き込みが済んだあとでも取り消しの例外を投げるので、「保存されたのに取り消しと返る」ことが起きる。

閉じる手順: 初めの `DisposeAsync` で、接続を閉じることを最後の仕事として頼み、その終わりを待つ。頼んだ順に行うので、受け付け済みの仕事はすべて先に終わる。頼んだあとの呼び出しは `ObjectDisposedException` にする。2 回目の `DisposeAsync` は、初めと同じ終わりを待つ。

### 6. 版は `PRAGMA user_version` で持つ

`MemoryDatabaseSchema` は、「版 n を n+1 にする SQL の並び」のリストを持つ。新しいファイルの版は 0 なので、表を作ることも「0 から 1 への移行」として同じ道を通す。今回の版は 1 である。

1. 接続を開き、待ち時間の上限（`BusyTimeout`）を 5 秒にする。
2. `user_version` を読む。
   - 知っている版より大きいか、負なら、何も書かずに断る。
   - 今の版と同じなら、そこで終わる。
3. 今の版より小さければ、`BEGIN IMMEDIATE` で書き込みを占有してから、`user_version` を読み直し、足りない移行を順に行って `COMMIT` する。
4. 途中で失敗したら、接続を閉じてからエラーを返す。閉じると、終わっていないトランザクションは取り消される。閉じないと、ファイルを占有したままにもなる。

先に占有するのは、初めてのファイルを同時に 2 回開くときのためである。占有せずに読んでから書こうとすると、両方が版 0 を読んだあとで互いを待つ形になり、片方がすぐに失敗する（200 組のうち 199 回起きた。占有してからは 0 回）。

SQLite では、表の作成も `user_version` の変更もトランザクションで取り消せるので、作りかけの表は残らない（手元の SQLite 3.50.4 で確かめた）。パッケージの `Execute` は 1 回に 1 つの文しか実行しないので、移行の SQL は 1 文ずつに分けて持つ。

WAL（書き込みを別のファイルにためる方式）は使わない。接続が 1 本で書き込みも少ないので利点がなく、使わなければファイルが 1 つで済む。記憶の書き込みが増えたときに見直す。

### 7. エラーの型

呼ぶ側が SQLite のパッケージを参照せずに済むように、`SQLiteException` をそのまま外へ出さない。

| 場面 | 型 |
|---|---|
| 値が決まりに合わない、保存先が絶対パスではない | `ArgumentException` とその派生 |
| データベースの版が新しい | `NotSupportedException` |
| 開けない、読めない、書けない | `IOException`（`InnerException` に元の例外） |
| 閉じたあとの呼び出し | `ObjectDisposedException` |
| 取り消し | `OperationCanceledException` |

「版が新しい」を分けるのは、利用者への案内が「アプリを更新してください」となり、ほかの失敗と違うためである。

パッケージの `Query` は、読み取り中のエラーを捨て、そこまでの行だけを返す。そのまま使うと、ほかの接続が占有しているときや、ファイルの途中が壊れているときに、「ペルソナが 1 体もない」ように見える（どちらも実際に起きることを確かめた）。読み込みには `Query` を使わず、直後に SQLite のエラーの番号を確かめる `QueryToEnd` を使う。記憶の表を足すときも同じである。

- 別の案: パッケージのコードを直す。直した版を持ち続けることになるので採らない。

### 8. テストは 2 つのアセンブリに分ける

| 置き場所 | アセンブリ | 動かし方 | 確かめること |
|---|---|---|---|
| `Assets/Scripts/Memory/Tests/Editor/` | `Hmcs.Memory.Tests.Editor` | エディットモード。プラットフォームは Editor だけ | 仕様のシナリオのうち、画面の更新に関わらないものすべて |
| `Assets/Scripts/Memory/Tests/Player/` | `Hmcs.Memory.Tests.Player` | プレイモード。全プラットフォーム。作ったプレイヤーの中でも動かせる | 待たされている間も画面の更新が進むこと。再生中とプレイヤーの中で、保存して読み戻せること |

- 分ける基準は「フレームの更新か、ビルドしたプレイヤーが要るか」である。要らなければ、再生を待たずに済む Editor の側に置く。
- どちらも本物の SQLite のファイルを、テストごとに別の一時フォルダに作り、終わったら消す。偽物のデータベースは使わない。
- テストは公開のメンバーだけを使うので、`InternalsVisibleTo` は要らない。例外は 1 つで、一覧の `ORDER BY` を確かめるテストだけは、リフレクションでストアの接続を取り出し、並びを指定しない読み込みを逆の順にする設定を入れる。この設定がないと、`ORDER BY` を消しても通ってしまう。
- 版の番号を書き換えるときと、データベースを占有するときは、テストが `SQLiteConnection` を直接使う。このときも、SQL はメインスレッドで実行しない。
- どちらの asmdef も `UNITY_INCLUDE_TESTS` を条件にし、`autoReferenced` を切る。製品のビルドには入らない。
- Test Framework 1.9.0 は、`OperationCanceledException` で終わった `async Task` のテストを成功と数える。取り消しに関わるテストは、例外に任せず、取り消しで終わったかどうかを値にして確かめる。頼んでいない取り消しで終わらないことは、すべての処理を 1 つのテストでまとめて確かめる。
- 「書き込みを待たされている間」のテストは、別の接続で `BEGIN IMMEDIATE` を行って占有し、数フレーム進むことを見てから解く。時間ではなくフレームの数で見るので、PC の速さに左右されにくい。

## Risks / Trade-offs

- [ビルドしたプレイヤーでだけ、SQLite の DLL が見つからない、または使われていないと見なされたコードが削られて読めない] → `Tests/Player` を、Windows のプレイヤーの中でも 1 回動かす。今の設定（Mono、コードの削除なし）では通ることを確かめた。IL2CPP に変えるときは、もう一度動かす。
- [macOS で確かめられない。開発機が Windows のため] → パッケージに macOS 用のライブラリが入っていることは確かめた。実際に動くかは、macOS の環境が用意できたときに `Tests/Player` を動かして確かめる。それまでは未確認として扱う。
- [開くときに分かる破損は、ファイルの先頭が壊れている場合だけである。途中の破損は、その部分を読んだときに `IOException` になる（7 の `QueryToEnd`）] → 今はデータが小さく、全体の検査は入れない。記憶を足すときに見直す。
- [読めないファイルがあると、開けないままになる] → 勝手に消さないことを優先する。利用者への案内と直し方は、起動処理につなぐときに決める。
- [2 つの AI の仕事が、同じペルソナを別々に読んで書くと、あとの保存が勝つ] → 今は書く側がない。AI による書き換えを足すときに、項目ごとの更新にするかを決める。

## Migration Plan

まだどこからも使われないので、移すデータはない。戻すときは、加えたファイルを消し、`Hmcs.Memory.asmdef` を元に戻す。

## Open Questions

どれも起動処理につなぐときに決めればよく、この変更の仕様とタスクには影響しない。

- 実際に使う保存先。`Application.persistentDataPath` は会社名をパスに含み、今は `DefaultCompany` である。配布したあとに変えると、保存済みのデータが見つからなくなるので、配布の前に会社名を決める必要がある。
- 最初から入れておくキャラクターのペルソナ。
