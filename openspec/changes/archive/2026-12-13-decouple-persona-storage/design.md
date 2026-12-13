# Design

## Context

動機と範囲は `proposal.md`、変わる振る舞いは `specs/persona-storage/spec.md` にある。ここでは、作り方に効く事実だけを書く。

- 前の設計（`openspec/changes/archive/2026-12-13-add-persona-storage/design.md`）は、「使う側がないうちは形を決められない」として、インターフェースを作らないと決めていた。この変更は、それを改める。3 つの操作は仕様ですでに決まっており、使う側がなくても形を決められる。前の設計のほかの決定（表の形、上書きの SQL、1 本の接続、版の持ち方、エラーの型）は、そのまま引き継ぐ。
- 前の設計は、記憶の保存を足すときに同じ接続を渡して使うつもりだった。しかし今の `PersonaStore` は、`OpenAsync` で接続を開いて自分だけで持つので、渡す道がない。
- asmdef の参照は推移しない。あるアセンブリの型を使うには、そのアセンブリを直接参照する必要がある。
- まだどこからも使われていない。製品の配布もしていない。

## Goals / Non-Goals

**Goals:**

- 保存を使うモジュールが SQLite に依存しないことを、コンパイラに確かめさせる。
- 記憶の保存を足すときに、使う側を変えず、接続も 1 本のままにできるようにする。

**Non-Goals:**

- どの表にも使える、汎用の保存の仕組み（`IRepository<T>` など）を作ること。
- SQLite のほかの保存先を用意すること。
- 使う側がない操作（削除、一部の項目だけの更新、変更の通知）を、約束に足すこと。

## Decisions

### 1. アセンブリを、約束と実装の 2 つに分ける

```
              Hmcs.App  (opens and closes the database, later)
               |     |
               |     +--------------+
               v                    v
        Hmcs.Memory  <----  Hmcs.Memory.Sqlite ----> Gilzoide.SqliteNet
               ^
               |
  Planning, Conversation, UI ... (later)
```

| アセンブリ | 置き場所（`Assets/Scripts/` から） | 中身 | 参照 |
|---|---|---|---|
| `Hmcs.Memory` | `Memory/Src/` | `Persona`、`PersonaGender`、`IPersonaStore` | `UniTask` |
| `Hmcs.Memory.Sqlite` | `Memory/Sqlite/Src/` | `MemoryDatabase`（公開）、`SqlitePersonaStore`、`MemoryDatabaseSchema`、`PersonaRow`、`SQLiteConnectionExtensions`（どれも `internal`） | `Hmcs.Memory`、`UniTask`、`Gilzoide.SqliteNet` |

- 保存や読み込みを呼ぶモジュールは、戻り値の型のために `UniTask` も直接参照する。`Persona` だけを使うなら `Hmcs.Memory` だけでよい。
- `MemoryDatabase` は内側に SQLite の接続を持つが、公開するメンバーには SQLite の型が出ない。同じ形の小さなコードで、SQLite を参照しない側からコンパイルできることを確かめた。
- `rootNamespace` は、今ある asmdef と同じ `Hmcs` にする。
- ファイルは `.meta` ごと移し、GUID を変えない。

採らなかった案:

- **1 つのアセンブリのまま、インターフェースだけを足す。** 差し替えはできるが、使う側の参照に SQLite が残り、依存しないことをコンパイラに確かめさせられない。
- **`Packages/` に UPM パッケージとして分ける。** ほかのプロジェクトで使い回す予定も、別々に版を付ける予定もないので、管理の手間だけが増える。
- **ペルソナの型と約束を、`Hmcs.Persona` や `Hmcs.Personas` に置く。** `Hmcs.Persona` は、名前空間と型が同じ名前になる。`Hmcs` の下のほかの名前空間で `Persona` と書くと、`using` があってもコンパイルエラー（CS0118）になることを確かめた。`Hmcs.Personas` は使えるが、記憶の約束をどこに置くかがまだ決まっていないので、今分けても境目を決める根拠がない。記憶を設計するときに、もう一度考える。

### 2. `IPersonaStore` は 3 つの操作だけを持ち、約束を説明に書く

```csharp
public interface IPersonaStore
{
    UniTask SaveAsync(Persona persona, CancellationToken cancellationToken);
    UniTask<Persona> FindAsync(Guid id, CancellationToken cancellationToken);
    UniTask<IReadOnlyList<Persona>> ListAsync(CancellationToken cancellationToken);
}
```

