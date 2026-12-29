---
title: Action
description: What an action is, how it is run, what it can do, and which ones are meant to be built in.
---

# Action

:::note This page describes the intended design
The code does not do all of this yet. See [where the docs and the code differ](../status.md#docs-and-code).
:::

An action is the smallest thing the character does. Because the plan may only use registered actions, the set of actions decides what kind of life is possible. It is also where the prototype is weakest: only three are meant to be built in, and most of what a person does in a day cannot be expressed with them. See [Open problems](../open-problems.md#limited-actions).

## What an action is

An action is an asset (`ActionDefinition`, a `ScriptableObject`) with three texts and one method.

| Item | Used for |
| --- | --- |
| `id` | Telling actions apart. The AI copies it when it chooses an action |
| `displayName` | The name you see in the log |
| `description` | One sentence shown to the AI as something the character can do. This is what the AI chooses by |
| `RunAsync(context, cancellationToken)` | What the action does |

Built-in actions and actions from extensions have the same form and go through the same registry. An ID that is already registered cannot be replaced.

## Running an action

- One at a time. The next one starts only after the previous one has really stopped.
- An action may end before its time is up, once it has nothing left to do. The app then [updates the plan](./planning.md#updating-the-plan) and starts the next one.
- The runner stops an action through its cancellation token when its time is up, when the plan changes, or when the app quits.
- An action that throws is recorded as failed. The day goes on.

While running, an action can use its `context`:

| Member | What it gives |
| --- | --- |
| `Detail` | What to do this time, as written by the AI when it [split the plan into actions](./planning.md#splitting-into-actions) |
| `EndsAt` | When its time is up |
| `Body.PlayLoopAsync(clip, …)` | Plays a humanoid animation in a loop. When stopped, the character returns to the pose it had before |
| `ThinkAsync(topic, …)` | Lets the character think about something, and returns what it thought |
| `LogActivity(text)` | Writes a line to the log in the plan panel |

This is the whole surface an extension sees. There is nothing yet for props, sounds, UI, or tools the AI could use.

## Thinking during an action {#thinking}

`ThinkAsync` asks the AI to think about the topic as the character: with its persona, the time, what it is doing now, and up to 15 memories related to the topic, [picked out](./memory.md#who-asks-what) of all its memories. The answer is one to three sentences.

- The thought is kept as a memory, so it can be recalled later, reflected on, and reacted to.
- Requests are at least five minutes apart, across all actions. An action that asks sooner simply waits.
- If the AI cannot answer, the result is `null` and the action goes on.
- The topic is treated as something to think about, not as an instruction. An action may pass text that came from elsewhere.

When we tried this with the real AI, each action had its own topic, and the thoughts moved forward instead of repeating what had been thought before.

## Actions currently planned to be built in {#built-in-actions}

| ID | Name | What it does |
| --- | --- | --- |
| `sleep` | 眠る (sleep) | Sleeps. The character does not react while sleeping |
| `eat` | ご飯を食べる (eat) | Makes an eating gesture |
| `study` | 勉強する (study) | Looks up something it is interested in, reads, and thinks about it. Learning something raises new questions, so it learns about those too, and goes on like this for the whole time of the action |

Any other action is added with an [extension](../extending/mods.md).

The code has `sleep` and `eat`. The eating gesture is provisional: it was made from numbers, not by an animator, and there is no food or table. Sleeping has no animation at all, so the character stands in the pose of its VRM file, with both arms straight out to the sides. Studying needs a web search the AI can use, and [a lot of quota](../open-problems.md#cost).

## Where to look

| | |
| --- | --- |
| The contract | [`ActionDefinition.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Actions/ActionDefinition.cs), [`IActionContext.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Actions/IActionContext.cs) |
| Registry and runner | [`Hmcs.Actions.Host`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Scripts/Actions/Host/Src) |
| Moving the VRM | [`CharacterBody.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Characters/Src/CharacterBody.cs) |
| Thinking | [`Thinker.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/Thinker.cs) |
| `eat` | [`Assets/Mods/BuiltIn`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Mods/BuiltIn) |
| Specs of the current code (Japanese) | [character-actions](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/character-actions/spec.md), [character-body](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/character-body/spec.md), [action-thinking](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/action-thinking/spec.md), [built-in-mod](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/built-in-mod/spec.md) |

To write your own, see [Writing an action](../extending/write-an-action.md).
