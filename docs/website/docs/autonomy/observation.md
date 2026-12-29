---
title: Observation
description: How the character gets to know what the user is doing on the PC, and keeps it as a memory.
---

# Observation

The character gets to know what the user is doing on the PC, and keeps it as a [memory](./memory.md).

What the user is working on is also passed to the character's LLM, to see how it reacts. See [Reaction](./reaction.md) for the details.

## Two steps

| Step | Means | What it tells |
| --- | --- | --- |
| **1. Get a rough idea** | Event hooks of the Windows API, such as `SetWinEventHook` | Whether the user is at the PC, which app's window they are using, and whether the keyboard or the mouse is in use |
| **2. Find out the details** | Showing the AI a screenshot of the desktop | What is on the screen, and what the user is doing |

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

## Rules

- The event hooks are always on. They do not involve the AI.
- For the keyboard, only whether it is in use is noted. What is typed is not captured.
- A screenshot is taken only when the event hooks notice a change.
- The AI writes one or two sentences on what the user is doing, such as "The user is editing a photo of the night sky".
- The picture is not kept. Only the text written by the AI is.

:::caution
A screenshot also shows things the user does not want to share. Whether a cloud AI or a local one gets to see it is undecided (see [Problems](https://github.com/not-elm/homunculus-prototype/blob/main/README.md#security)).
:::