使う側は実装を見ずに使うので、次の約束をドキュメントコメントに書く。SQL、行の番号、5 秒の待ち時間は、実装の都合なので書かない。

| 場面 | 約束 |
|---|---|
| 呼ぶスレッド | メインスレッドから呼ぶ。`await` の続きもメインスレッドで動く。外から呼ぶと `InvalidOperationException` で、何も変わらない |
| 頼む順 | 待たずに続けて頼んでも、頼んだ順に行う |
| 取り消し | 始める前にだけ効き、`OperationCanceledException` で終わって、何も変わらない。始めたあとは最後まで行い、その結果を返す |
| 保存 | 同じ ID があれば上書きし、一覧の順番は変えない。`null` を渡すと `ArgumentNullException` |
| ID で読む | なければ `null` |
| 一覧 | 初めて保存した順。1 体もなければ空 |
| 読めない、書けない | `IOException` |
| 保存先が閉じている | `ObjectDisposedException` |

閉じる操作は入れない。借りて使うモジュールの 1 つが、ほかのモジュールも使っている接続を閉じられないようにするためである。

### 3. `MemoryDatabase` が接続の持ち主になる

```csharp
public sealed class MemoryDatabase : IUniTaskAsyncDisposable
{
    public static UniTask<MemoryDatabase> OpenAsync(string databasePath, CancellationToken cancellationToken);
    public IPersonaStore Personas { get; }
    public UniTask DisposeAsync();
}
```

- 今の `MemoryDatabase`（仕事を 1 つずつ行う仕組みと、閉じる手順）をそのまま公開し、`CloseAsync` を `DisposeAsync` にする。`RunAsync` は `internal` のままにする。
- `Personas` は、開いたときに 1 つだけ作って、いつも同じものを返す。閉じたあとも受け取れるが、呼び出しは `ObjectDisposedException` になる。
- 今の `PersonaStore` は `SqlitePersonaStore` に名前を変えて `internal` にし、`OpenAsync` と `DisposeAsync` をなくす。SQL は変えない。
- 記憶の保存を足すときは、`MemoryDatabase` にプロパティを 1 つ足す。ペルソナと記憶を一緒に確定する必要が出たら、両方の SQL を 1 つの仕事として `RunAsync` に渡せば、途中にほかの仕事は入らない。使う側に見せる形は、その必要が出てから決める。

採らなかった案:

- **`PersonaStore.OpenAsync` を残し、`MemoryDatabase` を受け取る作り方も足す。** 接続の持ち主が 2 通りになり、誰が閉じるのかが分かりにくい。
- **公開する型と、仕事を 1 つずつ行う型を分ける。** 公開する側は、呼び出しを渡すだけの型になる。今の `MemoryDatabase` は約 100 行で、受け持つことも 1 つにまとまっている。

### 4. メインスレッドの外からの呼び出しは、仕事を受け付ける前に断る

今は、仕事を列に加えたあとで `AsUniTask()` が呼んだスレッドの同期コンテキストを求め、ないので `InvalidOperationException` になる。このときにはもう仕事が列に入っているので、保存は行われる（2 回の保存で、どちらも行が残ることを確かめた）。

`MemoryDatabase` の `Enqueue` の初めで `PlayerLoopHelper.IsMainThread`（UniTask）を見て、違えば `InvalidOperationException` にする。開く、保存、読み込み、一覧、閉じるは、どれも `Enqueue` を通る。閉じるときは、断ったあとに「閉じ始めた」印が残らないようにする。

- 別の案: どのスレッドからでも呼べるようにする。閉じる印を複数のスレッドから守る必要が出て、`await` の続きがどのスレッドで動くかも決め直すことになる。今は要る場面がない。

### 5. 保存先は `Path.IsPathFullyQualified` で確かめる

`Path.IsPathRooted` は、`C:memory.db` や `\memory.db` にも真を返す。`Path.IsPathFullyQualified` に変える。起動中の Unity で、次の結果になることを確かめた。

| パス | `IsPathRooted`（今） | `IsPathFullyQualified` |
|---|---|---|
| `C:memory.db` の形、`\memory.db` の形 | 真（誤って通る） | 偽 |
| 空の文、`:memory:`、`m.db` | 偽 | 偽 |
| `C:\a\m.db`、`\\server\share\m.db` | 真 | 真 |
| NUL 文字を含むパス | `ArgumentException` を投げる | **真** |

