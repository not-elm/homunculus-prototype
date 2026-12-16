# Tasks

C# は `.claude/rules/csharp.md` に従って書く。

- コンパイルは、`unity command asset refresh` と `unity command script recompile_status` で確かめる。
- テストは、`unity command test run` で確かめる。
- プレイモードのテストは、`ProjectSettings/` などを書き換えることがある。前後で `git status` を比べ、この変更と関係のない書き換えは元に戻す。
- `Hmcs.Living` のテストだけが落ちたら、エディターを背面にして走らせ直す。
- シーンに保存していない変更があったら、書き換えずに利用者に知らせる。

`SampleScene` は、6.3 のほかでは再生しない。API キーがあると AI に頼み、料金がかかる。6.3 でも、再生する前に利用者に聞く。

2 から 6 では、仕様のシナリオと design.md の 9 のテストを先に書き、失敗を見てから実装する。

## 1. 準備

- [x] 1.1 どのブランチで実装するかを、利用者に聞く。
  - 今は `main` で、この変更の文書と `PRODUCT.md` の直しは、まだコミットしていない。
  - 決まったブランチに移り、`git status` を控える。
  - 前からある、コミットしていないもの（`Assets/Mods/BuiltIn/EatAction.cs`、`Assets/Scenes/TalkCheck_tmp.unity`）には触らない。
- [x] 1.2 エディットモードとプレイモードのテストをすべて実行し、今の件数と、失敗が 0 件であることを控える。失敗があれば、この変更の前からのものとして利用者に知らせる（エディットモード 835 件、プレイモード 196 件、失敗 0 件）

## 2. 行動の表示名（SDK、登録、アセット）

- [x] 2.1 SDK の `ActionDefinition` に、`[SerializeField] string displayName` と `DisplayName` を足す（design.md の 4）。
  - 項目は、識別子と説明の間に置き、日本語の `///` を付ける。
  - `ActionDefinitionTests` で、識別子 `stretch`、表示名「体を伸ばす」、説明「立ち上がって、体を伸ばす。」の行動から、3 つとも読めることを確かめる（「定義した行動の識別子と説明を読む」）。
- [x] 2.2 `ActionRegistry.Register` に、表示名の確かめを足す。
  - 確かめる順は、識別子、表示名、説明、重なり（design.md の 4）。
  - 先に、テストのための行動（`FakeAction` と、`Hmcs.Living` のテストの行動）に表示名を入れる。
  - `ActionRegistryRefusalTests` で、表示名が空のときと空白だけのときに `ArgumentException` で断られ、一覧が変わらないことを確かめる（「表示名が空」）。
  - `Hmcs.Actions` と `Hmcs.Living` のエディットモードのテストが、すべて通ることを確かめる。
- [x] 2.3 組み込みの MOD をビルドし直す前に、今ある成果物（SDK 0.5.0 でビルドしたもの）を読む。
  - 読むのは、`Assets/StreamingAssets/Mods/builtin/`。エディターのコマンドから、`ModLoader` で読む。
  - `eat` の `DisplayName` が空で、`ActionRegistry.Register` が `ArgumentException` で断ることを確かめる（「表示名のない SDK でビルドした MOD」）。
  - 結果を design.md の末尾に「実装で分かって、決めたこと」として書く。
- [x] 2.4 `Assets/Actions/BuiltIn/` の `idle`、`think`、`sleep` に、design.md の 4 の表の表示名を入れる。
  - `BuiltInActionAssetsTests` に、3 つの表示名が表のとおりであることのテストを足し、通ることを確かめる。
- [x] 2.5 `Assets/Mods/BuiltIn/eat.asset` に、表示名「ご飯を食べる」を入れる。
  - `BuiltInModAssetsTests` に、表示名のテストを足し、通ることを確かめる（「識別子と説明」）。
  - メニュー「Homunculus/組み込みの MOD をビルド」で、ビルドし直す。
  - `ModLoaderBundledTests` に、読み込んだ `eat` の表示名が「ご飯を食べる」であることを足す。`Hmcs.Mods.Tests.Player` のテストが、エディターのプレイモードで通ることを確かめる。

## 3. 行動の始まりと終わりの記録（`Hmcs.Living`）

- [x] 3.1 SDK の `ActivityKinds` に、`ActionNote = "action-note"` を足す（design.md の 7）。
  - `Hmcs.Memory` のテストで、種類 `action-note` の記録を足して読めることを確かめる。
