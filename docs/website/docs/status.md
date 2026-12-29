---
title: What is done and what is not
description: The parts that work, where the docs and the code differ, the parts that were planned but not built, and what was never decided or checked.
---

# What is done and what is not

As of December 2026, when development stopped.

## Done

The loop described in [How the character lives](./autonomy/overview.md) runs, apart from [the differences below](#docs-and-code): goal, plan, actions, memories, reflection, reaction, conversation. So do signing in with ChatGPT, embeddings on the PC, extensions with their build tools, the talk panel, and the plan panel.

"Done" means that it was built, has tests, and was tried with the real AI in short runs, the longest of them under an hour. **The character has not lived through a whole day yet, let alone several.** Whether it stays interesting, and whether its goals and reflections really grow, is an open question.

## Where the docs and the code differ {#docs-and-code}

[How the character lives](./autonomy/overview.md) and the pages below it describe the intended design. The code is not there yet in these places:

| | In the docs | In the code now |
| --- | --- | --- |
| [What a plan is based on](./autonomy/planning.md#the-plan-of-a-day) | The goal, and a list of memories related to it | No memories. They reach the plan only through the goal |
| [How a plan is broken down](./autonomy/planning.md#breaking-it-down) | The day, then hours, then actions | The day, then actions. There is no hourly level |
| [What a reflection is based on](./autonomy/reflection.md#reflection) | 100 memories picked out of all of them | Only the latest 100. Everywhere else it uses memories, the code searches all of them too |
| [When an action ends early](./autonomy/planning.md#following-the-clock) | The plan is updated, and the next action starts | The character waits until the end time |
| [Built-in actions](./autonomy/action.md#built-in-actions) | Sleep, eat, study | There is no studying. Doing nothing (`idle`) and thinking (`think`) are still there |
| [Observing the user](./autonomy/observation.md#observing-the-user) | Event hooks and screenshots tell the character what you are doing, and that can trigger a reaction | It sees nothing of this. It does not even know whether you are at the PC, so it may speak to an empty room |

The pages on getting started, the architecture and extensions describe the code as it is, and so do the [specs](https://github.com/not-elm/homunculus-prototype/tree/main/openspec/specs) (Japanese).

## Planned, but not built

Besides those differences, these were planned:

| | Note |
| --- | --- |
| A better eating action | The gesture is provisional, and there is no food |
| Extensions that add UI and menu items | |
| Extensions that add tools for the AI | Such as searching the web or working with files. Studying needs a web search |
| A screen for choosing the VRM | For now, [the path is set in the scene](./getting-started.md#using-your-own-character) |
| A screen for editing the persona | It is fixed in the code |

## Never decided

- **How the character appears.** For now the built app opens as an ordinary window that fills the screen. It is neither transparent nor always on top, so strictly speaking this is not a desktop pet yet.
- Who the character is. It looks like Elmer, who comes from the predecessor, but the persona, a 20-year-old called ミナ (Mina), is only a placeholder.
- How to distribute extensions.
- How to ask for permission when the AI touches the user's files or other services.
- How `sleep` should work. It is only a pause for now.
- Translating the app. The UI and the prompts are in Japanese.

## Not checked

- Whether the quota of a ChatGPT plan is enough for a whole day. There is only [an estimate](./open-problems.md#cost).
- macOS. The code has branches for it, but it has never been run there.
- Builds with IL2CPP. Extensions will not load in them.
- Other language models, and models for other languages.

## Decisions worth knowing before you change something

These came out of trying things. The reasons are in the design notes of each change, in [`openspec/changes/archive`](https://github.com/not-elm/homunculus-prototype/tree/main/openspec/changes/archive) (Japanese).

- **The character lives for its own interests.** Helping the user is not the center of its goals or of what it says first. The prompts say so in plain words.
- **What it likes is expressed by what it learns and thinks about, not by what it does.** With only a few actions, that is where the variety has to come from.
- **Limits belong in the code.** How often it may speak or think is decided by the app. The AI only decides whether it wants to.
- **A failure of the AI must not lose anything.** What you said and what it did is saved first. What the AI adds comes later.
