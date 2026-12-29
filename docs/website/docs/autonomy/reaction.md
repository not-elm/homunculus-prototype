---
title: Reaction
description: When the character speaks first or changes its plan by itself, and how it is kept from doing so too often.
---

# Reaction

:::note This page describes the intended design
The code does not do all of this yet. See [where the docs and the code differ](../status.md#docs-and-code).
:::

In the paper, an agent looks around at every time step and decides whether to react. Here a reaction is the moment the character does something **you did not ask for**: it speaks to you, or it changes the rest of its day.

The hard part is not making it react but keeping it from reacting too much. Every decision costs a request, and a character that interrupts you all day gets closed.

## From a memory to a reaction

```mermaid
flowchart TD
    memory["A new memory has been scored<br/>(what you do, an action,<br/>a thought or a reflection)"]
    quiet["Wait until 15 seconds pass<br/>without another one"]
    allowed{"May it react<br/>now?"}
    ask["Ask the AI:<br/>speak? change the plan?"]
    nothing(["Do nothing"])
    speak["Speak first"]
    replan["Update the plan"]

    memory --> quiet --> allowed
    allowed -- "no" --> nothing
    allowed -- "yes" --> ask
    ask -- "the usual answer" --> nothing
    ask --> speak
    ask --> replan
```

[What you do on the PC](./observation.md#observing-the-user) is one of the triggers. Conversations do not trigger a reaction, because a reply is already followed by [its own check](./conversation.md#after-a-reply).

Besides the memory that triggered it, the AI gets memories related to that one, and to the character's relationship with you. Both are [picked out](./memory.md#who-asks-what) of all its memories.

The AI is asked only about what is possible at that moment. The rest is left out, both from the instructions and from the shape of the answer. Unless the trigger is a reflection, it is asked only while the character may speak. The question about the plan alone comes up only after a reflection.

## Limits

These are decided by the app, not by the AI, so they hold whatever the AI answers.

| Limit | Value |
| --- | --- |
| Decisions triggered by anything but a reflection | At most once an hour, and only while it may speak |
| Decisions triggered by reflections | No limit. They are rare, and most worth reacting to |
| Speaking first | One hour after the last utterance from either side |
| … if you did not answer the last time | Two hours |
| … if you did not answer twice or more in a row | Four hours. Back to one hour once you say something |
| Updating the plan from a reaction | Every two hours at most |
| While the action with the ID `sleep` is running, or without a plan for today | Never |
| While you are away from the PC, while a reply is being written, while you are typing, or while the bubble of its last words is still open | It does not speak |

The gap between speaking is computed from the saved conversation, so restarting the app does not reset it. The gaps for decisions and updates are not saved, so they start over.

## What the AI is told

- Usually, do nothing.
- Speak only if there is clearly something to say or to ask. One or two spoken sentences.
- Do not repeat what was said recently. Do not blame the user for not answering, and do not press for an answer.
- Do not claim to have done something that is only planned.
- Do not make offering help the center of the talk. Start from its own day and its own thoughts.

When we tried ten prepared situations with the real AI, it spoke in two. How often it speaks over a whole real day has not been measured.

## Speaking first

What it says appears in a bubble next to the character, with a **返事をする** ("Reply") button. It makes no sound, does not come to the front, and does not take the keyboard. It disappears after ten minutes during which the app was in front, or after four hours at the latest, because the window may well be hidden when it speaks.

The words are saved as an ordinary utterance, so your answer continues that conversation. If you never answer, that also becomes a [memory](./observation.md#what-it-observes).

## Where to look

| | |
| --- | --- |
| Deciding | [`Reactor.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Reacting/Src/Reactor.cs), [`ReactionPrompt.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Reacting/Src/ReactionPrompt.cs) |
| The gap between speaking | [`ReactionPace.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Reacting/Src/ReactionPace.cs) |
| Specs of the current code (Japanese) | [reaction](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/reaction/spec.md), [conversation-ui](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/conversation-ui/spec.md) |
