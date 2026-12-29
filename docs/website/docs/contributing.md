---
title: Contributing
description: How the repository is laid out, how to run the tests, and how to edit these docs.
---

# Contributing

The project is looking for people who want to carry it on. Forks are welcome, and so is taking just one idea and building something else with it. Everything is under the [MIT License](https://github.com/not-elm/homunculus-prototype/blob/main/LICENSE), except for the character, `Elmer.vrm`, which is under [CC BY 4.0](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/StreamingAssets/Characters/LICENSE.txt).

## The repository

| Path | Content |
| --- | --- |
| `Assets/Scripts` | The app, one folder per [module](./architecture/modules.md). Code in `Src`, tests in `Tests` |
| `Assets/Mods/BuiltIn` | The built-in extension |
| `Assets/Scenes/SampleScene.unity` | The only scene |
| `Assets/StreamingAssets/Characters` | The character, Elmer |
| `Packages/com.notelm.homunculus.sdk` | The SDK for [extensions](./extending/mods.md) |
| `openspec/specs` | What the app must do: 28 specs, one per capability |
| `openspec/changes/archive` | How it came to be: for each change, the proposal, the design with its reasons and measurements, and the tasks |
| `PRODUCT.md`, `DESIGN.md` | What the product is meant to be, and how the UI should look |
| `.claude/rules` | The rules the code was written by |
| `docs/website` | These docs |

Apart from these docs and the README, everything is in Japanese. A translator does well enough with the specs, because they are short and formulaic.

Images, audio, DLLs, fonts and most formats of 3D models go to Git LFS, as set in `.gitattributes`. There are none in the repository yet, so you need Git LFS only when you add one. VRM files are left out of it on purpose, so that a plain clone has the character.

:::tip Start with the design notes
If you wonder why something is the way it is, look into the `design.md` of the change that introduced it. They record what was tried, what was measured, and what was rejected. For the autonomy, the most useful ones are `add-memory-retrieval`, `add-reflection`, `add-goal-revision`, `add-reaction` and `replace-think-action`.
:::

## Tests

Run them in Unity with **Window → General → Test Runner**. None of them calls the real AI.

- **EditMode**: about 1,700 tests, around 6 minutes.
- **PlayMode**: about 230 tests. Build the built-in extension first. A few of them need a visible Game view and fail with `-batchmode`.
- Tests of the embedding model are skipped if the model has not been [prepared](./getting-started.md#2-prepare-what-is-not-in-git).

EditMode tests also run from the command line. Close the project in the editor first.

```bash
"C:/Program Files/Unity/Hub/Editor/6000.7.0f1/Editor/Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults results.xml -logFile test.log
```

This can hang while compiling, because a package adds the define `SENTIS_ANALYTICS_ENABLED` to the project settings and batch mode takes it away again. If it does, remove the define in a copy of the project, and run the tests there.

A test run may rewrite files in `ProjectSettings` and `Assets/Settings`. Check `git status` before and after.

No test tells you whether the character is any good. For that, the design notes show a method that worked: prepare a few situations, send the real prompts, and read the answers.

## Editing these docs

The site is built with [Docusaurus](https://docusaurus.io/). You need Node.js 20 or later.

```bash
cd docs/website
npm ci
npm start              # English
npm run start:ja       # Japanese
```

| | |
| --- | --- |
| English pages | `docs/website/docs` |
| Japanese pages | `docs/website/i18n/ja/docusaurus-plugin-content-docs/current` |

Both languages have the same files with the same names. When you change a page, change it in both. If you write only one of the languages, say so in the pull request.

Before you send it:

```bash
npm run check          # same pages in both languages, links into the repository exist
npm run build          # both languages; fails on broken links
```

The site is published by a GitHub Actions workflow when a change reaches `main`.

## Questions

Ask **@not_not_elm** on Discord. See the [README](https://github.com/not-elm/homunculus-prototype#readme) for what to expect.
