---
title: Getting started
description: How to open the project, prepare what is not in Git, and get the character to live.
---

# Getting started

## What you need

| | |
| --- | --- |
| OS | Windows 11. There are some code paths for macOS, but nobody has run them |
| Unity | 6000.7.0f1 |
| Git | Unity needs it too, because three libraries are fetched from Git URLs |
| A ChatGPT account | Tested with the Plus plan. Without it the character appears, but its life does not start |

## Steps

### 1. Open the project

```bash
git clone https://github.com/not-elm/homunculus-prototype.git
```

Open the folder with Unity 6000.7.0f1. The first time takes a few minutes, because Unity fetches the libraries and imports the assets.

### 2. Prepare what is not in Git

Run these two items from the menu bar. The menus are in Japanese.

| Menu item | Meaning | Without it |
| --- | --- | --- |
| **Homunculus → 埋め込みのモデルを用意** | Prepare the embedding model. Downloads about 150 MB from Hugging Face, checks the hashes, and converts the model for Unity | The character lives, but cannot search its memories, so it does not recall, reflect or react |
| **Homunculus → 組み込みの MOD をビルド** | Build the built-in MODs. Run it again whenever you change something in `Assets/Mods` | The character can only do nothing or sleep |

### 3. Run it

Open `Assets/Scenes/SampleScene.unity` and press Play in the editor, or choose **Homunculus → ビルドして起動 (Windows)** ("Build and launch"). The latter prepares both items of step 2, builds `Builds/Windows/Homunculus.exe`, and starts it.

### 4. Sign in with ChatGPT

A panel for signing in opens next to the character. You can also right-click the character and choose **ChatGPT でサインイン** ("Sign in with ChatGPT"). Your browser opens a page of OpenAI, and once you allow access there, the character's day begins.

:::warning It keeps using your ChatGPT plan
While the app is running and you are signed in, the character asks the AI for things on its own, even when the window is hidden behind others. Our estimate is around 100 requests on a quiet day. The usage limit is shared with every other app that uses the same plan. If your account has ChatGPT credits, those may be used too. ChatGPT's own settings let you set a limit for each app. To stop it, quit the app or sign out. The numbers are in [Open problems](./open-problems.md#cost).
:::

## What you can do in the app

Right-click the character to open the menu.

| Menu item | Meaning |
| --- | --- |
| 話しかける | Talk to the character |
| 計画を見る | See today's plan (計画) and the log of what has happened (ログ). You can also have the rest of the plan remade here |
| ChatGPT の利用 | See which account is used, open the page of ChatGPT that shows your usage, and sign out |
| アプリを終了 | Quit |

## Using your own character

The character you see is Elmer, from `Assets/StreamingAssets/Characters`. To use another one, select the object named `GameObject` in the scene (it has the `EntryPoint` component), and put the full path of a VRM file, 1.0 or 0.x, into **Vrm Path**. Empty it to go back to Elmer.

:::tip
The path is saved in the scene. Take care not to commit your own path.
:::

## Where your data is

Everything is kept in one folder: `%USERPROFILE%\AppData\LocalLow\DefaultCompany\homunculus`.

| File | Content |
| --- | --- |
| `memory.db` | The character: persona, plans, conversations, memories. Delete it to start over |
| `chatgpt.bin` | The sign-in, encrypted for your Windows user. Signing out removes the keys from it |
| `Mods\` | Extensions you added |

The editor and the built app use the same folder. Do not run both at the same time: they would share one database and ask the AI twice.

[Data](./architecture/data.md) describes what is stored and what is sent to the AI.

## When something goes wrong

| What you see | What to check |
| --- | --- |
| Nothing appears at all, not even the menu | If you filled in **Vrm Path**, is there a file at that path? The console has an error about it |
| The character appears but nothing happens | Are you signed in? Does the console say `[App] キャラクターの 1 日が、失敗で止まった` ("the character's day stopped with a failure")? The line above it has the reason. Once you have fixed it, restart the app |
| The console says `[Embedding] 埋め込みのモデルを読めなかった` ("could not read the embedding model") | Step 2, the first item |
| The character only stands and sleeps | Step 2, the second item |
| The character stands with both arms straight out | Nothing is wrong. Only eating and thinking have an animation so far |
| A panel says the usage limit has been reached | Wait. The app tries again by itself |
| Git shows changes in `Assets/Settings` or `ProjectSettings` that you did not make | Unity and its packages rewrite some files when the project is opened or tests are run. Leave them out of your commits |
