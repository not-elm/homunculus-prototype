---
title: Extensions (MODs)
description: What extensions can add, what is in them, how they are loaded, and what they are allowed to do.
---

# Extensions (MODs)

An extension widens what the character can do. Users install the ones they want.

## What it can add

| Kind | Content |
| --- | --- |
| Actions | Things the character does, with animations and props. The AI chooses the registered [actions](../autonomy/action.md) in its plans |
| Screens and menus | Panels, menu items and settings screens |
| AI tools | Web search, working with files, connecting to other services and so on. The AI uses them when it answers a request |

## What is in it

An extension is one folder, named after the extension's ID. The ID has up to 64 characters: lower-case letters, digits, `-`, `_` and `.`, starting with a letter or a digit.

```
my-mod/
├─ mod.json        ID, list of DLLs, SDK and Unity versions
├─ MyMod.dll       C# code
└─ windows/        one folder per OS. macos/ for macOS
   └─ assets       AssetBundle with the animations and props that actions use
```

- Authors get the SDK, and a tool for the Unity Editor that builds extensions.
- The app shows only the SDK to extensions.
- An extension is built with the same version of Unity as the app.
- DLLs are loaded after launch, so the app is built with Mono.

## How it is loaded

1. At launch, the bundled extensions are read first, then those of the user, which are in `Mods` in the [data folder](../architecture/data.md#what-is-stored).
2. For each extension, `mod.json` is read first, then the DLLs, then the assets.
3. What is found is registered.

- An extension with the same ID as a bundled one is not read. An action with an ID that is already registered is not registered.
- An extension that cannot be read is skipped, and the rest go on.
- The app does not download or update extensions by itself.

## Permissions

An extension runs with the same permissions as the app. There is no sandbox. Users install only extensions from a source they trust.