- [x] 3.2 `ActivityRecorder` が、行動を始めたときに `開始: {表示名}` を、終わったときに `終了: {表示名}` を記録するようにする（design.md の 1、2）。
  - `開始` は、始めた時刻で、補足なし、ふつうの調子にする。
  - `終了` は、終わった時刻（乗り換えのときは乗り換えた時刻）で、今と同じ補足と調子にする。
  - `ActivityRecorderActionTests` を、`activity-log` の差分のシナリオに合わせて直す。
    - 「始める」「することの文は入らない」
    - 「自分で終わる」「持ち時間が来る」「例外で終わる」「すぐに終わる」「飛ばした行動」
    - 「乗り換えで止まる」「行動をしていないときに乗り換える」「アプリを閉じる」
  - `ActivityRecorderPlanTests` の「止めた行動との順」も含めて、通ることを確かめる。
- [x] 3.3 `ActivityRecorder` に、`RunningStart` を足す（design.md の 3）。
  - 始めたときの `開始` の記録を持ち、行動の終わりを記録したときに null に戻す。
  - どちらも、`Recorded` で知らせる前に変える。
  - テストで確かめること:
    - 始めたあとに `Recorded` を受けたときに、その記録が `RunningStart` と同じオブジェクトであること。
    - 終わったときと、乗り換えたときに、null に戻ること。
- [x] 3.4 `ActivityRecorder` に、`RecordNote(string text)` を足す（design.md の 6）。
  - 行動をしていなければ、何もしない。
  - していれば、種類 `action-note` の記録を作り、知らせて、保存の順番に並べる。
  - 記録を作れないときの `ArgumentException` は、受け止めずに返す。
  - テストで確かめること:
    - 文が `開始` と `終了` の間に、書いた時刻で並ぶ。同じ分なら `開始` のあとに並ぶ（「行動の中で書く」「始めた分のうちに書く」）。
    - 乗り換えたあとの文は記録されない（「乗り換えで止まるまでの間に書く」）。
    - 空白だけの文は `ArgumentException` になる。
    - 保存に失敗しても例外は返らず、開発用のログに種類だけが出て、文は出ない（「保存に失敗する」、「記録の文を、開発用のログに出さない」）。

## 4. 行動がログに文を書く口（SDK と `Hmcs.Actions.Host`）

- [x] 4.1 SDK の `IActionContext` に、`LogActivity(string text)` を足す（design.md の 5）。
  - `///` に、次のことを書く。
    - 計画の画面の「ログ」に出ること。
    - 例外を投げるとき。
    - 行動が終わったあとは何もしないこと。
    - スレッドプールで待ったあとは、`UniTask.SwitchToMainThread()` で戻ってから書くこと。
  - 同時に、`ActionContext` と `ActionRunner` を design.md の 5、6 のとおりに直す。
    - `ActionRunner` のコンストラクターに、文の書き手 `Action<string>` を足す。
    - `ActionContext` が、スレッドと終わりを確かめてから、書き手を呼ぶ。
    - `ActionRunner` が、行動の終わりを受け取ったときに、`ActionContext` を終わったことにする。
  - `ActionSandbox`、`LivingSandbox`、`EatSandbox` が、書き手を渡すように直す。
  - `ActionRunnerRefusalTests` に、書き手が null のときに `ArgumentNullException` になるテストを足す。
- [x] 4.2 `character-actions` の差分のシナリオを、`Hmcs.Actions` のテストにして、通ることを確かめる。
  - 「実行の間に書く」: 書き手に文が渡り、行動は続く。
  - 「空白だけの文」と、保存できない文字（片方だけのサロゲート）を含む文: `ArgumentException` が行動に返る。どちらも、書き手は `ActivityRecord` を作る書き手にする。
  - 「メインスレッドの外から書く」: `InvalidOperationException` が返り、書き手は呼ばれない。
  - 「終わったあとに書く」: 例外にならず、書き手は呼ばれない。
