# Design

## Context

動機は proposal.md の Why にある。ここには、設計を決めるのに要る、今の姿と、調べたことだけを書く。

### 今の姿（コミット `a5131c8`）

- SDK の `Hmcs.Mods.Editor` には、`ModDefinition`（宣言のアセット）と `ModBuilder`（ビルド）がある。`ModBuilder.Build(mod, outputRoot, target)` は、どの MOD にも、どの出力先にも使える。
- 作者が触れる口は、`ModDefinition` の `[ContextMenu("ビルド (Windows)")]` だけである。出力先は `Builds/Mods`、対象は Windows に決まっている。
- まとめてビルドする口は、アプリの `Hmcs.App.Editor` の `BuiltInMods` にある。`Assets/Mods` の下の宣言を探し、`Assets/StreamingAssets/Mods` にビルドする。最初の失敗で止まる。
- アプリの `EntryPoint.Mods.cs` は、`Application.streamingAssetsPath/Mods` だけを、`ModLoader.LoadAllAsync(rootFolder)` で読む。
- `ModLoader` は、MOD の識別子がフォルダーの名前と違えば、その MOD を失敗にする。つまり、フォルダーの名前が、識別子である。
- `ModBuilder` は、前の成果物を消してから、新しい成果物を写す（`Replace`）。消す途中で失敗すると、前の成果物が欠ける。
- アセットをまとめたファイルは、どの MOD も、`assets` という同じ名前でビルドしている。
- アプリの会社名と製品名は、`DefaultCompany` と `homunculus` である。Windows のデータの保存先は `%USERPROFILE%\AppData\LocalLow\DefaultCompany\homunculus\` で、データベースもここにある。
- SDK の内側の型を、テストに見せる仕組み（`InternalsVisibleTo`）は、SDK にはない。SDK のテストは、アプリの `Assets/Scripts/Mods/Tests/` にある。

### 先行例（2026-12-15 に、公開の文書を調べた）

| SDK | MOD の宣言 | ビルドの口 | 出力先と、アプリで試す道 |
|---|---|---|---|
| Warudo | フォルダー（メニュー「Warudo → New Mod」で作る） | メニュー「Warudo → Build Mod」。設定は「Mod Settings」の画面 | 「Mod Export Directory」をアプリのデータのフォルダーに向けると、ビルドがそこへ直接出る。アプリが自動で読み直す |
| Marrow SDK（BONELAB） | アセット（Pallet） | Pallet のインスペクターの「Pack Pallet」→「Pack for PC」「Pack for Quest」 | ビルドのあと、ファイルの画面が開く。インスペクターに「Install for BONELAB on PC」が出て、ゲームの MODS のフォルダー（LocalLow の下）へ写す |
| ThunderKit | アセット（Manifest。アセンブリの定義、アセットバンドル、ファイルを持つ） | 別のアセット（Pipeline）に手順を並べて「Execute」。ツールバーからも呼べる | 手順の 1 つとして、ゲームのプラグインのフォルダーへ写す。ゲームの場所は、設定で実行ファイルを選ぶ |
| Blade & Sorcery SDK | Addressables のグループ | 専用のウィンドウ。一覧にチェックを入れて「Build and Export」 | ゲームの `StreamingAssets/Mods/<名前>` へ直接写す |
| Ravenfield | 開いているシーン | メニュー「Ravenfield Tools → Map → Export Open Scene as Map」 | 「Set Game Executable」で、ゲームの場所を教えておく |
| Cities: Skylines II | C# のプロジェクトのひな形 | IDE のビルド | ビルドのあと、LocalLow の下の `Mods/<名前>` へ写す（第三者の記述） |

読み取ったこと:

1. 宣言がアセットの SDK は、そのインスペクターに、ビルドのボタンを置く。
2. どの SDK も、ビルドの結果を、アプリの MOD のフォルダーへ直接入れる道を持つ。
3. アプリのデータのフォルダーを使う SDK は、ゲームの場所を探す設定が要らない。インストール先を使う SDK は、要る。
4. 調べた範囲では、フォルダーに置かれた MOD を、確認なしで読む。ビルドして起動まで行うものは、見つからなかった。
5. Warudo は、出力先の設定が消える不具合を、文書に書いている。アセンブリの定義と `ScriptableObject` も使えない。

出典: docs.warudo.app の modding と scripting のページ、github.com/StressLevelZero/MarrowSDK の wiki、github.com/PassivePicasso/ThunderKit と risk-of-thunder.github.io の R2Wiki、kaidevvy.github.io/BasSDK、ravenfieldgame.com/modding.html。

### まだ確かめていないこと

実装の最初（tasks.md の 2）に確かめた。2026-12-15 の結果である。

| # | 確かめたこと | 結果 |
|---|---|---|
| 1 | 別々にビルドした 2 つの MOD の、アセットをまとめたファイルを、同時に開けるか | **開けない。** `builtin` と一時の MOD を、今の `ModBuilder` でビルドして続けて開くと、2 つ目が null になり、「The AssetBundle 'assets' can't be loaded because another AssetBundle with the same files is already loaded.」が出る。Decisions の 12 のとおりに直す |
| 2 | アプリが成果物を開いている間に、成果物のフォルダーの名前を変えようとすると、失敗するか | **失敗しない。** Windows で、MOD を読んだアプリが動いている間に、成果物のフォルダーの名前を変えることも、読まれている DLL を消すことも、フォルダーごと消すことも、できた。アプリは動き続けた。エディターで、アセットバンドルを開いたままでも、同じだった。Unity と Mono は、ファイルを、名前替えと削除を許す形で開いている。Decisions の 8 を、この事実に合わせて直した |
| 3 | このプロジェクトの `.gitignore` が、`UserSettings/` を除いているか | 除いている（`/[Uu]ser[Ss]ettings/`）。何も足さない |

## Goals / Non-Goals

**Goals:**

- SDK だけを入れたプロジェクトで、作者が、MOD をビルドして、この PC のアプリに入れられる。
- 組み込みの MOD のビルドが、作者と同じ部品を通る。
- ビルドの本体（`ModBuilder.Build`）の約束（成果物の中身、断るビルド）は、変えない。
- 画面の後ろの判断（何が間違いか、どこに出すか、どの OS 向けか）は、画面なしでテストできる。

**Non-Goals:**

- 画面のテストの自動化。インスペクターとウィンドウは、手で確かめる。
- エディターの UI を、UI Toolkit で作ること。
- 動いているアプリへの読み込み直し。Mono は、読んだアセンブリを外せない。
- 利用者の MOD と、アプリやほかの MOD とで、アセンブリの名前が重なったときの扱い（Risks）。

## Decisions

### 1. 型の配置

| 置き場所 | 型 | 公開 | 役目 |
|---|---|---|---|
| SDK `Hmcs.Mods`（Runtime） | `UserMods` | 公開 | 利用者の MOD のフォルダーの名前（`Mods`）。アプリと SDK が、同じ定数を読む |
| SDK `Hmcs.Mods.Editor` | `ModBuilder`（今ある） | 公開 | ビルドの前の確かめ（`FindProblems`）を足す。成果物の入れ替え方を直す |
| 〃 | `ModDefinition`（今ある） | 公開 | 歯車のメニューを消す |
| 〃 | `ModBuildRunner` | 公開 | 宣言を探す。1 つ、または複数をビルドして、結果をログに出す。アプリに入れる |
| 〃 | `AppUserMods` | 公開 | この PC の、アプリの利用者の MOD のフォルダーの場所 |
| 〃 | `ModBuildSettings` | 内側 | 作者ごとの設定（出力先、対象の OS） |
| 〃 | `ModDefinitionEditor` | 内側 | 宣言のインスペクター |
| 〃 | `ModBuildWindow` | 内側 | MOD の一覧のウィンドウ |
| 〃 | `ModBuildControls` | 内側 | インスペクターとウィンドウが共に使う、出力先と対象の OS の欄と、フォルダーを開くボタン |
| アプリ `Hmcs.Mods.Host` | `ModLoader`、`LoadedMod`（今ある） | 公開 | 複数のフォルダーを読む。読んだフォルダーを持つ |
| アプリ `Hmcs.App` | `EntryPoint.Mods.cs`（今ある） | — | 同梱と、利用者の、2 つのフォルダーを渡す |
| アプリ `Hmcs.App.Editor` | `BuiltInMods`（今ある） | 内側 | `ModBuildRunner` を呼ぶだけにする |

- `ModBuildRunner` と `AppUserMods` を公開にするのは、作者が、自分のビルドの手順（バッチのスクリプトなど）から呼べるようにするためである。`BuiltInMods` が、その最初の使い手である。
- 設定と画面は、内側にする。外から変える理由がまだない。
- `Hmcs.Mods.Editor` に、`InternalsVisibleTo("Hmcs.Mods.Tests.Editor")` を足す。設定の判断（既定の値、選べる OS、出力先の断り）を、画面なしでテストするためである。見えるのはエディターの中だけで、アプリの成果物には入らない。

### 2. ビルドの前の確かめを、`ModBuilder` から取り出す

- `ModBuilder.FindProblems(ModDefinition mod)` を足す。ビルドを断られる間違いを、文の並びで返す。間違いがなければ、空である。
  - 宣言が、アセットとして保存されていない。
  - 識別子が、決まりに合わない。
  - アセンブリの並びに、何も選んでいない欄がある。
- 今ある `RequireValid` は、`FindProblems` の最初の 1 つを、今と同じ `ArgumentException` で投げる。文は変えない。
- インスペクターとウィンドウは、`FindProblems` と、今ある `FindActionAssets` を呼んで、間違いと、行動のアセットの数を出す。画面は、判断を持たない。
- 行動のアセットが 0 個であることは、間違いにしない。ビルドは今も通り、成果物も読める。画面が、注意として出す。
- 対象の OS 向けにコンパイルされないアセンブリ（エディター専用など）は、コンパイルするまで分からない。これは、今までどおり、ビルドのときに断る。

**ほかの手:** 画面の側で、同じ確かめをもう一度書く。→ 決まりが 2 か所になる。採らない。

### 3. `ModBuildRunner` が、探す、ビルドする、知らせる、を受け持つ

```csharp
public static class ModBuildRunner
{
    public static BuildTarget EditorTarget { get; }
    public static IReadOnlyList<string> FindModPaths(params string[] folders);
    public static bool TryBuild(string modPath, string outputRoot, BuildTarget target);
    public static bool TryBuildAll(IEnumerable<string> modPaths, string outputRoot, BuildTarget target);
    public static bool TryInstallAll(IEnumerable<string> modPaths);
}
```

- `FindModPaths` は、渡したフォルダーの下の `ModDefinition` のアセットのパスを、パスの順（`StringComparer.Ordinal`）に返す。何も渡さなければ、`Assets` の下すべてである。
- `TryBuild` は、パスから宣言のアセットを読み、`ModBuilder.Build` を呼ぶ。できたら、成果物の場所をログに出して `true`、断られたら、理由をエラーのログに出して `false` を返す。ログの頭は `[Mods]` である。
- `TryBuildAll` は、順に `TryBuild` を呼ぶ。失敗しても、残りを続ける。すべてできたときだけ `true` を返す。最後に、何個のうち何個できたかを、1 行で出す。
- `TryInstallAll` は、`TryBuildAll(modPaths, AppUserMods.Folder, EditorTarget)` である。
- 宣言を、アセットではなくパスで受け取る。ビルドの間に、Unity が宣言のアセットを読み込み直すことがあり、前の参照は破棄された扱いになる（`add-builtin-mod` の design.md の 14）。MOD ごとに、パスから読み直す。
- `EditorTarget` は、Windows のエディターなら `StandaloneWindows64`、macOS のエディターなら `StandaloneOSX` である。ほかの OS では、`PlatformNotSupportedException` で終わる。
- 捕まえる例外は、`ArgumentException` と `InvalidOperationException` である。`ModBuilder` が断るときの 2 つで、ほかは、道具の不具合として、そのまま上げる。

**ほかの手:** 複数の MOD で、スクリプトのコンパイルを 1 回にまとめる。→ `ModBuilder` の作りを変える。MOD が増えて、時間が困ってから行う。今は、MOD ごとに数十秒かかる。

### 4. 設定は、プロジェクトの `UserSettings/` に持つ

- `ModBuildSettings` は、`ScriptableSingleton<ModBuildSettings>` で、`[FilePath("UserSettings/Hmcs.ModBuildSettings.asset", FilePathAttribute.Location.ProjectFolder)]` を付ける。Unity の、作者ごとの設定の置き場所である。
- 持つものは 2 つである。
  - 出力先（文字列）。空なら、`ModBuilder.DefaultOutputRoot`（`Builds/Mods`）である。プロジェクトの中のフォルダーは、プロジェクトから見たパスで持つ。プロジェクトを動かしても、そのまま使える。
  - 対象の OS。入れていなければ、`ModBuildRunner.EditorTarget` である。
- 出力先として、`Assets/` と `Packages/` の下は、断る。Unity が、成果物の DLL を、プラグインとして読むからである。同じ名前のアセンブリが 2 つになる。`Assets/StreamingAssets/` の下だけは、断らない。Unity は、そこの DLL を読まない（`add-builtin-mod` で確かめた）。
- 断るのは、設定の画面だけである。`ModBuildRunner` と `ModBuilder` は、渡された出力先に、そのままビルドする。
- 選べる対象の OS は、`StandaloneWindows64` と `StandaloneOSX` のうち、`BuildPipeline.IsBuildTargetSupported` が真のものである。覚えていた OS が、今のエディターで選べないときは、`EditorTarget` に戻す。
- 判断（空のときの既定、断る出力先、選べる OS）は、値を受け取って答える、静的なメソッドにする。テストは、それを呼ぶ。作者の設定のファイルは、書き換えない。

**ほかの手:**

- 宣言のアセットに、出力先を書く。→ 出力先は、人と PC によって違う。Git に入り、人ごとに書き換え合う。採らない。
- `EditorPrefs`。→ PC ごとで、プロジェクトごとではない。別のプロジェクトの MOD と、出力先が混ざる。採らない。

### 5. インスペクターとウィンドウは、IMGUI で作る

- `ModDefinitionEditor`（`[CustomEditor(typeof(ModDefinition))]`）が出すもの、上から順に:
  1. 今ある欄（識別子、アセンブリ）。
  2. 間違い（`HelpBox` のエラー）か、行動のアセットの数（情報）。行動が 0 個なら、注意。
  3. 出力先と、対象の OS（`ModBuildControls`）。
  4. ボタン「ビルド」「ビルドしてアプリに入れる」。
  5. ボタン「出力先を開く」「アプリの MOD のフォルダーを開く」。
- ビルドのボタンを選べないのは、間違いがある、再生中か再生に入るところ、スクリプトのコンパイル中、複数のアセットを選んでいる、のどれかのときである。
- ボタンは、その場ではビルドしない。`EditorApplication.delayCall` で、次の更新に回す。インスペクターの描画の途中で、コンパイルとアセットバンドルのビルドを呼ぶと、Unity の描画の状態が壊れる。
- `ModBuildWindow` は、メニュー「Homunculus/MOD のビルド」で開く。
  - `ModBuildRunner.FindModPaths()` の結果を、行にする。行には、チェック、識別子、アセットのパス（押すと、プロジェクトのウィンドウで示す）、間違いか行動の数を出す。
  - 下に、出力先と対象の OS、ボタン「選んだものをビルド」「選んだものをアプリに入れる」「出力先を開く」「アプリの MOD のフォルダーを開く」を出す。
  - チェックは、アセットの GUID で覚える。開いたときは、すべてにチェックが入っている。
  - 一覧は、プロジェクトが変わったとき（`EditorApplication.projectChanged`）に、作り直す。
  - 宣言が 1 つもなければ、メニュー「Assets → Create → Homunculus → MOD」で作れることを出す。
- フォルダーを開くのは、`EditorUtility.OpenWithDefaultApp` である。なければ、先に作る。`EditorUtility.RevealInFinder` は、親のフォルダーを開いて、そのフォルダーを選ぶだけだった（Windows で確かめた）ので、使わない。

**ほかの手:** UI Toolkit。→ 画面が 2 つで、欄は数個である。IMGUI なら、SDK に、画面の資産（UXML、USS）を持ち込まずに済む。画面が育ってから、移す。

### 6. アプリの MOD のフォルダーの場所は、SDK が計算する

- アプリは、利用者の MOD を、`Application.persistentDataPath` の下の `UserMods.FolderName`（`Mods`）から読む。
- 作者のプロジェクトでは、`Application.persistentDataPath` は、作者のプロジェクトの会社名と製品名から決まるので、使えない。`AppUserMods.Folder` は、アプリの会社名（`DefaultCompany`）と製品名（`homunculus`）を定数で持ち、OS ごとに、同じ場所を組み立てる。
  - Windows: `%USERPROFILE%\AppData\LocalLow\<会社名>\<製品名>\Mods`。`LocalLow` は、`Environment.SpecialFolder.LocalApplicationData` に `Low` を付けて得る。
  - macOS: `~/Library/Application Support/<会社名>/<製品名>/Mods`。
- アプリのプロジェクトでは、エディターの `Application.persistentDataPath` が、ビルドしたアプリと同じ場所になる。テストが、`AppUserMods.Folder` と `Path.Combine(Application.persistentDataPath, UserMods.FolderName)` が同じであることを確かめる。会社名か製品名を変えて、SDK の定数を変え忘れると、このテストが落ちる。

**ほかの手:**

- 作者に、アプリの実行ファイルの場所を選ばせる（Ravenfield、ThunderKit）。→ データの保存先は、アプリの場所によらない。設定が 1 つ減る。採らない。
- アプリのインストール先の `StreamingAssets/Mods` に入れる（Blade & Sorcery）。→ 同梱の MOD と混ざる。インストール先は、書けないことがある。採らない。

### 7. 「アプリに入れる」は、アプリのフォルダーを出力先にした、ビルドである

- `ModBuilder.Build(mod, AppUserMods.Folder, ModBuildRunner.EditorTarget)` を呼ぶ。写す処理は、別に作らない。
- 対象の OS は、設定によらず、エディターの OS である。同じ PC のアプリが読むからである。
- 配るための成果物（設定の出力先）と、試すための成果物（アプリのフォルダー）は、別のビルドである。両方が要るときは、2 回ビルドする。

**ほかの手:** 出力先にビルドしてから、アプリのフォルダーへ写す（Marrow SDK の「Install」）。→ 対象の OS を macOS にしていると、Windows のアプリに、読めない成果物が入る。写す前に OS を確かめる分岐が要る。採らない。

### 8. 成果物は、フォルダーの名前を変えて、入れ替える

今の `Replace` は、前の成果物を消してから、新しいものを写す。前の成果物のファイルを、ほかのプログラムが、消せない形で開いていると、消せるファイルだけが消えて、成果物が欠ける。次の順に変える。

1. 前の成果物があれば、同じ親のフォルダーの中で、別の名前（`<識別子>.old-<乱数>`）に変える。変えられなければ、何も変わっていないので、`InvalidOperationException` で断る。文は、「前の成果物を入れ替えられません。ほかのプログラムが、中のファイルを開いています。閉じてから、やり直してください。」の意味にする。
2. 新しい成果物を、元の名前で写す。失敗したら、写しかけを消し、前の成果物を元の名前に戻して、断る。
3. 別の名前にした前の成果物を、消す。

- 別の名前のフォルダーには、宣言のファイルがあるので、残ると、アプリが MOD として読もうとする。識別子がフォルダーの名前と違うので、失敗として飛ばされるだけだが、3 で必ず消す。消せなかったときは、警告を出す。
- 動いているアプリは、入れ替えを妨げない（Context の表の 2）。Unity と Mono は、成果物のファイルを、名前替えと削除を許す形で開く。入れ替えはでき、動いているアプリは、前に読んだものを使い続け、次の起動で新しいものを読む。前のファイルは、消したあとも、アプリが閉じるまで、アプリからは読める。
- だから、アプリが動いているかどうかは、調べない。「アプリに入れる」は、終わったときに、動いているアプリには起動し直すまで効かないことを、ログに 1 行出す。
- 断るのは、ほかのプログラムが、名前替えを許さない形で、中のファイルを開いているときだけである。フォルダーの名前を先に変えるので、そのときも、前の成果物は欠けない。

### 9. `ModLoader` は、複数のフォルダーを、渡した順に読む

- `LoadAllAsync(IReadOnlyList<string> rootFolders, CancellationToken cancellationToken)` を足す。今ある、フォルダーを 1 つ受け取る口は、これを呼ぶ形で残す。
- フォルダーごとに、今までと同じ決まり（宣言のファイルを持つ直下のフォルダーを、名前の順に）で読む。結果は、1 つにまとめて返す。
- 先に読んだフォルダーに、同じ名前の MOD のフォルダーがあったら、あとのものは、宣言のファイルも読まずに、失敗（`InvalidDataException`）として返す。文には、識別子と、先にあったフォルダーを入れる。
- 重なりを、フォルダーの名前で見る。識別子は、フォルダーの名前と同じでなければならないので、宣言のファイルを読まなくても、識別子が分かる。
- 先のものが、読めたかどうかは、見ない。同梱の MOD が壊れていても、同じ識別子の利用者の MOD は、代わりにならない。同梱の識別子は、同梱のもの、と決まる。
- `LoadedMod` に、読んだフォルダー（`Folder`）を足す。アプリが、同梱と利用者のどちらかを、ログに出すのに使う。

**ほかの手:** `EntryPoint` が、`LoadAllAsync` を 2 回呼び、あとで重なりを捨てる。→ 捨てる前に、DLL とアセットを読んでしまう。採らない。

### 10. `EntryPoint` は、同梱のフォルダーと、利用者のフォルダーを渡す

- 利用者のフォルダーは、`Path.Combine(Application.persistentDataPath, UserMods.FolderName)` である。読む前に、なければ作る。作れなければ、警告を 1 行出して、続ける。
- `ModLoader` に、同梱、利用者の順で渡す。
- ログ:
  - 起動のとき、利用者のフォルダーの場所を、1 行出す。作者が、場所を知る手がかりになる。
  - 読み込んだ MOD の行に、どちらのフォルダーかを足す。`[App] MOD を読み込んだ: sample（行動 1 個、利用者のフォルダー）`。
  - 今ある「MOD が 1 つも見つからない」の警告は、同梱のフォルダーに MOD が 1 つもないときだけ出す。文は、同梱の MOD のことだと分かるように直す。利用者の MOD がないことは、普通なので、警告にしない。
- 登録の順と、識別子が重なる行動を飛ばす処理は、今のままである。同梱を先に読むので、同梱の行動が残る。
- エディターで再生したときも、同じ 2 つのフォルダーを読む。アプリのプロジェクトでは、エディターの `persistentDataPath` が、ビルドしたアプリと同じだからである。

### 11. `BuiltInMods` は、`ModBuildRunner` を呼ぶだけにする

- `TryBuildAll(target)` は、`ModBuildRunner.TryBuildAll(ModBuildRunner.FindModPaths("Assets/Mods"), "Assets/StreamingAssets/Mods", target)` を呼び、`AssetDatabase.Refresh()` を呼んで、結果を返す。
- メニューの名前（「Homunculus/組み込みの MOD をビルド」）、エディターの OS 向けにビルドすること、アプリのビルドの前に走ること（`WindowsAppLauncher`）は、変えない。
- 変わること: ログの頭が `[App]` から `[Mods]` になる。最初の失敗で止まらず、残りもビルドする。結果（1 つでも失敗したら `false`）は同じである。
- `ModAssemblyFilter` は、変えない。
- `EatClipGenerator` は、触らない。

### 12. アセットをまとめたファイルを、MOD ごとに違う名前でビルドする（確かめてから）

- Unity は、アセットバンドルの中の名前が同じファイルを、2 つ同時には開かない。中の名前は、ビルドのときのバンドルの名前から決まる、と考えている。今は、どの MOD も `assets` でビルドしているので、2 つ目の MOD が開けないおそれがある。
- tasks.md の 2 で、別々にビルドした 2 つの MOD を、同時に開いて確かめる。
- 開けなければ、`ModBuilder` が、バンドルの名前を、MOD の識別子から作る。識別子の文字はそのまま使わず、識別子の SHA-1 の 16 進の頭 16 文字に、`hmcs-mod-` を付ける。識別子に入れられる `.` が、バンドルの名前では、別の意味（バリアント）に読まれるからである。
- 成果物の中の、ファイルの名前と置き場所（`<OS>/assets`）は、変えない。ビルドしたファイルを、その名前で写す。`ModLoader` と、成果物の約束（`mod-build`）は、変わらない。
- 開けるなら、何も変えない。結果を、Context の表に書く。

### 13. `PRODUCT.md` を直す

- 「利用者が入れる拡張は、入れるときに利用者に確かめ、自動では更新しない。」を、次の意味に書き直す。
  - 利用者の拡張は、アプリのデータの保存先の下の `Mods` のフォルダーに置く。アプリは、置かれた拡張を、起動のときに、確かめずに読む。フォルダーに置いた人が、入れたものとして扱う。
  - アプリは、拡張を、自分で取ってきたり、更新したりしない。
  - アプリの画面から拡張を入れる操作を作るときは、そのときに利用者に確かめる。
- 「まだ決めていないこと」の「拡張の配り方と、利用者が入れる手順」は、残す。置き場所が決まったことだけを、書き足す。
- Evidence on Hand に、作者の道具（インスペクター、一覧のウィンドウ、アプリに入れる）と、利用者のフォルダーの読み込みを足す。確かめた OS も書く。

### 14. SDK の版を 0.5.0 に上げる

- 公開の型が増える（`UserMods`、`ModBuildRunner`、`AppUserMods`、`ModBuilder.FindProblems`）。消えるのは、`ModDefinition` の歯車のメニューだけで、公開の API は消えない。

### 15. テスト

| 置き場所 | 動かし方 | 確かめること |
|---|---|---|
| `Mods/Tests/Editor`（今ある） | エディットモード | `FindProblems` の 3 つの間違いと、間違いのない場合。`FindModPaths` の、フォルダーの絞り込みと順。`TryBuildAll` の、間違った MOD だけを渡した場合（どれも断られ、残りも試され、`false`）。設定の判断（既定の出力先、既定の OS、断る出力先、選べない OS からの戻り）。`AppUserMods.Folder` が、アプリの読む場所と同じこと。`ModLoader` の、複数のフォルダー（渡した順、識別子の重なり、先のものが壊れていても代わりにならない、1 つ目がない） |
| `Mods/Tests/Player`（今ある） | エディターのプレイモードと、Windows のプレイヤー | 同梱のフォルダーと、同梱の `builtin` を写したフォルダーを、続けて渡す。`builtin` は 1 回だけ読まれ、2 つ目は、識別子の重なりとして返る |
| 手で確かめる | エディター | インスペクターとウィンドウの表示と操作。設定が、開き直しても残ること。宣言のアセットが変わらないこと |
| 手で確かめる | ビルドしたアプリ（API キーなし） | 別にビルドした MOD をアプリに入れて、起動のログで、読み込みと登録を見る。アプリが動いている間の「アプリに入れる」で、成果物が入れ替わり、アプリが動き続けること |
| 手で確かめる | SDK だけのプロジェクト（`hmcs-mod-spike/sdk-check`） | アプリのプロジェクトの外で、宣言を作り、`ModBuildRunner` でアプリに入れられること |

- ビルドの通し（コンパイルしてアセットバンドルを作る）は、今までどおり、自動のテストにしない。`TryBuildAll` のテストは、コンパイルまで進まない、断られる MOD だけで行う。
- 成果物の入れ替え（Decisions の 8）は、`ModBuilder` の内側のメソッドを、`InternalsVisibleTo` でテストから呼ぶ。出力先のファイルを 1 つ開いたままにして、入れ替えが断られ、ファイルがすべて残ることを確かめる（Windows）。
- 設定のテストは、判断のメソッドだけを呼ぶ。作者の設定のファイルは、読みも書きもしない。
- 利用者のフォルダーを使う確認は、この PC の、本物のデータの保存先に書く。始める前に、フォルダーの中身を控え、確認のために置いたものだけを、終わりに消す。

## Risks / Trade-offs

- [利用者のフォルダーに書けるものは、アプリの中で、アプリと同じ権限のコードを動かせる] → 利用者が決めた（2026-12-15）。調べた SDK のアプリは、どれも同じである。`PRODUCT.md` に書く。アプリは、このフォルダーに、自分では何も入れない。
- [エディターでアプリを再生したときも、本物の利用者のフォルダーを読む。試しに入れた MOD が残っていると、開発中のアプリに、その行動が混ざる] → 起動のログに、読んだ MOD と、どちらのフォルダーかが出る。確認のために入れた MOD は、タスクの終わりに消す。
- [アプリが動いている間に入れた MOD は、起動し直すまで効かない。作者は、入れたのに変わらない、と見える] → 「アプリに入れる」のログに、起動し直すと読まれることを書く。
- [アプリのプロジェクトのエディターで再生すると、利用者の MOD の DLL を、エディターが読んだままになる。入れ替えても、スクリプトを読み込み直すまで、エディターは前の DLL を使う] → 受け入れる。作者のプロジェクトでは、アプリを再生しないので、起きない。
- [利用者の MOD の DLL が、アプリか、ほかの MOD のアセンブリと同じ名前だと、`ModLoader` は、先に読まれているほうを使う。その MOD の型は見つからず、行動が 0 個になる] → この変更では扱わない。起動のログの「行動 0 個」で分かる。利用者が入れる手順を作る変更で、断るかどうかを決める。
- [会社名が Unity の既定の `DefaultCompany` のままである。変えると、データの保存先も、利用者の MOD のフォルダーも動く] → この変更では変えない。変えるときは、SDK の定数も変える。変え忘れは、テストが見つける。
- [まとめてビルドすると、MOD ごとに、プロジェクトのすべてのスクリプトをコンパイルする] → 受け入れる。組み込みの MOD は、今は 1 つである。
- [IMGUI の画面は、自動でテストしない] → 判断を、画面の外（`ModBuilder`、`ModBuildRunner`、設定の静的なメソッド）に置き、そこをテストする。画面は、手で確かめる。
- [macOS では、ビルドも、フォルダーの場所も、読み込みも、確かめていない] → これまでと同じく、未確認のまま残す。`PRODUCT.md` に書く。
- [出力先を `Assets/` の下にすると、Unity が成果物の DLL を読む] → 設定の画面で断る。スクリプトから呼ぶ口は、断らない。`BuiltInMods` が、`Assets/StreamingAssets/` に出すからである。
- [歯車のメニュー「ビルド (Windows)」がなくなる] → 使っていたのは、このプロジェクトの確認だけである。インスペクターのボタンが替わりになる。

## 実装で分かって、決めたこと

- インスペクターと一覧が出す、宣言の状態（間違い、行動の数、ビルドできるかどうか）を、`ModBuildState` に切り出した。2 つの画面が、同じ文を出す。エディットモードのテストがある。
- `ModBuildRunner` のエラーのログは、例外の文の 1 行目だけを出す。引数の例外は、2 行目に引数の名前（`Parameter name: mod`）を足すからである。
- フォルダーを開くのは、`EditorUtility.OpenWithDefaultApp` にした（Decisions の 5 に書いた）。
- 一覧のウィンドウは、幅の下限を 420×240 にした。行のパスは、幅の下限を 0 にして、長いパスが行を広げないようにした。広がると、横のスクロールが出て、知らせの文が切れた。
- `EntryPoint` は、利用者のフォルダーのパスを、`Path.GetFullPath` で区切りをそろえてから、ログに出す。飛ばした MOD の行にも、どちらのフォルダーかを出す。
- 同じアセンブリ（中身が同じ DLL）を使う 2 つの MOD（`alpha` と `check`）は、どちらも読めて、どちらの行動も登録された。Risks の「アセンブリの名前が重なる」は、中身が違う DLL のときの話である。
- ビルドしたアプリでも、同梱の MOD と利用者の MOD 2 つ（アセットをまとめたファイルが 3 つ）を、同時に開けた（Decisions の 12 の直しが、アプリでも効いている）。
- インスペクターとウィンドウのボタンは、エディターのコマンドからは押せなかった（クリックのイベントが、IMGUI の描画に届かなかった）。ボタンが呼ぶ処理（`ModDefinitionEditor` の `Build` と `Install`、`ModBuildWindow` の `BuildChecked`）を、直接呼んで確かめた。ボタンを選べるかどうかは、スクリーンショットで確かめた。
- 再生中のインスペクターのスクリーンショットは、撮れなかった（再生に入ると、アセットの選択が外れた）。再生中にボタンが選べないことは、同じ条件（`ModBuildControls.CanBuildNow`）を使う一覧のウィンドウのスクリーンショットと、その値が `false` であることで確かめた。
- 「エディターを開き直す」は、スクリプトの読み込み直しのあとに、出力先が残ることで確かめた。エディターを閉じて開き直す確認は、行っていない。
- Windows のプレイヤーのテストと、アプリのビルドは、`ProjectSettings/ProjectSettings.asset` と `Assets/Settings/UniversalRenderPipelineGlobalSettings.asset` を書き換えた。この変更と関係がないので、どちらも戻した。

## Migration Plan

- データの移し替えはない。アプリは、次の起動で、データの保存先に `Mods` のフォルダーを作る。
- 組み込みの MOD の成果物は、ビルドし直す（メニュー「Homunculus/組み込みの MOD をビルド」）。Decisions の 12 でバンドルの名前を変えたときは、必ずビルドし直す。
- 戻すときは、この変更のコミットを戻す。作られた `Mods` のフォルダーは、残っても害がない。

## Open Questions

- 利用者の MOD と、アプリやほかの MOD とで、アセンブリの名前が重なったときに、断るかどうか。利用者が入れる手順を作る変更で決める。
- 新しい MOD のひな形を作る操作（Warudo の「New Mod」、Marrow SDK の「Create Pallet」にあたるもの）を、SDK に足すかどうか。作者が増えてから決める。
