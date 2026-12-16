# Design

## Context

動機と範囲は `proposal.md`、満たすべき振る舞いは `specs/` の 4 つにある。ここでは、作り方に効く事実だけを書く。

今あるもの:

- 行動の型 `ActionDefinition`（`ScriptableObject`）と、行動に渡すもの `IActionContext`（`EndsAt` だけ）が、SDK の `Hmcs.Actions` にある。`IActionContext` は、あとからメンバーを足す前提で作ってある。
- `ActionRunner`（`Hmcs.Actions.Host`）が、行動を 1 つずつ実行する。キャラクターごとに 1 つ作る決まりである。作っているのは、`EntryPoint.Living.cs`、`ActionSandbox`、`LivingSandbox` の 3 か所。
- 最初から入っている行動は、`PassTimeAction`（`Hmcs.Actions.BuiltIn`）のアセットが 3 つで、シーンの `EntryPoint.builtInActions` につないである。
- `EntryPoint.Start` は、1 日を回す処理を先に始めてから、VRM を読み込む。VRM は、`Vrm10.LoadPathAsync` に引数を足さずに読んでいる。
- アプリのビルドは、`WindowsAppLauncher`（`Hmcs.App.Editor`）のメニューから行う。スクリプトの実行環境は Mono である。
- `Assets/StreamingAssets/` は、まだない。

確かめてあること:

| 確かめたこと | 結果 | どこで |
|---|---|---|
| 拡張の DLL を読んでから、アセットバンドルを開く | DLL で定義した `ScriptableObject` の派生の型が、その型のまま読める。`Assembly.LoadFrom` で足りる | 試作 `hmcs-mod-spike`、Windows のプレイヤー（Mono と CoreCLR） |
| アセットバンドルを、DLL より先に開く | DLL で定義した型のアセットが `null` になる | 同上 |
| 拡張で定義した `[Serializable]` の型のフィールド | 黙って落ちる。`int`、`enum`、ほかのアセットへの参照は残る | 同上 |
| `PlayerBuildInterface.CompilePlayerScripts` で、拡張の DLL を作る | できる。プロジェクトのすべてのアセンブリが一時のフォルダーにでき、要るものだけを写す | 同上（MOD だけのプロジェクト） |
| UniVRM が実行時に作る `Animator` | VRM のルートに付く。コントロールリグを作る既定では、`Animator` のアバターがコントロールリグのものに替わり、`Animator` が動かした骨を、`LateUpdate` で本物の骨に写す | `com.vrmc.vrm` 0.131.5 のソース（`Vrm10Importer`、`Vrm10RuntimeControlRig`） |
| `UnityEditor.Build.IFilterBuildAssemblies` | Unity 6000.7 にある。アプリのビルドに入れるアセンブリの一覧を、ビルドの途中で減らせる | エディターの API の説明 |

実装の最初に、このプロジェクトの中の一時のファイルで確かめたこと（2026-12-15、Windows、Mono）:

| 確かめたこと | 結果 |
|---|---|
| `IFilterBuildAssemblies` で MOD のアセンブリを外して、アプリをビルドする | 外れる。受け取る一覧は `Library/Bee/PlayerScriptAssemblies/<名前>.dll` の形で、ファイルの名前で見分けられる。アプリの `Managed` にその DLL はなく、`StreamingAssets` に置いた DLL だけが同梱された。アプリは起動した |
| そのアプリで、DLL、アセットバンドルの順に読む | 行動が MOD の型のまま読める。型のアセンブリの場所は、`StreamingAssets` の DLL だった。識別子、説明、`AnimationClip` への参照が残り、クリップはヒューマノイドのままで、`RunAsync` を呼べた |
| アセンブリをあとから読む API | Unity 6000.7 は、`Assembly.LoadFrom`、`AppDomain.GetAssemblies`、`Assembly.Location` に、解析の警告（`UAC0020`、`UAC0005`、`UAC0007`）を出し、Unity の API を使うよう求める。`UnityEngine.Assemblies.CurrentAssemblies.LoadFromPath`、`CurrentAssemblies.GetLoadedAssemblies`、拡張メソッド `GetLoadedAssemblyPath` に替えると、警告は消え、上の結果になった |
| 開いたままのエディターで、`CompilePlayerScripts` と `BuildAssetBundles` を続けて行う | できる。プロジェクトのアセンブリ 59 個が一時のフォルダーにでき、MOD の DLL もその中にあった。エディターのコンパイルは壊れない |
| `StreamingAssets` に置いた DLL | エディターは、プラグインとしてではなく、ただのファイル（`DefaultImporter`）として取り込む。アセンブリの名前が重なる警告も、コンパイルのエラーも出ない |
| エディターのプレイモードで、DLL を読まずにアセットバンドルだけを開く | 行動は、エディターがすでに読んでいるアセンブリ（`Library/ScriptAssemblies`）の型で読める |
| 実行時に読み込んだ VRM の `Animator` に、Playables でヒューマノイドのクリップを再生する | 体が動く。`Animator` はヒューマノイドで、コントローラーはなく、`applyRootMotion` は偽。ヒューマノイドの骨は 51 本あった |
| 体の位置の曲線（`RootT`）がないクリップ | 体が原点に沈む（腰の高さが 0.78 から 0.005 になった）。`RootT.y` を 1 にすると、腰が元の高さに近い 0.76 に来る。`RootT` は、体の大きさ（`humanScale`）で割った値である |
| 曲線のない筋肉 | 値が 0 になり、T の姿勢ではなく、ひざと股を曲げた姿勢になる。立った姿勢にするには、0 でない筋肉をすべて曲線に書く。T の姿勢の値は、開発機の VRM から読んだ（脚の `Upper Leg Front-Back` 0.6、`Lower Leg Stretch` 1、腕の `Arm Down-Up` 0.4、`Arm Front-Back` 0.3、`Forearm Stretch` 1、指の曲げ 0.64〜0.81 など） |
| 止めて、控えた骨を書き戻す | 再生の前の姿勢（T の姿勢）に戻る。0.3 秒あとの画面で、髪としっぽの揺れものは、落ち着いた位置にあった |

