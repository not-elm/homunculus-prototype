---
title: Observation
description: What is observed and kept as memories, how the character knows what the user is doing, and where a conversation ends.
---

# Observation

What happens is put into words and kept as memories.

## What it observes

| Source | When | Text |
| --- | --- | --- |
| [What the user is doing](#observing-the-user) | When the user starts doing something else on the PC | One or two sentences, such as "The user is editing a photo of the night sky" |
| Its own actions | When an action starts | The [`detail`](./planning.md#splitting-into-actions) of the action, such as "Find out what Canis Major looks like and how to spot it" |
| Conversations with the user | When a conversation [has ended](#where-a-conversation-ends) | A summary of two or three sentences from the character's point of view, including what to remember about the user |
| No answer | When the character spoke first and got no answer | What it said, and that there was no answer |

## Observing the user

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

- The event hooks are always on. They do not involve the AI.
- For the keyboard, only whether it is in use is noted. What is typed is not captured.
- A screenshot is taken only when the event hooks notice a change.
- The picture is not kept. Only the text written by the AI is.

:::caution
A screenshot also shows things the user does not want to share. Whether a cloud AI or a local one gets to see it is undecided (see [Problems](https://github.com/not-elm/homunculus-prototype/blob/main/README.md#security)).
:::

## Where a conversation ends

A conversation is divided at these points. What lies between two of them becomes one observation.

- When [the check after a reply](./conversation.md#after-a-reply) finds that a new conversation has started, or that the conversation has ended
- Right before the character speaks first
- When the app was closed during a conversation and is started again
