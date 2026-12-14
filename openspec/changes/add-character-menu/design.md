# Design

## Context

動機と範囲は `proposal.md`、満たすべき振る舞いは `specs/character-menu/spec.md` にある。ここでは、作り方に効く事実だけを書く。

今のコードとシーン:

- VRM は、`EntryPoint.Start` が、起動してから `Vrm10.LoadPathAsync` で読み込む。シーンには、キャラクターの GameObject がない。読み込んだ結果の `Vrm10Instance` は、ルートの GameObject に付いていて、`TryGetBoneTransform(HumanBodyBones, out Transform)` で、動いているモデルの骨を返す。
- UniVRM は、読み込んだモデルに Unity の `Collider` を付けない。`VRM10SpringBoneCollider` は揺れもののための別の型で、レイキャストには当たらない。
- `SampleScene` には、`VrmUIRoot` の子に `menu` がある。`PanelRenderer` が付いていて、`MenuSettings`（World Space、Constant Physical Size）と `menu.uxml`（空の要素 `menu` と仮のボタン）を使う。`EventSystem` はない。
- 入力は Input System だけである（`activeInputHandler: 1`）。アプリのウィンドウは、今は普通のウィンドウで、透明ではない。
- カメラは 1 台で動かない。キャラクターは 1 体である。

ソースと文書を読んで確かめたこと:

| 確かめたこと | 根拠 |
|---|---|
| `PanelRenderer` には、ルートの要素を返すプロパティがない。`RegisterUIReloadCallback` で受け取る。登録したときに UI ができていれば、その場で呼ばれる。作り直されるたびに、また呼ばれる | Unity 6000.5 の公式リファレンスと、6000.7 の付属の文書 |
| `EventSystem` があると、UI Toolkit の入力は `EventSystem` から届く。画面に重ねるパネルには、受け口（`PanelEventHandler`、`PanelRaycaster`）が自動で作られる | uGUI 2.7.0 の `UIToolkitInteroperabilityBridge` |
| `PanelRaycaster` は、押せる要素がポインターの下にあるときだけ当たる。`PhysicsRaycaster` より優先される | uGUI 2.7.0 の `PanelRaycaster` |
| クリックは、押したときと離したときの受け手が同じときだけ届く。子の `Collider` に当たったクリックは、親のコンポーネントに届く | Input System 6.7.0 の `InputSystemUIInputModule`、uGUI の `ExecuteEvents` |
| World Space のパネルは、手前にある `Collider` に入力をさえぎられる | `PanelInputConfiguration.interactionLayers` の文書 |
| 3D の位置は、`RuntimePanelUtils.CameraTransformWorldToPanel` でパネルの座標になる | 6000.7 の付属の文書 |

一時のシーンを Windows のエディターで再生して、確かめたこと（2026-12-14）:

- `PanelRenderer` は、`MenuSettings` を Screen Space Overlay にした写しで、画面に重ねて描かれる。
- `RegisterUIReloadCallback` は、登録したその場で、ルートを渡して呼ばれる。パネルの設定がつながれていないときは、呼ばれない。ルートは、初めから押せない設定（`PickingMode.Ignore`）である。
- `EventSystem` を通して、マウスのクリックでボタンが押される。`display: none` にした要素は、押せない。
- 「アプリを終了」「髙﨑」の文字は、フォントを足さなくても表示される。

実装のあとに、一時の写しのシーンを Windows のアプリ（Mono）にして、確かめたこと（2026-12-14）。マウスの操作は、Input System に送って真似た:

- 右クリックでメニューが開き、「アプリを終了」の文字が、フォントを足さなくても表示される。
- 「アプリを終了」を選ぶと、アプリが終了コード 0 で終わる。
- VRM のシェーダーをプロジェクトの設定に加えたうえで、キャラクターが読み込まれ、表示される（Risks）。

確かめていないこと:

- アプリのウィンドウが後ろにあるとき、最初の右クリックが届くか。前に出すだけで終わるかもしれない。どちらでも仕様には反しない。本物のマウスの操作が要るので、まだ見ていない。
- macOS と IL2CPP。これまでと同じく、未確認のまま残す。

## Goals / Non-Goals

**Goals:**

- キャラクターごとに付けるものと、全員で 1 つのものを分け、キャラクターが増えても作り直さずに済む。
- メニューが VRM を知らず、当たり判定がメニューを知らないことを、コンパイラに確かめさせる。
- 当たり判定とクリックの受け方を、あとのふれあい（左クリック、ドラッグ）でも使える形にする。

**Non-Goals:**

- 見た目どおりの形（髪、服）に当てること。
- 拡張に見せる約束を決めること。`Hmcs.Menu` の型は、アプリの中だけで使う。
- アプリの配線（`EntryPoint`）を、自動のテストで確かめられる形にすること。

## Decisions

### 1. 体の当たり判定は `Hmcs.Characters`、メニューは `Hmcs.Menu` に置く

```
              Hmcs.App
            /          \
           v            v
  Hmcs.Characters    Hmcs.Menu
```

| アセンブリ | 置き場所 | 型 | 参照 |
|---|---|---|---|
| `Hmcs.Characters` | `Assets/Scripts/Characters/Src` | `BodyColliders`（public） | なし |
| `Hmcs.Menu` | `Assets/Scripts/Menu/Src` | `CharacterMenu`、`CharacterMenuTrigger`（public）、`MenuItem`、`MenuPlacement`、`TrunkProjection`（internal） | `UnityEngine.UI` |
| `Hmcs.App` | 今のまま | `EntryPoint.Menu.cs`、`AppExit` | 上の 2 つを足す |

- 2 つのアセンブリは、互いに参照しない。メニューが受け取るのは、ただの `Collider` の一覧である。
- `Hmcs.Characters` は、UniVRM も参照しない。骨を探す関数を受け取る。テストは、`Transform` を並べただけの骨組みで書ける。
- 当たり判定を `Hmcs.Menu` に入れない。左クリックやドラッグを作るときにも使うもので、メニューの持ち物ではない。

```csharp
public sealed class BodyColliders
{
    public static BodyColliders Attach(Transform root, Func<HumanBodyBones, Transform> findBone);
    public IReadOnlyList<Collider> Trunk { get; }   // 頭と胴
}

public sealed class CharacterMenu : MonoBehaviour   // シーンに 1 つ。PanelRenderer と同じ GameObject に付ける
{
    public void AddItem(string label, Action onSelected);
    internal bool IsOpen { get; }
    internal void Open(IReadOnlyList<Collider> trunk, Camera eventCamera);
}

public sealed class CharacterMenuTrigger : MonoBehaviour, IPointerClickHandler   // キャラクターのルートに付ける
{
    public static void Attach(GameObject character, CharacterMenu menu, IReadOnlyList<Collider> trunk);
}
```

### 2. 右クリックは `EventSystem` で受け、キャラクターのルートに付けたコンポーネントが見分ける

- シーンに `EventSystem`（`InputSystemUIInputModule` 付き）を加え、`Main Camera` に `PhysicsRaycaster` を付ける。`CharacterMenuTrigger` は `IPointerClickHandler` を実装し、右のボタンのときだけ `CharacterMenu.Open` を呼ぶ。カメラは、届いたイベントの `pressEventCamera` を使う。
- 骨の下の `Collider` に当たったクリックは、`EventSystem` がルートのコンポーネントまで届ける。`Collider` ごとに処理を付けなくてよい。
- メニューが開いている間のクリックは、画面に重ねたパネルが先に受ける。キャラクターまで届かないので、さえぎる処理を書かなくてよい。
- あとで左クリックやドラッグを足すときは、同じルートに、別の受け手を付ければよい。

代わりの案:

- 毎フレーム `Mouse.current` を読み、自分で `Physics.Raycast` する: シーンに足すものは少ないが、押した所と離した所が同じかどうか、メニューの上かどうかを、自分で調べることになる。キャラクターの数だけレイキャストも増える。
- `OnMouseOver` などの古いメッセージ: 左のボタンが前提で、右クリックを見分けられない。

### 3. メニューは、今ある `PanelRenderer` で、画面に重ねて描く

- `MenuSettings` の描き方を、World Space から Screen Space Overlay に変える。大きさの決め方（Constant Physical Size）は変えない。ウィンドウの大きさや画面の密度が変わっても、文字が同じ大きさで読める。
- World Space のままにしない。文字の大きさが距離で変わり、キャラクターの `Collider` が手前にあると、メニューを押せない。
- 公式の文書に、画面に重ねる設定で動くというはっきりした記述がないので、一時のシーンで確かめた（Context）。`UIDocument` に取り替える必要はなかった。
- ルートは、版の番号が付くほうの `RegisterUIReloadCallback` を `OnEnable` で登録し、`OnDisable` で外す。版が前と同じなら、何もしない。

`menu.uxml` の骨組み:

```
（ルート。初めから押せない）
└ menu-backdrop   画面いっぱい。閉じている間は display: none
   └ menu         項目の入れ物。position: absolute
      └ Button    項目ごとに、コードで作る
```

### 4. メニューの外は、画面いっぱいの透明な要素で受ける

- `menu-backdrop` が押されたら（`PointerDownEvent` の相手が自分自身なら）、閉じる。
- 押した時点で閉じるが、同じ操作でキャラクターのクリックは起きない。押したときの受け手がパネルで、離したときの受け手がキャラクターになり、`EventSystem` がクリックと見なさないからである。仕様の「その右クリックでは開き直さない」は、これで満たされる。テストでも確かめる。
- 開いたら `menu` にフォーカスを移し、`NavigationCancelEvent`（Esc）で閉じる。フォーカスを移すのは、場所が決まったフレームである。開く前の要素には、フォーカスを移せない。項目にはフォーカスを移さない。マウスで開いたのに、最初の項目が選ばれて見えるのを避ける。

### 5. 場所は、頭と胴の `Collider` から、毎フレーム決める

- `CharacterMenu` は、開いている間、`LateUpdate` で、頭と胴の `Collider` の範囲（`bounds` の 8 つの角）をパネルの座標に変え、それを囲む四角を作る（`TrunkProjection`）。
- 四角、メニューの大きさ、パネルの大きさから、左上の位置を決める計算は、`MenuPlacement` に分ける。Unity の画面がなくてもテストできる。

```
x = 四角の右端 + 12
右端がパネルからはみ出す -> x = 四角の左端 - 12 - メニューの幅
まだはみ出す             -> パネルの中に収める
y = 四角の上端。パネルの中に収める
メニューがパネルより大きい -> 0 にそろえる
```

- 腕は入れない。腕を広げたとき（今の T ポーズを含む）に、メニューが手の先まで離れるからである。メニューが腕に重なることはある。
- 開いた直後は、まだ大きさが決まっていない。決まるまでの 1 フレームは `opacity: 0` にして、左上に一瞬見えるのを防ぐ。`visibility: hidden` にはしない。フォーカスを移せず、Esc を受け取れない。
- `PanelRenderer.trackScreenSpacePosition` は使わない。付いていくことはできそうだが、左右の切り替えと、画面に収めることは、どのみち自分で計算する。
- `Collider` かカメラが取り除かれていたら、または `Collider` の GameObject が無効なら、キャラクターがいなくなったとみなして閉じる。

### 6. 体は、8 種類の部位を、骨に沿ったカプセルと球で覆う

読み込みが終わった直後（どの骨もまだ動いていないとき）に、骨の位置から大きさを決めて付ける。`H` は、頭の骨と足の骨の高さの差である。体格の違うモデルでも、割合で合う。