確かめていないこと:

1. macOS と IL2CPP。これまでと同じく、未確認のまま残す。IL2CPP では、DLL をあとから読むこと自体ができない。

## Goals / Non-Goals

**Goals:**

- 組み込みの行動が、利用者の拡張と同じビルドと、同じ読み込みを通る。アプリのコードに、組み込みだけの近道を作らない。
- MOD の作者が書くものを、行動の型 1 つ、行動のアセット、MOD の宣言のアセットにする。
- 体の口は、今要る 1 つのこと（クリップをくり返し再生する）だけにし、あとから足せる形にする。

**Non-Goals:**

- 利用者の MOD を入れる仕組み。読み込みの部品は、どのフォルダーでも読めるようにするが、アプリが渡すのは同梱のフォルダーだけである。
- MOD を外すこと、読み直すこと。読んだ DLL は、アプリを閉じるまで外せない。
- 版の照合。成果物に SDK と Unity の版を書くが、読むときに比べない。
- 行儀の悪い MOD からアプリを守ること。`add-actions` の設計のとおりである。
- 姿勢のつなぎ、待機のアニメーション、複数のクリップの重ね合わせ。

## Decisions

### 1. アセンブリの配置

```
   Hmcs.App ----> Hmcs.Mods.Host ----> Hmcs.Mods (SDK)
      |                |
      |                +-------------> Hmcs.Actions (SDK) <---- Hmcs.Mods.BuiltIn (MOD)
      |                                     ^
      +---------> Hmcs.Characters ----------+
      +---------> Hmcs.Actions.Host --------+

   Hmcs.App.Editor ----> Hmcs.Mods.Editor (SDK, editor only) ----> Hmcs.Mods, Hmcs.Actions
```

| アセンブリ | 置き場所 | 加える型 | 参照 |
|---|---|---|---|
| `Hmcs.Actions`（SDK、今ある） | `Packages/com.notelm.homunculus.sdk/Runtime/Actions/` | `ICharacterBody`（公開）。`IActionContext` に `Body` | 変えない |
| `Hmcs.Mods`（SDK、新規） | 同 `Runtime/Mods/` | `ModManifest`（公開） | なし |
| `Hmcs.Mods.Editor`（SDK、新規、エディター専用） | 同 `Editor/Mods/` | `ModDefinition`、`ModBuilder`（公開） | `Hmcs.Mods`、`Hmcs.Actions` |
| `Hmcs.Mods.Host`（新規） | `Assets/Scripts/Mods/Host/Src/` | `ModLoader`、`LoadedMod`、`ModLoadResult`、`ModLoadFailure`（公開） | `Hmcs.Mods`、`Hmcs.Actions`、`UniTask` |
| `Hmcs.Characters`（今ある） | `Assets/Scripts/Characters/Src/` | `CharacterBody`（公開） | `Hmcs.Actions`、`UniTask` を足す |
| `Hmcs.Actions.Host`（今ある） | | `ActionRunner` と `ActionContext` が体を持つ | 変えない |
| `Hmcs.Mods.BuiltIn`（MOD、新規） | `Assets/Mods/BuiltIn/` | `EatAction`（公開） | `Hmcs.Actions`、`UniTask` |
| `Hmcs.Mods.BuiltIn.Editor`（新規、エディター専用） | `Assets/Mods/BuiltIn/Editor/` | `EatClipGenerator`（`internal`） | なし |
| `Hmcs.App.Editor`（今ある） | | `BuiltInMods`（`internal`） | `Hmcs.Mods.Editor` を足す |

