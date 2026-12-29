---
title: Writing an action
description: A step-by-step example of an extension with one action.
---

# Writing an action

This example adds an action in which the character stretches. You need Unity 6000.7.0f1 and an animation clip for a humanoid.

You can write it in a project of your own, as below, or directly in this repository under `Assets/Mods`. In this repository, skip step 1. The menu item **組み込みの MOD をビルド** then builds it together with the built-in extension.

## 1. Add the SDK to a project

Create an empty Unity project and add two lines to `dependencies` in `Packages/manifest.json`. UniTask has to be listed because Unity's registry does not have it.

```json title="Packages/manifest.json"
"com.cysharp.unitask": "https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11",
"com.notelm.homunculus.sdk": "https://github.com/not-elm/homunculus-prototype.git?path=/Packages/com.notelm.homunculus.sdk",
```

## 2. Write the code

Make a folder `Assets/MyMod` with an assembly definition and a script.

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

`PlayLoopAsync` repeats the clip until the time of the action is up, and then puts the character back into its previous pose.

## 3. Create the assets

1. **Assets → Create → MyMod → Stretch** creates the action. Fill in the inspector:

   | Field | Example | Note |
   | --- | --- | --- |
   | Id | `stretch` | Lower-case letters, digits, `-`, `_` and `.`, up to 64 characters. It starts with a letter or a digit |
   | Display Name | 体を伸ばす | Shown in the log |
   | Description | 立ったまま、体を伸ばす。 | One sentence for the AI: "Stretches while standing." The prompts are in Japanese, so Japanese is the safe choice |
   | Clip | your clip | Its rig must be Humanoid |

2. **Assets → Create → Homunculus → MOD** creates the declaration of the extension. Set **Id** (for example `my-mod`) and add `MyMod` to **Assemblies**. Everything in the folder of this asset and below belongs to the extension.

## 4. Build it and try it

Select the declaration. The inspector has two buttons:

| Button | What it does |
| --- | --- |
| **ビルド** (Build) | Builds into `Builds/Mods/my-mod` |
| **ビルドしてアプリに入れる** (Build and put into the app) | Builds into the `Mods` folder of the app on this PC |

**Homunculus → MOD のビルド** opens a window that builds several at once.

Restart the app. Its log, `Player.log` in the [data folder](../getting-started.md#where-your-data-is), should now have a line like this:

```
[App] 登録した行動: idle, sleep, eat, think, stretch
```

`idle` and `think` show up because they are [still in the code](../status.md#docs-and-code).

When the character uses the action is up to the AI. To give it a chance soon, open the plan panel and press **作り直す** ("Remake").

## Letting it think

An action can also let the character [think](../autonomy/action.md#thinking). This is the `think` action of the current code, without its comments. It plays the gesture and thinks at the same time, so it can serve as an example for actions that involve thinking, such as studying.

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

The thinking is in [`Pondering.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Mods/BuiltIn/Pondering.cs). At its core are two calls:

```csharp
var thought = await context.ThinkAsync(topic, cancellationToken);
if (thought != null) context.LogActivity(thought);
```

`UniTask.WhenAll` looks simpler here, but it ends as soon as one side is canceled, which is before the body is back in its old pose.

## Rules for actions

- **Stop when told.** When the token is canceled, clean up and end. The next action waits until yours has really stopped.
- **Do not block the main thread.** Await instead.
- **Keep values of one run in local variables.** The same asset is run again and again, so fields would carry over.
- **Do not write `Detail` or thoughts to `Debug.Log`.** They may contain things about the user. Use `LogActivity` for what the user should see.
- **One clip at a time.** A second `PlayLoopAsync` while one is playing is an error.
- **Think sparingly.** Each thought costs two requests, one for the thought and one for its importance.
