---
title: 行動を作る
description: 行動が 1 つ入った拡張を、順を追って作る例。
---

# 行動を作る

キャラクターが体を伸ばす行動を足してみます。Unity 6000.7.0f1 と、ヒューマノイド用のアニメーションクリップが要ります。

下の例のように自分のプロジェクトで作ることも、このリポジトリの `Assets/Mods` の下に直接作ることもできます。このリポジトリで作るなら、手順 1 は飛ばしてください。メニューの **組み込みの MOD をビルド** が、組み込みの拡張と一緒にビルドします。

## 1. プロジェクトに SDK を入れる {#1-add-the-sdk-to-a-project}

空の Unity プロジェクトを作り、`Packages/manifest.json` の `dependencies` に 2 行足します。UniTask は Unity のレジストリーにないので、これも書く必要があります。

```json title="Packages/manifest.json"
"com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11",
"com.notelm.homunculus.sdk": "https://github.com/not-elm/homunculus-prototype.git?path=/Packages/com.notelm.homunculus.sdk",
```

## 2. コードを書く {#2-write-the-code}

`Assets/MyMod` フォルダーを作り、アセンブリ定義とスクリプトを置きます。

```json title="Assets/MyMod/MyMod.asmdef"
{
    "name": "MyMod",
    "references": ["Hmcs.Actions", "UniTask"]
}
```

```csharp title="Assets/MyMod/StretchAction.cs"
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using UnityEngine;

namespace MyMod
{
    [CreateAssetMenu(fileName = "stretch", menuName = "MyMod/Stretch")]
    public sealed class StretchAction : ActionDefinition
    {
        [SerializeField] AnimationClip clip;

        public override UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
        {
            return context.Body.PlayLoopAsync(clip, cancellationToken);
        }
    }
}
```

`PlayLoopAsync` は、行動の時間が終わるまでクリップを繰り返し、終わるとキャラクターを元の姿勢に戻します。

## 3. アセットを作る {#3-create-the-assets}

1. **Assets → Create → MyMod → Stretch** で、行動を作ります。インスペクターで、次を入れます。

   | 項目 | 例 | メモ |
   | --- | --- | --- |
   | Id | `stretch` | 英小文字、数字、`-`、`_`、`.` で、64 文字まで。英小文字か数字で始める |
   | Display Name | 体を伸ばす | ログに出る |
   | Description | 立ったまま、体を伸ばす。 | AI に見せる 1 文。プロンプトは日本語なので、日本語で書くのが確実 |
   | Clip | 用意したクリップ | Rig は Humanoid にする |

2. **Assets → Create → Homunculus → MOD** で、拡張の宣言を作ります。**Id**（例: `my-mod`）を入れ、**Assemblies** に `MyMod` を足します。このアセットがあるフォルダーの下は、すべてこの拡張のものになります。

## 4. ビルドして試す {#4-build-it-and-try-it}

宣言のアセットを選ぶと、インスペクターにボタンが 2 つ出ます。

| ボタン | すること |
| --- | --- |
| **ビルド** | `Builds/Mods/my-mod` にビルドする |
| **ビルドしてアプリに入れる** | この PC のアプリの `Mods` フォルダーにビルドする |

**Homunculus → MOD のビルド** を選ぶと、いくつかをまとめてビルドするウィンドウが開きます。

アプリを起動し直してください。[データのフォルダー](../getting-started.md#where-your-data-is)の `Player.log` に、次のような行が出ていれば成功です。

```
[App] 登録した行動: idle, sleep, eat, think, stretch
```

`idle` と `think` が出るのは、[今のコードに残っている](../status.md#docs-and-code)からです。

この行動をいつ使うかは、AI が決めます。早く試したいときは、計画のパネルで **作り直す** を押してください。

## 考えさせる {#letting-it-think}

行動の間に、キャラクターに[考えさせる](../autonomy/action.md#thinking)こともできます。次は、今のコードにある `think`（考えごとをする）から、コメントを除いたものです。しぐさを続けながら考えます。勉強のように、考えることを含む行動の見本になります。

```csharp title="Assets/Mods/BuiltIn/ThinkAction.cs"
public override async UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
{
    using var gestureEnded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    var pondering = new Pondering(context, WaitAsync).RunAsync(gestureEnded.Token).SuppressCancellationThrow();
    try
    {
        await context.Body.PlayLoopAsync(clip, cancellationToken);
    }
    finally
    {
        gestureEnded.Cancel();
        await pondering;
    }
}
```

考えるほうは [`Pondering.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Mods/BuiltIn/Pondering.cs) にあります。中心になるのは、次の 2 行です。

```csharp
var thought = await context.ThinkAsync(topic, cancellationToken);
if (thought != null) context.LogActivity(thought);
```

`UniTask.WhenAll` のほうが簡単に見えますが、片方がキャンセルされた時点で終わってしまい、体が元の姿勢に戻る前に行動が終わります。

## 行動の決まり {#rules-for-actions}

- **止めろと言われたら止まる。** トークンがキャンセルされたら、片付けて終わります。次の行動は、本当に終わるまで待っています。
- **メインスレッドをふさがない。** 待つときは `await` を使います。
- **1 回ごとの値は、ローカル変数に持つ。** 同じアセットを何度も実行するので、フィールドに置くと次の回に残ります。
- **`Detail` や考えたことを `Debug.Log` に書かない。** 利用者のことが入っているかもしれません。利用者に見せるものは `LogActivity` に書きます。
- **クリップは 1 つずつ。** 再生中に `PlayLoopAsync` をもう一度呼ぶと、エラーになります。
- **考えさせすぎない。** 1 回ごとに、考えることと重要度を付けることの、2 回の頼みがかかります。