| 部位 | 形 | どこからどこまで | 半径 | 左右 |
|---|---|---|---|---|
| 頭 | 球 | 頭の骨から、上へ 0.08 H の所 | 0.10 H | |
| 胴 | カプセル | 腰（`Hips`）から頭（`Head`） | 0.09 H | |
| 上腕 | カプセル | `UpperArm` から `LowerArm` | 0.035 H | あり |
| 前腕 | カプセル | `LowerArm` から `Hand` | 0.03 H | あり |
| 手 | カプセル | `Hand` から、前腕の向きに 0.10 H 進んだ所 | 0.04 H | あり |
| 腿 | カプセル | `UpperLeg` から `LowerLeg` | 0.055 H | あり |
| すね | カプセル | `LowerLeg` から `Foot` | 0.045 H | あり |
| 足 | 球 | `Foot` から、下へ 0.04 H の所 | 0.055 H | あり |

- どれも、「どこから」の骨の子に付ける。胴だけは、`Hips` ではなく `Spine` の子に付ける。上体を曲げたときに、胴も付いていく。
- 使う骨は、どれも VRM で必ずある骨である（`Chest` や `Neck` は、ないことがあるので使わない）。見つからない骨があれば、`ArgumentException` で知らせる。
- それぞれの骨の子に、空の GameObject を作って付ける。骨の向きはモデルごとに違い、`CapsuleCollider` は自分の軸にしか沿えないので、子の GameObject を、次の骨の向きに回す。子なので、骨が動けば付いていく。
- `isTrigger` にする。あとで物理で動くものを置いても、体が押し返さない。`PhysicsRaycaster` は、トリガーにも当たる（`m_QueriesHitTriggers: 1`）。
- 割合は、人の体格からの見当で決め、今のモデル（MANUKA）に色を付けて重ねて見て直した。初めは手と足を、骨の所の球だけで覆ったが、指先と足の裏がはみ出したので、上の表の形にした。

代わりの案:

- スキンメッシュを `BakeMesh` して、見た目どおりの形に当てる: 髪や服にも当たるが、`EventSystem` は毎フレーム当たりを調べるので、毎フレーム焼き直すことになる。骨の形で足りないと分かったら、そのときに考える。
- 体を 1 つのカプセルで覆う: 簡単だが、腕と胴の間など、何もない所の右クリックでも開く。

### 7. 項目は、名前と処理だけを持つ

- `AddItem(label, onSelected)` だけを作る。識別子、並び順の指定、外すこと、有効と無効は、要るようになったときに足す。
- 名前が空か空白だけなら `ArgumentException`、処理がなければ `ArgumentNullException` で断る。
- 選ばれたら、先に閉じ、次に処理を呼ぶ。処理が画面を開く場合に、メニューが重なって残らない。例外は `Debug.LogException` でログに残す。
- 項目が 0 個なら、`Open` は何もしない。
- `Open` は、`PanelRenderer` の設定がつながれておらず、画面が読み込まれていなければ、`InvalidOperationException` を投げる。
- 「アプリを終了」は、`Hmcs.App` の `AppExit` が行う。`Application.Quit` を呼ぶ。エディターでは `Application.Quit` が効かないので、`EditorApplication.isPlaying` を `false` にする。

### 8. 見た目は `menu.uss` に書き、文字はまず標準のフォントで試す

- 暗い半透明の背景（`rgba(28, 30, 34, 0.92)`）に明るい文字、角丸 8px、文字 14px、項目の高さ 32px 以上、幅 160px 以上にする。光る縁や動きは付けない。`PRODUCT.md` の「UI を、キャラクターより目立たせない」に合わせる。
- 今のテーマ（`UnityDefaultRuntimeTheme`）に、日本語のフォントは入っていない。エディターでも Windows のアプリでも、OS のフォントで補われた。
- 日本語のフォントは、アプリに入れない。補われない環境が見つかったら、利用者に知らせて決める。アプリの大きさとライセンスの表示に関わるからである。

### 9. 配線は `EntryPoint.Menu.cs` に書く

