---
title: What an extension is
description: What a MOD contains, how the app loads it, and what to be careful about.
---

# What an extension is

An extension (**MOD**) adds actions to the character. That is all it can do for now: there is no way yet to add UI, menu items, props, or tools for the AI.

The character uses a new action without being told. The AI gets the descriptions of all registered actions whenever it plans a day or splits an entry, so it may pick the new one right after the restart.

## What is in it

Building an extension produces one folder, named after its ID.

```
my-mod/
├─ mod.json        ID, list of DLLs, versions of the SDK and Unity
├─ MyMod.dll       the code of the actions
└─ windows/
   └─ assets       an AssetBundle with the action assets and the animations they use
```

On macOS the assets go into `macos/`. The versions are recorded, but nothing checks them yet.

## How it is loaded

1. The app looks for extensions in two places when it starts: the ones shipped with it, then the user's, in `Mods` in the [data folder](../getting-started.md#where-your-data-is).
2. For each folder it reads `mod.json`, loads the DLLs, and only then opens the assets. In the other order, Unity would silently drop the assets whose types it does not know yet.
3. It registers the actions it finds. An action whose ID is already taken is skipped. An extension with the ID of a shipped one is not loaded at all.

A broken extension is skipped with a reason in the console, and the others go on. Changes take effect after a restart.

The built-in extension in `Assets/Mods/BuiltIn` takes exactly this path, so it also works as an example.

## Be careful

:::danger Extensions run with the full rights of the app
An extension is ordinary .NET code. There is no sandbox and no confirmation: whatever is in the `Mods` folder is run. It can read files, go on the network, and read `memory.db`. Only put in extensions whose origin you trust.
:::

- **Mono only.** Loading DLLs at run time does not work with IL2CPP, so the app has to be built with Mono.
- **The same Unity version.** Build with the Unity version of the app (6000.7.0f1). Others have not been tried.
- **Windows only so far.** The build tools offer macOS, but this has never been run there.

How to distribute extensions, and how to ask the user for permission, was never decided.
