---
title: Observation
description: What the character observes, how it learns what you are doing, and how that becomes a memory.
---

# Observation

:::note This page describes the intended design
The current code does not look at your screen, or at what you do on the PC. See [where the docs and the code differ](../status.md#docs-and-code).
:::

An observation is a memory of something that happened. Everything else starts from observations: without them there is no reflection, no reaction, and no growth. The author considers this an especially important element.

## What it observes

| Source | When | What is written |
| --- | --- | --- |
| [You](#observing-the-user) | When what you are doing on the PC changes | What you are doing, in one or two sentences, for example "The user is editing a photo of the night sky" |
| Its own actions | When an action starts | The [detail](./planning.md#splitting-into-actions) as it is, for example "Find out what Canis Major looks like and how to spot it" |
| Conversations with you | When a conversation has ended | A summary in two or three sentences, from the character's side, including what is worth remembering about you |
| Being ignored | When it spoke first and you did not answer | What it said, and that there was no answer |

- Only the start of an action is recorded. The prompts tell the AI that something started is not necessarily something finished.
- Lines an action writes to the log are not memories. The log is for you, the memory stream is for the character.

## Observing the user

In the paper, agents notice what the other agents and the objects in the town are doing, and react to it. The one who is around this character is you, so it observes what you are doing on the PC. This takes two steps.

| Step | How | What it tells |
| --- | --- | --- |
| **1. Get a rough idea** | Event hooks of the Windows API, such as `SetWinEventHook` | Whether you are at the PC, which app's window you are using, and whether the keyboard or the mouse is moving |
| **2. Learn the details** | Showing the AI a screenshot of the desktop | What is on the screen, and what you are doing with it |

```mermaid
flowchart TD
    hook["<b>Event hooks</b> watch<br/>what the user does"]
    changed{"Is the user doing<br/>something else now?"}
    shot["Take a <b>screenshot</b><br/>and show it to the AI"]
    memory["Add an observation of one or<br/>two sentences to the <b>memory stream</b>"]

    hook --> changed
    changed -- "no" --> hook
    changed -- "yes" --> shot --> memory
```

- The hooks run on the PC and do not ask the AI for anything, so they can be on all the time. They only notice that the keyboard is being used, not what is typed.
- Every screenshot costs a request to the AI, so one is taken only when the hooks have noticed a change.
- The picture is not kept. Only the sentences the AI wrote about it are.

From there on it is an observation like any other: it gets an [importance](./memory.md#importance), is recalled and reflected on, and can trigger a [reaction](./reaction.md). This is what lets the character talk about what you are doing.

:::caution A screenshot also shows what you would rather keep to yourself
With a cloud AI, whatever is on the screen leaves the PC. With a local AI nothing leaves it, but a model that can read screens has to stay in memory while you work. This has not been solved. [Open problems](../open-problems.md#security) has more on it.
:::

## Where a conversation ends

A chat window has no clear end, so the AI decides. After every reply it looks at the last ten utterances and answers two questions: did your latest message start a new conversation, and did this reply end one? The utterances between two such points become one observation.

The app also ends a conversation by itself in two cases: right before the character speaks first, and at the next start if the app was closed in the middle.

## Where to look

| | |
| --- | --- |
| Turning its own actions into observations | [`ActionObserver.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/ActionObserver.cs) |
| Turning conversations into observations | [`ConversationMemorizer.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/ConversationMemorizer.cs) |
| Specs of the current code (Japanese) | [memory-stream](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/memory-stream/spec.md) |
