# Tasks

C# は `.claude/rules/csharp.md` に従って書く。コンパイルは `unity command asset refresh` と `unity command script recompile_status`、テストは `unity command test run` で確かめる。プレイモードとプレイヤーのテストは `ProjectSettings/` などを書き換えることがあるので、前後で `git status` を比べ、この変更と関係のない書き換えは元に戻す。`Hmcs.Living` のテストだけが落ちたら、エディターを背面にして走らせ直す。シーンに保存していない変更があったら、書き換えずに利用者に知らせる。

`SampleScene` は、エディターでそのまま再生しない。API キーがあると AI に頼み、料金がかかる。`SampleScene` を再生する確認は 10.3 だけで、その前に利用者に聞く。VRM を使うほかの確認は、VRM を読み込むだけの一時のシーンで行う。メニュー「Homunculus/ビルドして起動 (Windows)」も、ビルドのあとに API キーを渡してアプリを起動するので、利用者に聞かずに選ばない。アプリのビルドだけが要るときは、エディターのコマンドから、`WindowsAppLauncher` のビルドの処理（MOD のビルドを含む）だけを呼ぶ。

3 から 8 では、仕様のシナリオをテストにして失敗を見てから、実装する。テストの置き場所は design.md の 13 に従う。

## 1. 準備

- [x] 1.1 今のブランチ `add-conversation-ui` に、コミットしていない変更がある。どこから枝を切るかと、その変更をどうするかを利用者に聞いてから、作業のブランチ `add-builtin-mod` を作る。`git status` を控える
- [x] 1.2 エディットモードとプレイモードのテストをすべて実行し、今の件数と、失敗が 0 件であることを控える。失敗があれば、この変更の前からのものとして利用者に知らせる

## 2. 道が通ることを、小さく確かめる

一時のファイルだけで行い、2.5 で消す。結果は design.md の Context の表に書く。

- [x] 2.1 一時の MOD（asmdef、`AnimationClip` への参照を持つ `ActionDefinition` の派生の型、そのアセット、クリップ）と、一時のエディターのスクリプトを作る。開いたままのエディターで、`CompilePlayerScripts` と `BuildAssetBundles` を続けて行い、DLL とアセットバンドルを `Assets/StreamingAssets/Mods/` の下に出す。エディターがその DLL をプラグインとして読まず、コンパイルのエラーと、アセンブリの名前が重なる警告が出ないことを確かめる（design.md の Context の 2 と 3）。DLL が読まれるなら、design.md の Risks の手（拡張子を変える、置き場所を変える）を試し、選んだほうで design.md の 4 と 8 を直す
- [x] 2.2 `IFilterBuildAssemblies` で一時の MOD のアセンブリを外し、一時のシーン 1 つだけの Windows のアプリを `Builds/Spike/` にビルドする。アプリ本体のアセンブリのフォルダーに、その DLL がないことを確かめる。アプリを起動し、`Assembly.LoadFrom`、アセットバンドルの順に読んで、行動が MOD の型のまま読めること、クリップへの参照が残っていること、行動の `RunAsync` を呼べることを、ログで確かめる（Context の 1 と 4）。だめなら design.md の 7 の替えの手を試して、design.md を直す。替えの手もだめなら、止めて利用者に知らせる
- [x] 2.3 エディターのプレイモードで、同じ成果物を、DLL を読まずにアセットバンドルだけ開いて読む。行動が、エディターにあるアセンブリの型で読めることを確かめる（Context の 5）。読めなければ、design.md の 6 と 8 を、エディターでは別の読み方にする形に直して、利用者に知らせる
- [x] 2.4 VRM を読み込むだけの一時のシーンで、Playables で、筋肉の曲線だけの一時のクリップ（右腕を上げる）を、読み込んだ VRM の `Animator` に再生する。体が動くこと、`RootT` と `RootQ` の曲線があれば体が沈まないこと、止めて骨を書き戻すと再生の前の姿勢に戻ることを、スクリーンショットで確かめる。戻した直後の揺れものの動きも見る（Context の 6 と 7）。動かせなければ、止めて利用者に知らせる
- [x] 2.5 結果を design.md の Context の表に書く。一時のファイルと `Builds/Spike/` を消し、`git status` が 1.1 と、この変更の文書のほかは同じであることを確かめる

## 3. 体