- 名前は、`Hmcs.Actions` と `Hmcs.Actions.Host` の組にそろえる。約束は SDK に、アプリだけが持つ部品は `.Host` に置く。
- `Hmcs.Mods.Host` は、`Hmcs.Actions.Host` を参照しない。読み込みは行動を取り出すだけで、登録簿に入れるのは `Hmcs.App` である。
- 体の約束は、SDK に新しいアセンブリを作らず、`Hmcs.Actions` に置く。`IActionContext` が体の型を使うので、分けると、SDK の中に参照が 1 本増えるだけになる。アプリには `Hmcs.Characters` というアセンブリがすでにあり、SDK に同じ名前は作れない。
- `ModManifest` を SDK に置くのは、書く側（SDK のビルド）と読む側（アプリ）が、同じ型で同じファイルを扱うためである。ファイルの形を 2 か所に書かない。
- MOD のソースは、`Assets/Scripts/` ではなく `Assets/Mods/` に置く。アプリのコードと、アプリに同梱する MOD を、フォルダーで分ける。`Assets/Scripts/.editorconfig` が届かないので、同じ中身の `.editorconfig` を `Assets/Mods/` にも置き、`.claude/rules/csharp.md` に 3 か所目として書く。
- Rider が、`Packages/.../Editor/Mods/` と `Assets/Mods/BuiltIn/` の名前空間を違うものとして警告したら、`homunculus.sln.DotSettings` で、数えないフォルダーを足す。`add-sdk-package` で `Runtime` にしたのと同じ手である。

### 2. 体の口は、行動に渡すものから得る

```csharp
public interface IActionContext
{
    DateTime EndsAt { get; }
    ICharacterBody Body { get; }
}

public interface ICharacterBody
{
    UniTask PlayLoopAsync(AnimationClip clip, CancellationToken cancellationToken);
}
```

- `PlayLoopAsync` は、止められるまで終わらない。止められたら、姿勢を戻して、`OperationCanceledException` で終わる。行動は、その例外をそのまま通せばよい。
- `ICharacterBody` も、実装するのはアプリだけ、と `///` に書く。あとからメンバー（1 回だけの再生、表情、小道具を持つ手）を足しても、すでにある MOD が動くようにするためである。
- `ActionRunner` は、作るときに体を受け取る（`ActionRunner(Func<DateTime> clock, ICharacterBody body)`）。体は、キャラクターごとに 1 つで、`ActionRunner` もキャラクターごとに 1 つだからである。体が `null` なら `ArgumentNullException`。
- `IActionContext.Body` は、`null` にならない。行動は、`null` かどうかを確かめずに使える。

採らなかった案:

- **`RunAsync` の引数に体を足す。** すでにある行動が、すべて作り直しになる。`IActionContext` は、このために作ってある。
- **`PlayAsync(clip, loop)` のように、1 回だけの再生も今から入れる。** 使う行動がまだない。終わりの姿勢をどうするかも、使う行動が出てから決める。
- **行動が `Animator` を直接受け取る。** MOD が VRM の中身（コントロールリグ、揺れもの）を知ることになり、アプリが体の作りを変えられなくなる。

### 3. 体の実装は、`Animator` に Playables でクリップを流す

`CharacterBody`（`Hmcs.Characters`）は、`Animator` から作る。

- 再生のたびに、`PlayableGraph` を作り、`AnimationClipPlayable` を `AnimationPlayableOutput` で `Animator` につなぎ、止めるときに壊す。`AnimatorController` は使わない。実行時にクリップを差し替えられ、アセットを足さずに済む。
- くり返しは、体が自分で行う。毎フレーム、再生の位置がクリップの長さを越えていたら、長さで割った余りに戻す。クリップのくり返しの設定（`loopTime`）には頼らない。MOD の作者が設定を忘れても、動きが止まらないようにするためである。長さが 0 のクリップは、その姿勢のまま止める。
- 再生の前に、`Animator` のヒューマノイドの骨すべての、ローカルの位置と向きを控える。止めるとき、`PlayableGraph` を壊してから、控えた値を書き戻す。UniVRM の既定では、`Animator` が動かすのはコントロールリグの骨なので、控えて戻すのも、その骨になる。
- `Animator.applyRootMotion` は、UniVRM が作ったままにする。キャラクターを、その場から動かさない。
- 再生中かどうかを体が覚え、再生中の頼みを `InvalidOperationException` で断る。クリップが `null` なら `ArgumentNullException`、メインスレッドの外なら `InvalidOperationException`。
- 再生中に `Animator` が破棄されたら（キャラクターを消した）、骨を戻さずに、取り消しとして終わる。

採らなかった案:

- **`AnimatorController` を持ち、`AnimatorOverrideController` でクリップを差し替える。** 待機やつなぎを作るときには要るが、今は、状態が 1 つのコントローラーを作るだけの手間になる。つなぎを作る変更で、Playables の上にミキサーを足すか、コントローラーに替えるかを決める。
- **止めたあと、姿勢を戻さない。** 食べ終えたキャラクターが、手を口に運んだ姿勢のまま固まる。
- **VRM Animation（`.vrma`）を、UniVRM の仕組みで再生する。** MOD の作者が、Unity の普通のクリップ（FBX、`.anim`）を使えなくなる。

