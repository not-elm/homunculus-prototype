# Tasks

C# は `.claude/rules/csharp.md` に従って書く。コンパイルは `unity command script recompile` と `unity command script recompile_status`、テストは `unity command test run` で確かめる。プレイモードのテストは `ProjectSettings/` を書き換えることがあるので、前後で `git status` を比べ、変わっていたら元に戻す。テストの実行が、保存していないシーンのために断られたときは、`--save` を付けずに利用者に知らせる。

1 では振る舞いを変えず、2 で誤りを直す。

## 1. 約束と実装を分ける

- [x] 1.1 `Assets/Scripts/Memory/Src/IPersonaStore.cs` を作り、design.md の 2 の約束をドキュメントコメントに書く。今の `PersonaStore` に実装させ、コンパイルがエラーなしで終わることを確かめる
- [x] 1.2 `Assets/Scripts/Memory/Sqlite/Src/Hmcs.Memory.Sqlite.asmdef` を design.md の 1 の設定で作り、`MemoryDatabase`、`MemoryDatabaseSchema`、`PersonaRow`、`PersonaStore`、`SQLiteConnectionExtensions` を `.meta` ごと移して名前空間を直す。`Hmcs.Memory` から `Gilzoide.SqliteNet` への参照を外し、テストの 2 つの asmdef に `Hmcs.Memory.Sqlite` への参照を足す。コンパイルがエラーなしで終わり、移したファイルの GUID が変わっていないことを確かめる
- [x] 1.3 `MemoryDatabase` を公開して `Personas` と `DisposeAsync` を持たせ、`PersonaStore` を `internal` の `SqlitePersonaStore` にする（design.md の 3）。テストを `MemoryDatabase` から開く形に直し、`PersonaStoreOpenTests` と `PersonaStoreUnusableFileTests` の名前を変える。エディットモードのテストが、直す前と同じ 52 件とも通ることを確かめる
- [x] 1.4 `AssemblyInfo.cs` で `Hmcs.Memory.Tests.Editor` にだけ `InternalsVisibleTo` を付け、`ORDER BY` のテストからリフレクションをなくす。テストが通ることと、SQL から `ORDER BY` を一時的に外すと失敗することを確かめる
- [x] 1.5 `Persona.CanBeStored` の説明を、design.md の 7 のとおりに直す。`Assets/Scripts/Memory/Src/` を検索し、SQLite を名指しする文も参照も残っていないことを確かめる
- [x] 1.6 `Hmcs.Memory`、`Hmcs.Memory.Sqlite`、`UniTask` だけを参照する一時的なコードから、開く、`Personas` で保存する、閉じるを呼んで、SQLite への参照なしでコンパイルできることを確かめる。一時的なコードはリポジトリに残さない

## 2. 誤りを直す

どれも、直す前に失敗するテストを先に書く。

- [x] 2.1 仕様の「場所が定まらない保存先」のシナリオを `Tests/Editor` のテストにして失敗を見てから、保存先の検査を design.md の 5 のとおりに直す。NUL 文字を含むパスを断る今のテストも、続けて通ることを確かめる
- [x] 2.2 仕様の「決まりに合わない名前の行」と「ID の形が崩れた行」のシナリオを `Tests/Editor` のテストにして失敗を見てから、`PersonaRow.ToPersona` を design.md の 6 のとおりに直す。元の例外が `InnerException` に残ることも確かめる
- [x] 2.3 仕様の「メインスレッドの外からの呼び出しを断る」の 3 つのシナリオを `Tests/Editor` のテストにして失敗を見てから、`Enqueue` を design.md の 4 のとおりに直し、すべて通ることを確かめる

## 3. 通しの確認

- [x] 3.1 エディットモードとプレイモードのすべてのテストを続けて実行し、失敗が 0 件で、コンパイルの警告とコンソールのエラーがないことを確かめる
- [x] 3.2 `Tests/Player` を Windows のプレイヤーの中で動かし、すべて通ることを確かめる。ここで動かせないときは、利用者に実行を頼む
- [x] 3.3 `Assets/Scripts/Memory/` の C# を Rider で検査し、名前空間の警告がないことを確かめる
- [x] 3.4 変えた 3 つの要件のすべてのシナリオに、対応するテストがあることを突き合わせ、`git status` で、`Assets/Scripts/Memory/` とこの変更の文書のほかに変更がないことを確かめる