- `EntryPoint` に `[SerializeField] CharacterMenu menu` を足す。`Start` で VRM を読み込んだあとに、`BodyColliders.Attach`、`CharacterMenuTrigger.Attach` を順に呼ぶ。「アプリを終了」は、ここで一度だけ足す。
- メニューがシーンでつながれていなければ、`[App]` の警告をログに出し、メニューなしで続ける。

### 10. テスト

| 場所 | 確かめること |
|---|---|
| `Hmcs.Characters.Tests.Editor`（`Assets/Scripts/Characters/Tests/Editor`） | 骨組みに付けた `Collider` に、頭、胴、手足へ向けたレイが当たること。腕を回したあとも当たること。体から離れたレイが当たらないこと。骨が足りないときに断ること。向きの違う骨でも当たること |
| `Hmcs.Menu.Tests.Editor`（`Assets/Scripts/Menu/Tests/Editor`） | `MenuPlacement` の計算（「キャラクターの横に出す」の左右と、「画面からはみ出さない」）。項目の断り方 |
| `Hmcs.Menu.Tests.Player`（`Assets/Scripts/Menu/Tests/Player`） | Input System のテスト用の部品（`InputTestFixture`）でマウスとキーボードを動かし、開く、閉じる、選ぶ、付いていく、を通しで確かめる |

- `Hmcs.Menu.Tests.Player` は、`menu.uxml` と `MenuSettings` をアセットのパスから読むので、エディターのプレイモードだけで動かす。プレイヤーでは飛ばす（`UnityPlatform`）。
- テスト用の入力は、準備の途中で失敗しても必ず片付ける（`MenuSandboxTests`）。片付けないと、再生を止めたあともエディターに残り、本物のマウスとキーボードが効かなくなる。
- テスト用の入力への差し替え（`InputTestFixture`）は、`EventSystem` と画面を置いて、数フレーム待ってから行う。片付けでは、入力を先に戻す。
  - UI Toolkit に内蔵の入力は、`EventSystem` がなく画面だけがあるフレームに動き出す。エディターで開いていたシーンの画面が残っていると、再生の最初のフレームで起きる。差し替えている間に止まると、元の入力に登録が残り、ドメインを作り直すまで、そのあとのテストがすべて失敗する。
- `InputSystemUIInputModule` の操作（`DefaultInputActions`）は、テストごとに作って渡す。渡さないと、前のテストの操作が使い回され、2 つ目のテストからクリックが届かない。
- `SampleScene` は、テストでは使わない。再生すると、`EntryPoint` が AI に頼み、料金がかかる。

## Risks / Trade-offs

- [髪や服を右クリックしても開かない] → 骨の形で覆う範囲を、仕様と提案に書いた。気になれば、半径を広げるか、部位を足す。
- [`Collider` の位置は、物理の更新（1 秒に 50 回）のときに骨に追いつくので、速い動きでは少しずれる] → ずれは最大で 1 回分（0.02 秒）で、右クリックには影響しない。
- [`EventSystem` を足すと、UI Toolkit の入力の通り道が変わる] → 今、動いている UI はない。これから作る画面は、初めからこの通り道を使う。
- [「アプリを終了」で、データベースを閉じ終える前にアプリが終わるかもしれない] → ウィンドウを閉じたときと同じで、この変更で新しくは起きない。保存は 1 件ごとに済んでいるので、保存したものは失われない。
- [Windows のアプリに VRM のシェーダーが入らず、キャラクターもメニューも出なかった] → この変更の前からある不具合だが、利用者の了承を得て、ここで直した。VRM を読み込むのに要る 3 つ（MToon10、UniUnlit、URP の Lit）を、`ProjectSettings/GraphicsSettings.asset` の「常に含めるシェーダー」に加えた。アプリの大きさは約 1 MB 増えた。
- [`SampleScene` をエディターで再生すると、AI に頼んで料金がかかる] → 実装中の確認は、行動のつなぎを空にした、シーンの一時の写しで行う。行動が 1 つもなければ、1 日は回らず、AI にも頼まない。