### 4. 成果物は、宣言、DLL、OS ごとのアセットバンドルの組

```
<output root>/
  builtin/                       folder name = MOD id
    mod.json
    Hmcs.Mods.BuiltIn.dll
    windows/
      assets                     AssetBundle
```

```json
{
  "id": "builtin",
  "assemblies": ["Hmcs.Mods.BuiltIn.dll"],
  "sdkVersion": "0.4.0",
  "unityVersion": "6000.7.0f1"
}
```

- `ModManifest` は、この 4 つの値と、ファイルの名前（`mod.json`）、アセットバンドルの名前（`assets`）、OS のフォルダーの名前（`windows`、`macos`）を持つ。JSON との行き来は、`JsonUtility` で行う。`ModManifest` は SDK で定義する型なので、`JsonUtility` で読める。
- DLL は、OS によらず 1 つである。アセットバンドルは OS ごとに違うので、フォルダーを分ける。この変更で作るのは `windows` だけである。
- MOD の識別子の決まりは、行動の識別子と同じにする（`\A[a-z0-9][a-z0-9._-]{0,63}\z`）。フォルダーの名前になるので、大文字と小文字、空白、パスの区切りを避ける。
- フォルダーの名前と、宣言の識別子は、同じでなければならない。違えば、読み込みで断る。写し間違いと、2 つの MOD が同じ識別子を名乗ることを、ここで見つける。

採らなかった案:

- **全部を 1 つのファイル（zip）にまとめる。** 配るときには要るが、読む前に解く処理が要る。配り方を決める変更で扱う。
- **宣言を、アセットバンドルの中のアセットにする。** DLL より先にアセットバンドルを開けないので、どの DLL を読むかを、アセットバンドルの外に書く必要がある。

### 5. ビルドは、スクリプトをコンパイルしてから、アセットバンドルを作る

`ModDefinition`（`ScriptableObject`、`Hmcs.Mods.Editor`）が、識別子と、アセンブリ（`AssemblyDefinitionAsset` の並び）を持つ。

`ModBuilder.Build(ModDefinition mod, string outputRoot, BuildTarget target)` は、次の順で行う。

1. 宣言を確かめる。識別子、アセンブリの欄の空き。
2. `PlayerBuildInterface.CompilePlayerScripts` で、対象の OS 向けに、プロジェクトのスクリプトを一時のフォルダーにコンパイルする。
3. 宣言のアセンブリの DLL が、一時のフォルダーにあることを確かめる。
4. 宣言のアセットのフォルダーと、その下から、`ActionDefinition` のアセットを集める。`Editor` という名前のフォルダーの下は除く。
5. `BuildPipeline.BuildAssetBundles` で、集めたアセットを 1 つのアセットバンドル（`assets`）にする。行動が参照するクリップなどは、Unity が一緒に入れる。
6. 一時のフォルダーに、4 の決定の形で成果物を組み立てる。Unity が一緒に出す付随のファイル（`.manifest` など）は入れない。
7. 出力先の、同じ識別子のフォルダーを消して、組み立てたものを置く。

- どの段で失敗しても、7 より前なので、出力先には何も残らず、前の成果物も消えない。
- 失敗は、例外（`InvalidOperationException` か `ArgumentException`）で知らせる。文に、どの MOD の何が足りないかを書く。
- エディターの操作は、`ModDefinition` の `[ContextMenu]`（インスペクターの歯車のメニュー）に置く。出力先は、プロジェクトの `Builds/Mods/` である。成果物の場所か、失敗の理由を、ログに出す。
- 行動のアセットが 1 つもない MOD も、ビルドする。あとで、行動のほか（UI、道具）だけを持つ MOD を作れるようにするためである。
- SDK の版は、`PackageInfo.FindForAssembly` で、SDK のパッケージから読む。

採らなかった案:

- **MOD に入れるアセットを、宣言に 1 つずつ書く。** 行動を足すたびに、宣言を直すことになり、忘れると、エディターでは動くのに、ビルドした MOD には入っていない、ということが起きる。
- **Scriptable Build Pipeline のパッケージを使う。** SDK に依存が増える。今の `BuildPipeline` で足りる。

### 6. 読み込みは、MOD ごとに、宣言、DLL、アセットバンドルの順

```csharp
public sealed class ModLoader
{
    public UniTask<ModLoadResult> LoadAllAsync(string rootFolder, CancellationToken cancellationToken);
}
```

| 型 | 持つもの |
|---|---|
| `ModLoadResult` | 読めた MOD（`Mods`）と、飛ばした MOD（`Failures`）。どちらも、フォルダーの名前の順 |
| `LoadedMod` | 宣言（`Manifest`）、行動（`Actions`）。`IDisposable` で、片付けるとアセットバンドルを閉じる |
| `ModLoadFailure` | フォルダー（`Folder`）と、理由の例外（`Error`） |

MOD 1 つは、次の順で読む。