- [x] 3.1 SDK の `Hmcs.Actions` に `ICharacterBody` を、design.md の 2 のとおりに足す（`IActionContext.Body` は 4.1 で足す）。`package.json` の版を 0.4.0 にする。`Hmcs.Characters` の asmdef に `Hmcs.Actions` と `UniTask` の参照を足す。`Hmcs.Characters.Tests.Player` の asmdef と、テスト用のヒューマノイド（design.md の 13）を作る。コンパイルが通り、`unity command package list` で SDK が 0.4.0 と出ることと、テスト用のヒューマノイドのアバターが有効（`isValid` で `isHuman`）であることのテストが通ることを確かめる
- [x] 3.2 `CharacterBody` の再生とくり返しを、design.md の 3 のとおりに作る。「アニメーションを、止められるまでくり返し再生する」の 2 つのシナリオのテストが、エディターのプレイモードで通ることを確かめる
- [x] 3.3 止めて姿勢を戻す処理を作る。「止められたら、再生の前の姿勢に戻す」の 3 つのシナリオのテストが通ることを確かめる。骨を書き戻す処理を一時的に外すと、「途中で止める」のテストが失敗することも確かめる
- [x] 3.4 「同時に 1 つだけ再生する」と「間違った頼みを断る」の 3 つのシナリオのテストが通ることを確かめる。再生中に `Animator` を破棄すると、例外を出さずに取り消しとして終わることも、テストで確かめる

## 4. 行動に体を渡す

- [x] 4.1 `IActionContext` に `Body` を足し、`ActionContext` と `ActionRunner` を design.md の 2 のとおりに直す。`Hmcs.Actions.Tests.Editor` にテスト用の体を作り、`ActionSandbox` と `LivingSandbox` で `ActionRunner` に渡す。`EntryPoint` を design.md の 10 のとおりに直し、VRM を読み込んでから作った `CharacterBody` を、1 日を回す側が待つようにする。「実行中の行動が体を受け取る」のテストと、体なしで `ActionRunner` を作ると断られることのテストが通ることを確かめる。`Hmcs.Actions.Tests.Editor` と `Hmcs.Living.Tests.Editor` の今あるテストが、土台のほかを変えずにすべて通ることを確かめる
- [x] 4.2 `EntryPoint` のコードを読み、`ActionRunner` を作るのが、体を受け取ったあとだけであることを確かめる（「読み込みの前には回さない」）。会話の準備（`talkPartner.Use`）が、体を待たないことも確かめる
- [x] 4.3 外のプロジェクト `hmcs-mod-spike/sdk-check` に、受け取った体でクリップを再生する行動のコードを足してコンパイルする。「SDK だけで体を動かす行動を書く」のとおり、エラーなしで終わることを確かめる

## 5. MOD の宣言

- [x] 5.1 SDK に `Hmcs.Mods` の asmdef と `ModManifest` を、design.md の 4 のとおりに作る。`Hmcs.Mods.Tests.Editor` の asmdef を作り、宣言を JSON にして読み戻すと同じ値になることと、design.md の 4 の JSON の例を読めることのテストが通ることを確かめる
- [x] 5.2 SDK に、エディター専用の `Hmcs.Mods.Editor` の asmdef と `ModDefinition` を作る。「宣言のアセットを作る」のテストが通ることを確かめる。`ModBuilder` の、宣言を確かめる部分と、行動のアセットを集める部分を、design.md の 5 の 1 と 4 のとおりに作る。「識別子が決まりに合わない」「アセンブリの欄が空いている」「フォルダーの中の行動だけが入る」のテストが通ることを確かめる。`Editor` という名前のフォルダーの下の行動が集められないことも、テストで確かめる。テストが作った一時のアセットが、終わったあとに残っていないことを確かめる

## 6. 組み込みの MOD のソース

- [x] 6.1 `Assets/Mods/BuiltIn/` に、`Hmcs.Mods.BuiltIn` の asmdef と `EatAction` を、design.md の 9 のとおりに作る。`Assets/Mods/` に `.editorconfig` を、`Assets/Scripts/.editorconfig` と同じ中身で置き、`.claude/rules/csharp.md` の `.editorconfig` の節を 3 か所に直す。コンパイルが通り、3 つの `.editorconfig` の中身が同じであることを確かめる
- [x] 6.2 `Assets/Mods/BuiltIn/Editor/` に、`Hmcs.Mods.BuiltIn.Editor` の asmdef と `EatClipGenerator` を作り、メニューから `eat.anim` を作る。`eat.asset`（識別子 `eat`、説明「ご飯を食べる。」、クリップに `eat.anim`）と、MOD の宣言のアセット（識別子 `builtin`、アセンブリに `Hmcs.Mods.BuiltIn`）を作る。`Hmcs.Mods.Tests.Editor` に、`Assets/Mods/BuiltIn` の行動が登録簿に登録でき、`eat` の 1 つで、説明が「。」で終わる 1 つの文で、クリップがつながっていることのテストを書き、通ることを確かめる
- [x] 6.3 VRM を読み込むだけの一時のシーンで、`CharacterBody` に `eat.anim` を再生させ、スクリーンショットを数枚撮る。体が沈まず、両腕が下りていて、右手が口の前と胸の前を行き来することを確かめる。合わなければ、`EatClipGenerator` の値を直して作り直す。止めると、再生の前の姿勢に戻ることも確かめる。一時のシーンを消す