NUL 文字は `IsPathFullyQualified` では断れないので、別に確かめる。

### 6. 行をペルソナに変えられないときは `IOException` にする

表の `CHECK` は最後の守りで、`Persona` の決まりとまったく同じではない。たとえば SQLite の `trim` は空白しか取り除かないので、タブだけの名前は表に入る。今はこの行を読むと、`Persona` のコンストラクターの `ArgumentException` がそのまま出て、呼ぶ側には自分の引数の誤りに見える。

`PersonaRow.ToPersona` の中で、`FormatException` と `ArgumentException` だけを `IOException` に包み、元の例外を `InnerException` に残す。文には行の ID を入れて、どの行かが分かるようにする。一覧では、1 行でも変えられなければ全体を失敗にする。途中までの一覧を成功として返さない、という仕様に合わせるためである。

- 別の案: `MemoryDatabase` の `WrapSqliteError` で、すべての例外を包む。実装の誤りまで「読めなかった」に見えてしまうので採らない。
- 別の案: 表の `CHECK` を `Persona` の決まりに合わせる。SQLite の関数では空白の範囲を同じにできず、ID の形も確かめにくい。版を上げてまで行う利点がない。

### 7. 文字の決まりは `Persona` に残す

NUL 文字と片方だけのサロゲートを断る決まりは、仕様が「作ろうとしたとき」に断ると決めているので、動かさない。`CanBeStored` の説明だけを、SQLite の名前を出さずに「保存したときに、一部が消えたり別の文字に変わったりしない文か」という言い方に直す。

### 8. テストは今の 2 つのアセンブリのままにする

- `Hmcs.Memory.Tests.Editor` と `Hmcs.Memory.Tests.Player` に、`Hmcs.Memory.Sqlite` への参照を足す。約束と実装でテストのアセンブリを分けると 3 つになり、`PersonaSamples` を共有するための 4 つ目も要る。今の量では、分ける利点がない。
- テストは `MemoryDatabase` を開き、`Personas` を通して保存と読み込みを確かめる。`MemoryDatabase` だけを確かめる `PersonaStoreOpenTests` と `PersonaStoreUnusableFileTests` は、`MemoryDatabaseOpenTests` と `MemoryDatabaseUnusableFileTests` に名前を変える。
- 一覧の `ORDER BY` を確かめるテストは、リフレクションで接続を取り出すのをやめる。`Hmcs.Memory.Sqlite` の `AssemblyInfo.cs` で `Hmcs.Memory.Tests.Editor` にだけ `InternalsVisibleTo` を付け、`RunAsync` を通して同じ接続の設定を変える。フィールドの名前に頼らずに済み、仕事の順番も守られる。
- ほかのテストは、`internal` のメンバーを使わない。

## Risks / Trade-offs

- [型が 1 つ増え、保存の処理を追うときに `IPersonaStore` を 1 段はさむ] → 実装は 1 つだけで、Rider から実装へ移れる。参照の向きを守れる利点のほうが大きい。
- [約束を説明の文で書くので、別の実装を作ったときに守られないことがある] → 今は実装が 1 つで、仕様のシナリオがテストになっている。2 つ目の実装を作るときは、同じテストを両方に通す。
- [メインスレッドの外から呼ぶコードを、コンパイラでは見つけられない] → 呼んだその場でエラーになり、データは変わらない。
- [ファイルを移すと、Unity が `.meta` を作り直すことがある] → `git mv` で `.meta` ごと移し、GUID が変わっていないことを `git diff` で確かめる。
- [新しいフォルダの名前空間を、Rider が違うものとして警告する可能性がある] → `Src` を数えないことは今のアセンブリで確かめたが、`Memory/Sqlite/Src` では確かめていない。実装のときに Rider の検査で見る。
- [IL2CPP と macOS では、まだ動かしていない] → 前の設計と同じ扱いで、この変更では状況が変わらない。`PersonaRow` の `[Column]` は残す。

## Migration Plan

表の形も版も変えないので、保存済みのファイルはそのまま使える。公開していた `PersonaStore` を使う所はテストだけなので、同じ変更の中で直す。戻すときは、この変更のコミットを取り消すだけでよい。