1. `mod.json` を読み、`ModManifest` にする。識別子がフォルダーの名前と同じことを確かめる。
2. 宣言の DLL を、順に読む。同じ名前のアセンブリを、Unity がすでに読んでいれば（`CurrentAssemblies.GetLoadedAssemblies`）、読まない。なければ `CurrentAssemblies.LoadFromPath`。`Assembly.LoadFrom` は、Unity 6000.7 が警告を出すので使わない。
3. 今の OS のフォルダーのアセットバンドルを、`AssetBundle.LoadFromFileAsync` で開く。
4. `LoadAllAssetsAsync<ActionDefinition>` で、行動をすべて読む。

- 2 で「すでにあれば読まない」のは、エディターのためである。エディターでは、MOD のアセンブリがいつも読まれている。同じ名前の DLL をもう 1 つ読むと、同じ名前の型が 2 つになる。
- どの段の例外も、その MOD の失敗（`ModLoadFailure`）にして、次の MOD に進む。取り消しだけは、そこまでに開いたアセットバンドルを閉じて、`OperationCanceledException` で終わる。
- 読み込みは、ログを書かない。何を読み、何を飛ばしたかを、結果で返す。ログは、`Hmcs.App` が書く。`ActionRunner` と同じ分け方である。
- メインスレッドから呼ぶ。ファイルを読む処理（`mod.json`）は小さいが、スレッドプールで行い、メインスレッドに戻ってから続ける。
- 今の OS は、`Application.platform` から決める。Windows と macOS のほかは、その MOD を失敗にする。

採らなかった案:

- **読み込みが、登録簿を受け取って、自分で登録する。** 読み込みが `Hmcs.Actions.Host` を知ることになる。識別子が重なったときにどうするかは、アプリの決めることである。
- **DLL を、バイト列にしてから読む（`Assembly.Load(byte[])`）。** 試作ではどちらも動いた。パスから読めば、例外の出どころに DLL の場所が出て、調べやすい。

### 7. 組み込みの MOD のアセンブリを、アプリ本体のビルドから外す

MOD のソースを同じプロジェクトに置くと、何もしなければ、`Hmcs.Mods.BuiltIn` はアプリ本体にもコンパイルされる。それでは、同梱した DLL を読む道を通らない。

- `Hmcs.App.Editor` に、`IFilterBuildAssemblies` を実装した型を置く。プロジェクトの `ModDefinition` をすべて探し、その宣言にあるアセンブリを、アプリのビルドの一覧から除く。
- asmdef は、普通のままにする。エディターでは、いつもコンパイルされるので、行動のアセットをインスペクターで編集でき、アセットバンドルのビルドも、その型を知っている。
- シーンと、アプリ本体のアセットは、MOD の型を参照しない。参照すると、アプリで型が見つからなくなる。
- アプリのアセンブリ（`Hmcs.App` など）は、`Hmcs.Mods.BuiltIn` を参照しない。プレイヤーのテストのアセンブリも参照せず、型は名前の文字列で確かめる。

最初のタスクで、この方法を、小さな形で確かめる（Context の 1）。だめなときは、次の順で替える。

1. asmdef の `defineConstraints` を `UNITY_EDITOR || HMCS_MOD_BUILD` にし、MOD のビルドのときだけ、`CompilePlayerScripts` に `HMCS_MOD_BUILD` を足す。アセットバンドルのビルドが、アプリ向けにはない型を、中身ごと落とすおそれがあるので、それも確かめる。
2. どちらもだめなら、実装を止めて、利用者に相談する。MOD を別の Unity プロジェクトに置く案に戻ることになり、提案の前提が変わる。

採らなかった案:

- **外さない。アプリ本体に入った型で、アセットバンドルだけを読む。** 楽だが、DLL を読む道を、組み込みの MOD が通らない。この変更の目的に合わない。
- **MOD を、最初から別の Unity プロジェクトに置く。** 作者と同じ道になるが、行動を 1 つ直すたびに、もう 1 つのエディターを動かす。利用者が、同じプロジェクトに置くと決めた。

### 8. 成果物は `StreamingAssets` に置き、Git には入れない

- 置き場所は `Assets/StreamingAssets/Mods/` で、アプリは `Application.streamingAssetsPath` の下の `Mods` を読む。エディターでも、ビルドしたアプリでも、同じコードで読める。
- `BuiltInMods`（`Hmcs.App.Editor`）が、メニュー「Homunculus/組み込みの MOD をビルド」を持つ。`Assets/Mods/` の下の `ModDefinition` をすべて、`ModBuilder` でビルドする。
- `WindowsAppLauncher` は、アプリをビルドする前に、同じ処理を呼ぶ。MOD のビルドに失敗したら、アプリをビルドしない。古い MOD を同梱したアプリを、作らないためである。
- 成果物は、ビルドのたびに変わるバイナリなので、`.gitignore` に `Assets/StreamingAssets/Mods/` とその `.meta` を足す。`Assets/StreamingAssets/` は、`.gitkeep` を置いて、フォルダーと `.meta` を Git に入れる。
- エディターで再生したとき、成果物がなければ、アプリは、メニューの名前を入れた警告を 1 行出して続ける。再生のたびに自動でビルドはしない。スクリプトのコンパイルに、毎回、数十秒かかるからである。