## 7. MOD のビルド

- [x] 7.1 `ModBuilder.Build` の通しを、design.md の 5 のとおりに作り、`ModDefinition` の `[ContextMenu]` をつなぐ。`builtin` の宣言のアセットからビルドし、`Builds/Mods/builtin/` に、`mod.json`、`Hmcs.Mods.BuiltIn.dll`、`windows/assets` の 3 つだけがあることを確かめる。`mod.json` の値が「宣言のファイルを読む」のとおりであることと、成果物の場所がログに出ることを確かめる。アセットバンドルを開いて、`eat` の行動と、そこからたどれるクリップが入っていることを確かめ、閉じる
- [x] 7.2 行動のアセットを一時的に 1 つ足してビルドし、消してからもう一度ビルドして、消した行動が成果物に入っていないことを確かめる（「もう一度ビルドする」）。宣言のアセンブリを一時的に `Hmcs.Mods.BuiltIn.Editor` に替えてビルドし、DLL ができないというエラーで断られ、前の成果物がそのまま残っていることを確かめる（「アプリ向けにコンパイルされないアセンブリ」）。一時の変更を戻す
- [x] 7.3 `Hmcs.App.Editor` に `BuiltInMods` を作り、メニュー「Homunculus/組み込みの MOD をビルド」で、`Assets/StreamingAssets/Mods/builtin/` に成果物ができることを確かめる。`Assets/StreamingAssets/` に `.gitkeep` を置き、`.gitignore` に `Mods/` とその `.meta` を足して、`git status` に成果物が出ず、`StreamingAssets.meta` と `.gitkeep` だけが出ることを確かめる。ビルドのあと、エディターのコンパイルにエラーと警告が出ないことを確かめる
- [x] 7.4 `Hmcs.App.Editor` に、MOD のアセンブリをアプリ本体から外す処理を、2.2 で選んだ方法で作る。`WindowsAppLauncher` が、アプリのビルドの前に組み込みの MOD をビルドし、失敗したらアプリをビルドしないようにする。宣言のアセンブリを一時的に `Hmcs.Mods.BuiltIn.Editor` に替えて MOD のビルドを失敗させ、アプリのビルドが始まらず、理由がログに出ることを確かめて、戻す

## 8. MOD の読み込み

- [x] 8.1 `Hmcs.Mods.Host` の asmdef と、`ModLoader`、`ModLoadResult`、`LoadedMod`、`ModLoadFailure` を、design.md の 6 のとおりに作る。`Hmcs.Mods.Tests.Editor` で、一時のフォルダーに手で作ったファイルを置き、「渡されたフォルダーがない」「MOD ではないフォルダー」「フォルダーの名前の順に読む」「宣言のファイルが壊れている」のうち壊れた側、「DLL がない」「アセットをまとめたファイルがない」「識別子がフォルダーの名前と違う」「読み込みの前に止める」のテストが通ることを確かめる。失敗の理由の文に、足りない DLL の名前が入っていることも確かめる
- [x] 8.2 `Hmcs.Mods.Tests.Player` の asmdef を作り、`Hmcs.Characters.Tests.Player` のテスト用のヒューマノイドを見せる。成果物がなければ、メニューの名前を入れた文で失敗する前置きを書く。エディターのプレイモードで、同梱の `builtin` を読み、「MOD が 1 つある」「行動を持つ MOD」「同じ名前のアセンブリが、すでに読まれている」「片付けてから、もう一度読み込む」「識別子と説明」のテストが通ることを確かめる。壊れた MOD と `builtin` を並べたフォルダーで、「宣言のファイルが壊れている」の、正しい MOD が読み込まれる側も確かめる
- [x] 8.3 同じテストのアセンブリで、読み込んだ `eat` を、`CharacterBody` と `ActionRunner` で、テスト用のヒューマノイドに実行する。「ご飯を食べる行動は、持ち時間の間、食べるしぐさをくり返す」の 4 つのシナリオのテストが、エディターのプレイモードで通ることを確かめる
- [x] 8.4 8.2 と 8.3 のテストを、Windows のプレイヤーで実行する。すべて通ることと、「MOD で定義した行動を読む」「同梱した DLL から読む」のとおり、`eat` の型のアセンブリの場所が、同梱の成果物の DLL であることのテストが通ることを確かめる。実行の前後で `git status` を比べ、関係のない書き換えを戻す

