---
title: Reflection and goals
description: Reflection, which keeps what the character realizes from its memories, and goal revision, which builds on it.
---

# Reflection and goals

## Reflection

From what has happened, the character realizes something about the user or about itself, and keeps it as a memory.

```mermaid
sequenceDiagram
    participant M as Memory stream
    participant R as Reflection
    participant AI
    M->>R: Importance of observations, actions and<br/>conversations adds up to 40 or more
    R->>M: Pick 100 out of all memories
    R->>AI: The memories picked out
    AI-->>R: 3 questions
    loop For each question
        R->>M: Pick 15 out of all memories
        R->>AI: The question and the numbered memories
        AI-->>R: One realization, and the numbers it is based on
        R->>M: Keep it as a reflection, linked to its evidence
    end
```

- **When:** when the importance of the observations, actions and conversations not yet reflected on adds up to 40 or more. Thoughts and reflections do not count.
- **Materials:** 100 memories related to the observations, actions and conversations since the last reflection, picked out [of all memories](./memory.md#who-asks-what).
- **Questions:** three questions about the user or the character itself that can be answered only by putting several memories together.
- **Realizations:** one per question, in one or two sentences. They do not restate what happened. Those without valid evidence are dropped.
- Conversations and the day do not wait for a reflection.
- If one question fails, the others go on. If nothing could be kept, it is tried again once the next observation, action or conversation has been scored, or at the next start.

A realization is picked out like any other memory. It can be the evidence of the next reflection, and can trigger a [reaction](./reaction.md).

## Goal revision

The persona's **current goal**, such as "learn ten winter constellations", is rewritten based on memories.

- **When:** right before the plan of a new day is made. It is skipped if there are no new memories since the last time.
- **Materials:** 15 memories related to the current goal, picked out [of all memories](./memory.md#who-asks-what), and the new reflections since the last time, up to 30.
- **Answer:** keep the goal, or a new goal with the memories it is based on. The goal changes only if the memories give a reason: it was reached, the character's interest moved on, or it found something to continue with.
- **The new goal:** what to learn and think about, in one sentence of up to 60 characters. Helping the user is not at its center.
- If the new goal breaks these rules or has no valid evidence, the old one stays.
- The other items of the persona are not rewritten.
