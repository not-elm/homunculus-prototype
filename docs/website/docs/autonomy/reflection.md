---
title: Reflection and goals
description: How the character turns events into realizations, and realizations into a new goal.
---

# Reflection and goals

Observations only say what happened. Reflection turns them into something more general, such as what you like, or what the character itself cares about. Goal revision carries that into the next day.

## Reflection

```mermaid
sequenceDiagram
    participant M as Memory stream
    participant R as Reflector
    participant AI
    M->>R: Importance of new observations adds up to 40
    R->>AI: The latest 100 memories
    AI-->>R: 3 questions
    loop For each question
        R->>M: Pick out 15 memories
        R->>AI: The question and the numbered memories
        AI-->>R: One realization, and the numbers it is based on
        R->>M: Keep it as a reflection, linked to its evidence
    end
```

- **When:** when the importance of the observations not yet reflected on adds up to 40. Thoughts and reflections do not count, so reflections cannot set each other off.
- **Questions:** three questions about you or itself that can be answered only by putting several memories together.
- **Realizations:** one per question, in one or two sentences, with the numbers of the memories it is based on. A realization without valid evidence is thrown away.
- **In the background:** neither conversations nor the day wait for it. Each realization is saved as soon as it is written, and if one question fails, the others go on. Only if nothing at all could be kept does it try again, once the next observation has been scored or at the next start.

A realization is a memory like any other. It is recalled in conversations, it can be the evidence of the next reflection, and it can trigger a [reaction](./reaction.md).

There is no screen that shows reflections yet. They are in the `memories` table, and their evidence is in `reflection_evidence`.

:::note What we learned about the prompt
In the first run with the real AI, all three "realizations" were one or two memories in other words. The instructions now say that a question must need several memories, and that a realization must not restate what happened.
:::

## Goal revision

The persona has a **current goal** in one sentence, such as "learn ten winter constellations". The planner sees the persona but not the memories, so the goal is the way for memories to change how the days are spent.

- **When:** right before the plan of a new day is made, at most once per day. If nothing was added to the memory stream since the last time, it is skipped.
- **Material:** the reflections since the last time (up to 30), and 15 memories picked out with the current goal as the question.
- **Answer:** keep the goal, or a new one with its evidence. The AI is told to change it only if the memories give a reason: the goal was reached, its interest moved on, or it found something to continue with.
- **Checks:** one line, 60 characters at most, at least one valid piece of evidence. Otherwise the old goal stays.

A new goal is used from that day's plan on, and the log shows the old and the new goal. Only the goal changes; the persona's traits never do.

The AI is also told not to make helping you the center of the goal. The character is supposed to have a life of its own.

## Where to look

| | |
| --- | --- |
| Reflection | [`Reflector.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/Reflector.cs), `ReflectionQuestionPrompt.cs`, `ReflectionInsightPrompt.cs` |
| Goal revision | [`GoalReviser.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/GoalReviser.cs), `GoalRevisionPrompt.cs` |
| Specs (Japanese) | [reflection](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/reflection/spec.md), [goal-revision](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/goal-revision/spec.md) |