## 9. アプリにつなぐ

- [x] 9.1 `EntryPoint.Mods.cs` を作り、design.md の 10 のとおり、起動のときに `StreamingAssets/Mods` を読んで行動を登録し、ログを出し、終わるときに片付ける。`Hmcs.App` の asmdef に `Hmcs.Mods.Host` と `Hmcs.Mods` の参照を足す。Windows のアプリをビルドし、API キーの環境変数を渡さずに起動して（`Builds/Windows/Homunculus.exe` を直接起動する。キーがなければ、AI には頼まない）、ログに `MOD を読み込んだ: builtin（行動 1 個）` と `登録した行動: idle, think, sleep, eat` が出ることを確かめる（「起動すると、ご飯を食べる行動が登録されている」「シーンでつないだ行動と並ぶ」）。アプリを終える
- [x] 9.2 ビルドしたアプリの `StreamingAssets/Mods` を一時的に別の名前にして、同じように起動し、アプリが止まらず、MOD が見つからないという警告と、ビルドのメニューの名前がログに出ることを確かめて、名前を戻す（「組み込みの MOD の成果物がない」）。`eat.asset` の識別子を一時的に `idle` にしてアプリをビルドし直し、同じように起動して、その行動が登録されず、重なった識別子が警告に出て、登録した行動が `idle, think, sleep` であることを確かめる（「識別子が重なる行動」）。識別子を戻して、MOD をビルドし直す
- [x] 9.3 `PRODUCT.md` を design.md の 11 のとおりに書き直す。Evidence on Hand に、体の実装、MOD のビルドと読み込み、組み込みの MOD の場所、`Assets/Mods/` を直したらメニューからビルドすること、を足す。「コードを含まない拡張」という段が残っていないことを、検索で確かめる

## 10. 通しの確認

- [x] 10.1 `Builds/Windows/` を消してから、`WindowsAppLauncher` のビルドの処理だけを呼び、`Builds/Windows/Homunculus_Data/StreamingAssets/Mods/builtin/` に成果物の 3 つがあることと、`Builds/Windows/Homunculus_Data/Managed/` に `Hmcs.Mods.BuiltIn.dll` がないことを確かめる（「ビルドしたアプリに成果物がある」「アプリ本体にアセンブリがない」）
- [x] 10.2 エディットモードとプレイモードのすべてのテストを続けて実行し、失敗が 0 件で、1.2 で控えた件数から減っていないことを確かめる。コンパイルの警告とコンソールのエラーがないことも確かめる
- [ ] 10.3 利用者に聞いてから、`SampleScene` をエディターで再生する。読み込んだ VRM に、`eat` の行動を 10 秒の持ち時間で実行させ（エディターのコマンドから、シーンのキャラクターの `Animator` で `CharacterBody` と `ActionRunner` を作って実行する）、スクリーンショットで、キャラクターが食べるしぐさをし、終わると元の姿勢に戻ることを確かめる（「VRM のキャラクターが動く」）。戻した直後の揺れものの動きが気になる大きさなら、利用者に知らせる。ログに、MOD を読み込んだ 1 行が出ていることも確かめる
- [x] 10.4 変えた C# を Rider で検査し、名前空間と公開の範囲の警告がないことを確かめる。`Packages/.../Editor/Mods/` と `Assets/Mods/` の名前空間に警告が出たら、`homunculus.sln.DotSettings` で合わせる。`Hmcs.Mods.Host` が `Hmcs.Actions.Host` を、`Hmcs.App` とテストのプレイヤーのアセンブリが `Hmcs.Mods.BuiltIn` を、参照していないことを asmdef で確かめる
- [ ] 10.5 仕様の 4 つのすべてのシナリオに、対応するテストか確認の記録があることを突き合わせる。`git status` で、この変更の文書、SDK のパッケージ、`Assets/Mods/`、`Assets/Scripts/` の `Mods`、`Characters`、`Actions`、`Living/Tests`、`App`、`Assets/StreamingAssets/`、`.gitignore`、`.claude/rules/csharp.md`、`PRODUCT.md`、`homunculus.sln.DotSettings` のほかに、この変更による変更がないことを確かめる
