# Tasks

C# は `.claude/rules/csharp.md` に従って書く。コンパイルは `unity command script recompile` と `unity command script recompile_status`、テストは `unity command test run` で確かめる。プレイモードとプレイヤーのテストは `ProjectSettings/` などを書き換えることがあるので、前後で `git status` を比べ、変わっていたら元に戻す。テストの実行が、保存していないシーンのために断られたときは、`--save` を付けずに利用者に知らせる。

3 から 5 では、仕様のシナリオをテストにして失敗を見てから、実装する。テストの置き場所は design.md の 8 に従う。

## 1. 準備

- [x] 1.1 エディットモードのテストをすべて実行し、今の件数と、失敗が 0 件であることを控える
- [x] 1.2 `Hmcs.Planning` の asmdef に `Hmcs.Actions` を、`Hmcs.Planning.Tests.Editor` の asmdef に `Hmcs.Actions` と `Hmcs.Actions.Tests.Editor` を足す。`Hmcs.Actions.Tests.Editor` に `AssemblyInfo.cs` を作り、`Hmcs.Planning.Tests.Editor` に中を見せる。コンパイルがエラーなしで終わることを確かめる

## 2. 共有する処理の切り出し

- [x] 2.1 `DailyPlanPrompt` の、人物、日付、時刻、箇条書きを文にする処理を、design.md の 6 のとおり `PlanText` に切り出す。`Hmcs.Planning.Tests.Editor` の今あるテストが、1 つも変えずにすべて通ることを確かめる
- [x] 2.2 `DailyPlanAnswer` の、JSON、時刻、文を読む処理を、design.md の 6 のとおり `PlanJson` に切り出す。`Hmcs.Planning.Tests.Editor` の今あるテストが、1 つも変えずにすべて通ることを確かめる

## 3. 範囲と並び

- [x] 3.1 `ActionSchedule`、`ActionStep`、`PlanDecomposer` を、design.md の 2 と 3 のとおりに作る。偽の AI に、行動の並びを答える口を足す。「今の予定と、分ける範囲を決める」の 4 つのシナリオのテストが通ることを確かめる
- [x] 3.2 答えを、design.md の 7 のとおりに読んで並べる。「行動の並びを、隙間も重なりもなく返す」の 6 つのシナリオのテストが通ることを確かめる。どの結果でも、1 つ 1 つの終わる時刻が次の始まる時刻と同じで、最後が範囲の終わりと同じであることも確かめる
- [x] 3.3 「使えない行動を取り除く」の 3 つのシナリオのテストが通ることを確かめる。日付の形をした文が、具体的にすることの文として変わらずに残ることも確かめる

## 4. AI への頼み

- [x] 4.1 AI への頼みを、design.md の 4 と 5 のとおりに組み立てる。「分ける材料を AI に渡す」の 2 つのシナリオのテストが、偽の AI が受け取った頼みで通ることを確かめる。求める答えの形の名前と Schema も確かめる
- [x] 4.2 「頼まれるたびに分け直す」のテストが通ることを確かめる

## 5. 失敗、取り消し、断る頼み

- [x] 5.1 「分けられなかったことを知らせる」の 2 つのシナリオのテストが通ることを確かめる。失敗の知らせに、AI に渡した文と AI の答えが入っていないことを、`ToString()` の全体で確かめる
- [x] 5.2 「分ける頼みを取り消せる」のテストが通ることを確かめる
- [x] 5.3 「間違った分け方の頼みを断る」の 7 つのシナリオのテストが通ることを確かめる。行動の一覧が `null` のとき、一覧の中に `null` や破棄したアセットがあるとき、ペルソナや計画が `null` のときに断ることも確かめる

## 6. 通しの確認

- [x] 6.1 `Hmcs.Planning` の asmdef と `Assets/Scripts/Planning/Src/` を調べ、SQLite、OpenAI、`Hmcs.Actions.Host` への参照も、それらを名指しする文もないことを確かめる
- [x] 6.2 エディットモードとプレイモードのすべてのテストを続けて実行し、失敗が 0 件で、1.1 で控えた件数から減っていないことを確かめる。コンパイルの警告とコンソールのエラーがないことも確かめる
- [x] 6.3 変えた C# を Rider で検査し、名前空間と公開の範囲の警告がないことを確かめる
- [x] 6.4 本物の OpenAI で予定を分けてよいかを、使うモデル、頼む回数、料金の見込みを示して、利用者に聞く。よければ、design.md の 9 の 3 通りを試し、できた並びを利用者に見せて、結果を design.md に書く。目安が合わなければ指示を直し、テストが通ることを確かめる。行わないと決まったら、未確認だと design.md に書く
- [x] 6.5 仕様のすべてのシナリオに、対応するテストがあることを突き合わせる。`git status` で、`Assets/Scripts/Planning/`、`Assets/Scripts/Actions/Tests/Editor/AssemblyInfo.cs` とその `.meta`、この変更の文書のほかに、この変更による変更がないことを確かめる
