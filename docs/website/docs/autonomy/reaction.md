---
title: Reaction
description: How the character decides whether to speak first or to change its plan, and the limits on that.
---

# Reaction

When there is a new memory, the character decides whether to speak to the user first, and whether to change the rest of today's plan.

## From a memory to a reaction

```mermaid
flowchart TD
    memory["A new memory has been scored<br/>(what the user does, an action,<br/>a thought or a reflection)"]
    quiet["Wait until 15 seconds pass<br/>without another one"]
    allowed{"May it react<br/>now?"}
    ask["Ask the AI:<br/>speak? change the plan?"]
    nothing(["Do nothing"])
    speak["Speak first"]
    replan["Update the plan"]

    memory --> quiet --> allowed
    allowed -- "no" --> nothing
    allowed -- "yes" --> ask
    ask -- "neither" --> nothing
    ask --> speak
    ask --> replan
```

- **Triggers:** [what the user is doing](./observation.md#observing-the-user), the character's own actions, thoughts and reflections. Conversations are not a trigger.
- **Materials:** the persona, the time, what the character is doing now, the rest of today's plan, the last ten utterances, and the memories that triggered the reaction. Also 15 memories each related to the trigger and to the relationship with the user, picked out [of all memories](./memory.md#who-asks-what).
- **Questions:** whether to speak, and whether to change the plan. What the limits rule out is not asked.
- **Answer:** the words to say, if it speaks. A reason with a clock time, if it changes the plan, which is then [updated](./planning.md#updating-the-plan) for that reason.

## Limits

The app enforces these, whatever the AI answers.

| For | Limit |
| --- | --- |
| Decisions triggered by anything but a reflection | Once an hour at most, and only while the character may speak |
| Decisions triggered by a reflection | None |
| Speaking first | One hour after the last utterance from either side |
| If the user did not answer the last time | Two hours |
| If the user did not answer twice or more in a row | Four hours. Back to one hour once the user says something |
| Updating the plan from a reaction | Once every two hours at most |
| While asleep, or without a plan for today | No reaction |
| While the user is away from the PC, while a reply is being written, while the user is typing, or while the bubble of the character's last words is still open | It does not speak |

The gap between speaking is computed from the saved conversation, so restarting the app does not reset it.

## Speaking first

What the AI is told:

- Speak only if there is clearly something to say or to ask. One or two spoken sentences.
- Do not repeat what was said recently.
- Do not blame the user for not answering, and do not press for an answer.
- Do not claim to have done something that is only planned.
- Do not make offering help the center of the talk.

How it is shown:

- In a bubble next to the character, with a **返事をする** ("Reply") button.
- Without a sound, without bringing the window to the front, and without taking the keyboard.
- The bubble disappears once the app has been in front for ten minutes in total, or after four hours.
- The words are saved as an ordinary utterance. If the user answers, the conversation continues from there.