採らなかった案:

- **成果物を Git に入れる。** 取ってきてすぐ動くが、行動を直すたびに、DLL とアセットバンドルの差分がコミットに混ざる。
- **エディターでは、アセットバンドルを使わず、`AssetDatabase` から行動のアセットを直接読む。** 速いが、エディターとアプリで道が分かれ、アプリでしか起きない不具合を、エディターで見つけられない。

### 9. ご飯を食べる行動と、仮のクリップ

```csharp
namespace Hmcs.Mods.BuiltIn
{
    [CreateAssetMenu(fileName = "eat", menuName = "Homunculus/Actions/Eat")]
    public sealed class EatAction : ActionDefinition
    {
        [SerializeField] AnimationClip clip;

        public override UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
        {
            return context.Body.PlayLoopAsync(clip, cancellationToken);
        }
    }
}
```

- アセットは `Assets/Mods/BuiltIn/eat.asset`。識別子は `eat`、説明は「ご飯を食べる。」。
- 「一定時間」は、計画が割り当てた持ち時間のことにする。行動は、自分では長さを決めない。持ち時間が来ると、`ActionRunner` が止め、結果は「持ち時間が来た」になる。
- フィールドは、アセットへの参照 1 つだけである。MOD で定義した `[Serializable]` の型は使わない（Context の表）。
- 仮のクリップ `Assets/Mods/BuiltIn/eat.anim` は、`EatClipGenerator`（メニュー「Homunculus/仮の食べるクリップを作る」）が作る。筋肉の曲線で、次の動きを書く。
  - 両腕を下ろして立つ。左腕は、そのまま動かさない。
  - 右のひじを曲げて、手を口の前まで上げ、少し止めて、胸の前まで下ろす。これを、約 2 秒でくり返す。頭を、手に合わせて少し前に傾ける。
  - 体の位置と向きの曲線（`RootT`、`RootQ`）を、立った高さで入れる。入れないと、体が原点に沈む。
  - 動かさない筋肉も、立った姿勢の値を曲線に書く。曲線のない筋肉は 0 になり、ひざと股が曲がる（Context の表）。
- 曲線の値は、実際の VRM に再生した画面を見て合わせる。値を直したら、メニューから作り直す。
- 作るスクリプトを残すのは、値を直して作り直せるようにするためである。本物のクリップに差し替えるときに、スクリプトも消す。

採らなかった案:

- **`EatAction` を、クリップを持つ汎用の行動（`PlayClipAction`）にして、SDK に置く。** コードなしで行動を作れる型になる。行動は、行動ごとのコードで書く、と利用者が決めた。「ご飯を食べる」は、あとで、小道具や感想を足す場所でもある。

### 10. `EntryPoint` は、MOD を読んでから登録し、VRM の体を待ってから 1 日を回す

- `LiveUntilStoppedAsync` の頭で、シーンでつないだ行動を登録したあと、`ModLoader` で `StreamingAssets/Mods` を読み、読めた MOD の行動を、順に登録する。API キーを確かめる前に行う。キーがなくても、MOD が読めることをログで確かめられる。
- 登録で `ArgumentException`（識別子が重なる、決まりに合わない）が出たら、その行動だけを飛ばし、警告を出して続ける。
- ログ（どれも `[App]` で始める）:
  - 読めた: `MOD を読み込んだ: builtin（行動 1 個）`
  - 飛ばした: 警告と、`Debug.LogException` で理由
  - 1 つもない: 警告。ビルドのメニューの名前を添える。アプリのログにも同じ文が出るが、開発中の手がかりとして、分けない
  - 登録が終わった: `登録した行動: idle, think, sleep, eat`。識別子は、AI が書いた文ではないので、ログに出してよい
- 読み込んだ MOD は、`LiveUntilStoppedAsync` の `finally` で片付ける。エディターで再生を止めたときに、アセットバンドルが開いたまま残らないようにする。
- `Start` は、VRM を読み込んだら、その `Animator` から `CharacterBody` を作り、`UniTaskCompletionSource<ICharacterBody>` に入れる。1 日を回す側は、`ActionRunner` を作る前に、それを待つ。会話の準備（`talkPartner.Use`）は、今のとおり、VRM を待たずに行う。
- VRM の読み込みが失敗したら、体は来ないので、1 日は回らない。今も、VRM がなければ画面に何も出ないので、振る舞いは悪くならない。待ちは、取り消しで終わる。
- MOD の配線は、`EntryPoint.Mods.cs` に分ける。

### 11. `PRODUCT.md` を、行動はコードで書く、に合わせる

Capabilities and Constraints の次の 2 か所を書き直す。