- [x] 4.3 `EntryPoint` で、`ActivityRecorder` を `ActionRunner` より先に作り、`RecordNote` を書き手として渡す（design.md の 6）。
  - `KeepPlanAsync` は、作った `ActivityRecorder` を受け取る形にする。
  - `Hmcs.Living` のテストに、1 日を回す中で行動が `LogActivity` を呼ぶテストを足す。
    - 文の記録が、その行動の `開始` と `終了` の間に並ぶことを確かめる。
    - そのテストの間に出た開発用のログに、行動が書いた文が入っていないことも確かめる。
- [x] 4.4 SDK の `package.json` の版を 0.6.0 にする。`unity command package list` で、SDK が 0.6.0 と出ることを確かめる

## 5. 「ログ」の画面（`Hmcs.PlanView` と `PlanKeeper`）

- [x] 5.1 `IPlanSource` に、今している行動の `開始` の記録（`RunningStart`。なければ null）を足す。
  - `PlanKeeper` は、1 日を回している間だけ、`ActivityRecorder.RunningStart` を返す。
  - `FakePlanSource` にも足す。
  - 画面が、この値が変わったときにも作り直すようにする。
- [x] 5.2 `PlanLogRows.Create` を、記録と `RunningStart` から行を作る形にする（design.md の 3）。
  - 同じオブジェクトの記録の行にだけ、補足「しています」を付ける。最後に行を足さない。
  - `PlanLogRowsTests` で確かめること:
    - 今している行動の `開始` の行にだけ、「しています」が付く。同じ行動を表す行は、ほかに出ない（「今している行動」）。
    - `RunningStart` が null なら、どの行にも付かない（「途中で閉じた行動」）。
    - 記録がないと、行は 0 である。
- [x] 5.3 `PlanPanelLogTests`（プレイモード）を、`plan-view` の差分のシナリオに合わせて直し、通ることを確かめる。
  - 「記録が並ぶ」
  - 「今している行動」「今している行動が終わる」「途中で閉じた行動」
  - 「記録がまだない」「開いている間に記録ができる」
- [x] 5.4 `PRODUCT.md` の Evidence on Hand の「ログ」の説明を、この変更に合わせて直す。
  - 行動は、`開始` と `終了` の 2 行で出る。
  - 今している行動は、`開始` の行に「しています」が付く。
  - 記録の種類は、行動、行動が書いた文、計画の 3 つになる。
  - 直したあと、ほかの段落に、古い説明（「することの文」を見出しにする、など）が残っていないことを、検索で確かめる。

## 6. 全体の確かめ

- [x] 6.1 エディットモードとプレイモードのテストを、すべて実行する。
  - 失敗が 0 件であることと、1.2 からの件数の増え方を確かめる。
  - 前後の `git status` を比べ、関係のない書き換えを戻す。
  - 結果: エディットモード 866 件（1.2 から 31 件増）、プレイモード 198 件（2 件増）、失敗 0 件。前後の `git status` は同じだった。
- [x] 6.2 コンパイルの警告を確かめる。
  - スクリプトを読み込み直してから、`unity command script recompile_status` を見る。
  - この変更で足した警告が 0 件であることを確かめる。
- [x] 6.3 利用者に聞いてから、`SampleScene` を再生し、計画の画面の「ログ」を確かめる。
  - スクリーンショットで、次のことを確かめる。
    - 行動の行が `開始: {表示名}` と `終了: {表示名}` で出ること。
    - 今している行動の `開始` の行に「しています」が付くこと。
    - 並びの最後に、別の行がないこと。
  - 了承が得られなければ、行わなかったことを、利用者への報告に書く。
  - 結果（2026-12-16、利用者の了承を得て再生し、「作り直す」も 1 回押した）: 「23:52 開始: 眠る」「23:53 終了: 眠る（途中でやめた・1 分）」「23:53 計画を作り直した」「23:53 開始: 眠る（しています）」の順に並び、最後の行のあとに行はなかった。前後の `git status` は同じだった。
- [x] 6.4 `openspec validate make-activity-log-explicit --strict` が通ることを確かめる。
  - 実装で分かって決めたことが、design.md に書いてあることを確かめる。

## Workflow follow-up

- 利用者に頼まれたら、コミットする。
- 利用者のレビューのあとに、この変更をアーカイブし、主の仕様（`activity-log`、`plan-view`、`built-in-mod`、`character-actions`）に反映する。
- アーカイブしていない `add-day-loop` の `built-in-actions` の仕様に、`idle`、`think`、`sleep` の表示名を足すかを、その変更をアーカイブするときに決める。
