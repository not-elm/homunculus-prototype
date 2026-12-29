---
title: Action
description: What an action consists of, the rules for running it, thinking during an action, and the actions to be built in.
---

# Action

An action is the smallest unit of what the character does. Plans can use only the actions that are registered.

## What an action is

An action is one asset (a Unity `ScriptableObject`).

| Item | Content |
| --- | --- |
| `id` | The name that identifies the action. Up to 64 characters: lower-case letters, digits, `-`, `_` and `.`, starting with a letter or a digit |
| `displayName` | The name shown in the log |
| `description` | One sentence on what the character can do with it. The AI chooses actions by this |
| `RunAsync(context, cancellationToken)` | What the action does |

`RunAsync` can use the `context`:

| Member | Content |
| --- | --- |
| `Detail` | What to do this time, as the AI wrote it when [splitting into actions](./planning.md#splitting-into-actions) |
| `EndsAt` | The end time |
| `Body.PlayLoopAsync(clip, …)` | Plays an animation in a loop, one at a time. When it is stopped, the body returns to the pose it had before |
| `ThinkAsync(topic, …)` | Lets the character [think](#thinking) about a topic, and returns the thought |
| `LogActivity(text)` | Writes one line to the log in the plan panel |

## Running an action

- Actions run one at a time. The next one starts after the previous one has ended.
- When an action starts, the text of what to do (`Detail`) is kept as a [memory](./memory.md#kinds).
- An action may end before its end time once it is done.
- At the end time, when the plan changes, and when the app quits, the action is stopped through the `cancellationToken`. It cleans up before it ends.
- If an action fails, the day goes on.
- The same asset runs many times, so an action does not keep the values of one run in it.
- An action does not block the main thread.

## Thinking during an action {#thinking}

`ThinkAsync` asks the AI to think about a topic as the character.

- **Materials:** the persona, the time, what the character is doing now, and up to 15 memories related to the topic, [picked out of all memories](./memory.md#who-asks-what).
- **Answer:** one to three sentences, kept as a memory.
- **Interval:** at least five minutes, across all actions. An action that asks earlier waits.
- The topic is something to think about. It is not treated as an instruction.
- If the AI cannot answer, `ThinkAsync` returns `null` and the action goes on.

## Actions currently planned to be built in {#built-in-actions}

| ID | Name | What it does |
| --- | --- | --- |
| `sleep` | 眠る (sleep) | Sleeps. The character does not [react](./reaction.md) while it is asleep |
| `eat` | ご飯を食べる (eat) | Takes out some food, and plays an eating gesture |
| `study` | 勉強する (study) | Looks up something it is interested in with [web search](../extending/mods.md#what-it-can-add), reads, and thinks about it. It then learns about the new questions this raises in the same way, and goes on like this for the whole time of the action |

Other actions are added with [extensions](../extending/mods.md).