- 「拡張の成果物は、アセットをまとめたファイルと、必要ならコード（DLL）の組である。」→ コード（DLL）と、アセットをまとめたファイルの組である、にする。
- 「拡張は 2 段に分ける。」の 3 行 → 段を消し、次のことを書く。行動は C# のコードで書く。拡張のコードは、アプリと同じ権限で動き、アプリからは止められない。利用者が入れる拡張は、入れるときに確かめ、自動では更新しない。最初から入っている行動も、拡張と同じ形でビルドして同梱し、同じ読み込みで読む。

Evidence on Hand に、体の実装、MOD のビルドと読み込み、組み込みの MOD の場所を足す。

### 12. SDK の版を 0.4.0 に上げる

公開の型（`ICharacterBody`、`ModManifest`、`ModDefinition`、`ModBuilder`）と、`IActionContext` のメンバーが増えるので、2 番目の数字を上げる。`add-actions` の 7 と同じ理由である。

### 13. テスト

| 置き場所 | 動かし方 | 確かめること |
|---|---|---|
| `Actions/Tests/Editor`（今ある） | エディットモード | 実行中の行動が、`ActionRunner` に渡した体を受け取る。体なしでは `ActionRunner` を作れない |
| `Mods/Tests/Editor`（新規） | エディットモード | `ModManifest` と JSON の行き来。読み込みの、成果物が要らない場合（フォルダーがない、MOD ではないフォルダー、壊れた宣言、名前の順、識別子の食い違い、DLL がない、アセットバンドルがない、始める前の取り消し）。ビルドの断り（識別子、アセンブリの欄の空き）と、行動のアセットの集め方 |
| `Characters/Tests/Player`（新規） | エディターのプレイモード | 体の再生、くり返し、止めて戻す、2 つ目を断る、間違った頼み |
| `Mods/Tests/Player`（新規） | エディターのプレイモードと、Windows のプレイヤー | 同梱の `builtin` を読み、`eat` を、テスト用の体で実行する。動く、持ち時間で終わる、姿勢が戻る、2 回続けて動く、片付けて読み直せる。プレイヤーでは、`eat` の型のアセンブリが、同梱の DLL から読まれていること |
| 手で確かめる | エディターとビルドしたアプリ | ビルドの成果物の中身。アプリ本体にアセンブリがないこと。起動のログ。実際の VRM が食べるしぐさをし、止めると戻ること |

- 体のテストは、テスト用のヒューマノイド（15 本の骨を T の姿勢で並べ、`AvatarBuilder.BuildHumanAvatar` でアバターを作ったもの）で行う。クリップは、テストの中で、エディターの API（`AnimationUtility.SetEditorCurve`）で作る。ヒューマノイドのクリップは、プレイヤーでは実行時に作れないので、`Characters/Tests/Player` のテストは、エディターの中だけで動く（`#if UNITY_EDITOR`）。プレイヤーでの再生は、`Mods/Tests/Player` が、アセットバンドルのクリップで通る。
- `Mods/Tests/Player` は、成果物が `StreamingAssets` になければ、ビルドのメニューの名前を入れた文で失敗する。テストの前に自動でビルドはしない。飛ばす（`Ignore`）と、通ったように見えるので、失敗にする。
- テスト用のヒューマノイドは `Characters/Tests/Player` に置き、`InternalsVisibleTo` で `Mods/Tests/Player` に見せる。
- ビルドの通し（コンパイルしてアセットバンドルを作る）は、自動のテストにしない。1 回に数十秒かかり、プロジェクトのすべてのスクリプトをコンパイルするからである。タスクで、組み込みの MOD をビルドして、成果物を調べる。
- `ActionSandbox` と `LivingSandbox` は、何もしないテスト用の体（再生を頼まれた回数とクリップを覚え、取り消されるまで待つ）を `ActionRunner` に渡す。

### 14. 実装で分かって、決めたこと

2026-12-15 に、実装の中で分かったことと、そこで決めたことである。

