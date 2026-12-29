---
title: Action
description: What an action is, how it is run, what it can do, and which ones exist.
---

# Action

An action is the smallest thing the character does. Because the plan may only use registered actions, the set of actions decides what kind of life is possible. It is also where the prototype is weakest: there are four, and most of what a person does in a day cannot be expressed with them. See [Open problems](../open-problems.md#limited-actions).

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
- The runner stops an action through its cancellation token when its time is up, when the plan changes, or when the app quits.
- An action that throws is recorded as failed. The day goes on.

While running, an action can use its `context`:

| Member | What it gives |
| --- | --- |
| `Detail` | What to do this time, as written by the AI when it [split the plan](./planning.md#splitting-an-entry-into-actions) |
| `EndsAt` | When its time is up |
| `Body.PlayLoopAsync(clip, …)` | Plays a humanoid animation in a loop. When stopped, the character returns to the pose it had before |
| `ThinkAsync(topic, …)` | Lets the character think about something, and returns what it thought |
| `LogActivity(text)` | Writes a line to the log in the plan panel |

This is the whole surface an extension sees. There is nothing yet for props, sounds, UI, or tools the AI could use.

## Thinking during an action {#thinking}

`ThinkAsync` asks the AI to think about the topic as the character: with its persona, the time, what it is doing now, and up to 15 memories related to the topic. The answer is one to three sentences.

- The thought is kept as a memory, so it can be recalled later, reflected on, and reacted to.
- Requests are at least five minutes apart, across all actions. An action that asks sooner simply waits.
- If the AI cannot answer, the result is `null` and the action goes on.
- The topic is treated as something to think about, not as an instruction. An action may pass text that came from elsewhere.

## The actions that exist

| ID | Name | What it does | Where |
| --- | --- | --- | --- |
| `idle` | ぼんやり過ごす | Stands and does nothing | In the app |
| `sleep` | 眠る | The same, but the character does not react while sleeping | In the app |
| `eat` | ご飯を食べる | Repeats an eating gesture. There is no food or table | Built-in MOD |
| `think` | 考えごとをする | Repeats a thinking gesture and thinks about the detail: at once, then every 20 minutes, up to three times. Writes each thought to the log | Built-in MOD |

Both gestures are provisional. They were made from numbers, not by an animator. Standing and sleeping have no animation at all, so the character keeps the pose of its VRM file, with both arms straight out to the sides.

When we let the real AI split two entries of two hours each, it liked `think` a lot: 5 of the 7 actions in an entry about thinking, and 3 of the 6 in a quiet one, each with its own topic. The thoughts moved forward instead of repeating what had been thought before.

## Where to look

| | |
| --- | --- |
| The contract | [`ActionDefinition.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Actions/ActionDefinition.cs), [`IActionContext.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Actions/IActionContext.cs) |
| Registry and runner | [`Hmcs.Actions.Host`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Scripts/Actions/Host/Src) |
| Moving the VRM | [`CharacterBody.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Characters/Src/CharacterBody.cs) |
| Thinking | [`Thinker.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/Thinker.cs) |
| `eat` and `think` | [`Assets/Mods/BuiltIn`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Mods/BuiltIn) |
| Specs (Japanese) | [character-actions](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/character-actions/spec.md), [character-body](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/character-body/spec.md), [action-thinking](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/action-thinking/spec.md), [built-in-mod](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/built-in-mod/spec.md) |

To write your own, see [Writing an action](../extending/write-an-action.md).
