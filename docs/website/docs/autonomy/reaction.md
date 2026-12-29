---
title: Reaction
description: How the character decides whether to speak first or to change its plan.
---

# Reaction

Observations and reflections are the main triggers. Each time, the character chooses from the following:

- Try to talk to the user
- Replan the rest of today
- Do nothing

For example, when the user is coding and the character takes an interest in it, it may try to say something like "What are you doing?" If the character has no interest in coding, on the other hand, it may just ignore it and do nothing.

## From a memory to a reaction

```mermaid
flowchart TD
    memory["A new memory has been scored<br/>(an observation, an action,<br/>a thought or a reflection)"]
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

- **Triggers:** [observations](./observation.md), actions, thoughts and reflections. Conversations are not a trigger.
- **Materials:** the persona, the time, what the character is doing now, the rest of today's plan, the last ten utterances, and the memories that triggered the reaction. Also 15 memories each related to the trigger and to the relationship with the user, picked out [of all memories](./memory.md#who-asks-what).
- **Questions:** whether to speak, and whether to change the plan.
- **Answer:** the words to say, if it speaks. A reason with a clock time, if it changes the plan, which is then [updated](./planning.md#updating-the-plan) for that reason.