- **足の IK を切る。** `AnimationClipPlayable` は、足の IK が既定で有効である。足の置き場所の曲線（`LeftFootT` など）のないクリップでは、両足が 1 点に引かれ、脚が折れる。`CharacterBody` は `SetApplyFootIK(false)` にする。`Animator Controller` のステートの既定（Foot IK なし）と同じ振る舞いである。足が立った所から動かないことを、テストにした。
- **ビルドは、コンパイルのあと、宣言のアセットに触らない。** `CompilePlayerScripts` と `BuildAssetBundles` の間に、Unity が `ModDefinition` を読み込み直すことがあり、前の参照は破棄された扱いになる。`ModBuilder.Build` は、識別子と DLL の名前を先に読み、あとはそれだけを使う。続けてビルドする側は、宣言のアセットを読み直してから渡す。
- **アセットバンドルの一時の出力先を、バンドルの名前と重ねない。** `BuildAssetBundles` は、出力先のフォルダーと同じ名前のファイルも書くので、フォルダーの名前が `assets` だと、バンドルの名前と衝突して失敗する。
- **`ModDefinition.AssemblyFileNames` を足した。** 成果物に入れる DLL の名前を、`ModBuilder` と、アプリ本体からアセンブリを外す処理（`ModAssemblyFilter`）の両方が使う。asmdef の中の名前を読むので、ファイルの名前と違っていてもよい。
- **SDK の `package.json` に、Unity のモジュールを書く。** `com.unity.modules.animation`（`AnimationClip`）、`com.unity.modules.assetbundle`、`com.unity.modules.jsonserialize`。書かないと、モジュールを入れていないプロジェクト（`hmcs-mod-spike/sdk-check`）で、SDK がコンパイルできない。
- **`Hmcs.Mods.Editor` の asmdef だけ、`rootNamespace` を `Hmcs.Mods.Editor` にする。** パッケージの `Editor/Mods/` というフォルダーの並びからは、Rider が `Hmcs.Editor.Mods` を求める。`homunculus.sln.DotSettings` で 2 つのフォルダーを飛ばし、`rootNamespace` で名前空間をアセンブリの名前に合わせた。
- **組み込みの MOD のメニューは、エディターの OS 向けにビルドする。** エディターの再生は、エディターの OS のアセットバンドルを読むからである。`WindowsAppLauncher` は、Windows 向けにビルドする。成果物のフォルダーは、ビルドのたびに置き換えるので、1 つのフォルダーに入るのは、最後にビルドした OS のぶんだけである。
- **プレイヤーのテストは、`TestRunnerApi` で、`Filter.targetPlatform` に `StandaloneWindows64` を入れて動かす。** `unity command test run` は、エディットモードとプレイモードだけである。テスト用のアプリのビルドでも、MOD のアセンブリは外れ、`StreamingAssets` の DLL から読まれる。
## Risks / Trade-offs

- [`IFilterBuildAssemblies` が、思ったとおりに働かないかもしれない] → 確かめて、働いた（Context の表）。替えの手は使わない。
- [リポジトリを取ってきた直後は、MOD をビルドするまで「ご飯を食べる」がなく、`Mods/Tests/Player` も失敗する] → 警告とテストの失敗の文に、メニューの名前を入れる。アプリのビルドは、自動で MOD をビルドする。
- [行動のコードやアセットを直しても、MOD をビルドし直すまで、エディターの再生は古い成果物を読む] → 受け入れる。型のフィールドを変えたときに食い違うので、`Assets/Mods/` を直したら、メニューからビルドする、と `PRODUCT.md` の Evidence on Hand に書く。自動で気づく仕組みは、困ってから作る。
- [`StreamingAssets` の DLL を、エディターがプラグインとして読むと、同じ名前のアセンブリが 2 つになり、コンパイルが壊れる] → 確かめて、読まれなかった（Context の表）。拡張子も置き場所も変えない。
- [MOD のビルドは、プロジェクトのすべてのスクリプトをコンパイルするので、遅い] → 受け入れる。メニューから手で行う操作と、アプリのビルドの前だけである。
- [コントロールリグの骨を戻した直後に、揺れもの（髪、服）が大きく揺れるかもしれない] → 見て確かめる。気になる大きさなら、戻すのを数フレームかけるか、つなぎを作る変更に回すかを、利用者に相談する。
- [体を止めると、姿勢が 1 フレームで戻るので、動きが飛ぶ] → 仕様どおりである。つなぎは、この変更の外にある。
- [仮のクリップは、体格の違う VRM で、手が口に届かないか、顔にめり込む] → 仮のものとして受け入れる。開発機の VRM で、見て分かる動きになればよい。
- [1 日を回し始めるのが、VRM の読み込みのあとになる] → 読み込みは数秒で、その間に行動が始まっても、体がなければ何も見えない。会話は待たせない。
- [読み込んだ DLL は外せない。エディターでは読まないので、再生をくり返しても増えない] → アプリでは、起動のたびに 1 回読むだけである。
- [`ICharacterBody` と `IActionContext` にメンバーを足すと、テスト用の体が壊れる] → テスト用の体は、このリポジトリの中だけにある。足す変更で、一緒に直す。
- [macOS では、ビルドも読み込みも確かめていない。IL2CPP では、DLL をあとから読めない] → これまでと同じく、未確認のまま残す。`PRODUCT.md` に残っている件である。

## Migration Plan

保存するデータも、表の形も変えない。シーンの `builtInActions` は、そのままである。戻すときは、この変更のコミットを取り消し、`Assets/StreamingAssets/Mods/` を消す。

## Open Questions

- 今ある 3 つの行動（`idle`、`think`、`sleep`）を、いつ MOD に移すか。この変更で道が通ったあとに、別の変更で決める。移すと、`Hmcs.Actions.BuiltIn` と、シーンの `builtInActions` がなくなる。
- エディターで、MOD のソースが成果物より新しいことに、自動で気づくか。困ってから決める。
- 利用者の MOD を置くフォルダーと、同梱の MOD との読む順。利用者の MOD を入れる変更で決める。
