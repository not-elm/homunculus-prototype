# Tasks

C# は `.claude/rules/csharp.md` に従って書く。コンパイルは `unity command script recompile` と `unity command script recompile_status`、テストは `unity command test run` で確かめる。プレイモードとプレイヤーのテストは `ProjectSettings/` などを書き換えることがあるので、前後で `git status` を比べ、変わっていたら元に戻す。テストの実行が、保存していないシーンのために断られたときは、`--save` を付けずに利用者に知らせる。

2 から 4 では、仕様のシナリオをテストにして失敗を見てから、実装する。テストの置き場所は design.md の 8 に従う。

## 1. 準備

- [x] 1.1 エディットモードのテストをすべて実行し、今の件数と、失敗が 0 件であることを控える
- [x] 1.2 `Hmcs.Actions`、`Hmcs.Actions.Host`、`Hmcs.Actions.Tests.Editor` の asmdef を、design.md の 1 の置き場所と参照で作る。`Hmcs.Memory.Tests.Editor` の `AssemblyInfo.cs` に、`Hmcs.Actions.Tests.Editor` への `InternalsVisibleTo` を足す。コンパイルがエラーなしで終わり、3 つのアセンブリができることを確かめる
- [x] 1.3 `Hmcs.Actions.Tests.Editor` に、フレームを 3 回待つテストと、ほかのスレッドに移ってメインスレッドに戻るテストを書き、エディットモードで通ることを確かめる。進まなければ、実行のテストの置き場所を `Actions/Tests/Player` に変え、design.md の 8 と Risks を直す
- [x] 1.4 `package.json` の版を 0.2.0 にする。`unity command package list` で、SDK が 0.2.0 と出ることを確かめる

## 2. 行動の定義

- [x] 2.1 `ActionDefinition` と `IActionContext` を、design.md の 2 と 3 のとおりに作る。テスト用の行動を作り、「定義した行動の識別子と説明を読む」のテストが通ることを確かめる。コンパイルの警告がないことも確かめる
- [x] 2.2 外のプロジェクト `hmcs-mod-spike/sdk-check` に、`ActionDefinition` を継いだ行動のコードを足してコンパイルする。「SDK だけで行動を定義する」のとおり、エラーなしで終わり、できた DLL が `Hmcs.Actions` を参照していることを確かめる

## 3. 登録簿

- [x] 3.1 `ActionRegistry` を、design.md の 5 のとおりに作る。「行動を登録し、識別子で探せる」の 3 つのシナリオのテストが通ることを確かめる
- [x] 3.2 識別子と説明を、design.md の 4 のとおりに確かめる。「決まりに合わない行動を登録しない」の 4 つのシナリオのテストが通ることを確かめる。使える文字だけの 64 文字の識別子と、`a.b_c-1` が登録できることも確かめる
- [x] 3.3 「同じ識別子を二重に登録しない」のテストが通ることを確かめる
- [x] 3.4 「間違った頼みを断る」のうち、登録の 2 つのシナリオのテストが通ることを確かめる。破棄したアセットの登録が断られることも確かめる

## 4. 実行

- [x] 4.1 `ActionRunner`、`ActionResult`、`ActionOutcome` を、design.md の 6 のとおりに作る。「行動を実行し、終わり方を知らせる」の 3 つのシナリオのテストが通ることを確かめる
- [x] 4.2 「持ち時間が来たら終わらせる」の 3 つのシナリオのテストが、手で進める時計で通ることを確かめる
- [x] 4.3 「実行を途中で止められる」の 3 つのシナリオのテストが通ることを確かめる
- [x] 4.4 「行動が止まるまで待つ」の 2 つのシナリオのテストが通ることを確かめる。行動の終わりを待つ処理を一時的に外すと、このテストが失敗することも確かめる
- [x] 4.5 「行動の失敗を、実行を頼んだ側に知らせる」の 4 つのシナリオのテストが通ることを確かめる
- [x] 4.6 「同時に 1 つだけ実行する」のテストが通ることを確かめる。断られたあとも `IsRunning` が `true` のままで、1 つ目が最後まで動くことを確かめる
- [x] 4.7 「間違った頼みを断る」のうち、実行の 3 つのシナリオのテストが通ることを確かめる。破棄したアセットの実行が断られることも確かめる

## 5. 通しの確認

- [x] 5.1 `Hmcs.Actions` の asmdef と `Packages/com.notelm.homunculus.sdk/Runtime/Actions/` を調べ、アプリのアセンブリへの参照がないことを確かめる。`Hmcs.Actions.Host` が、SQLite、OpenAI、`Hmcs.Planning` を参照していないことも確かめる
- [x] 5.2 エディットモードとプレイモードのすべてのテストを続けて実行し、失敗が 0 件で、1.1 で控えた件数から減っていないことを確かめる。コンパイルの警告とコンソールのエラーがないことも確かめる
- [x] 5.3 変えた C# を Rider で検査し、名前空間と公開の範囲の警告がないことを確かめる
- [x] 5.4 仕様のすべてのシナリオに、対応するテストか確認の記録があることを突き合わせる。`git status` で、`Packages/com.notelm.homunculus.sdk/`、`Assets/Scripts/Actions/`、`Assets/Scripts/Memory/Tests/Editor/AssemblyInfo.cs`、この変更の文書のほかに、この変更による変更がないことを確かめる
