---
title: Action
description: What an action is, the rules for running it, and the actions to be built in.
---

# Action

An action is the smallest unit of what the character does.

In this project, actions are abstracted as a C# interface, `IAction`, so that users can implement it and add actions of their own.

## Running an action

- Actions run one at a time. The next one starts after the previous one has ended.
- When an action starts, the text of what to do is kept as a [memory](./memory.md#kinds).
- An action may end before its end time once it is done.
- At the end time, when the plan changes, and when the app quits, the action is stopped through the `cancellationToken`. It cleans up before it ends.

## Actions currently planned to be built in {#built-in-actions}

| ID | Name | What it does |
| --- | --- | --- |
| `sleep` | 眠る (sleep) | Sleeps. The character does not [react](./reaction.md) while it is asleep |
| `eat` | ご飯を食べる (eat) | Takes out some food, and plays an eating gesture |
| `study` | 勉強する (study) | Looks up something it is interested in with [web search](../extending/mods.md#what-it-can-add), reads, and thinks about it. It then learns about the new questions this raises in the same way, and goes on like this for the whole time of the action |

Other actions are added with [extensions](../extending/mods.md).
