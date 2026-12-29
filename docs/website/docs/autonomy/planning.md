---
title: Planning
description: How the day is planned, split into actions, and remade along the way.
---

# Planning

Planning has two levels. A **plan** divides the day into a few entries in plain sentences. A **schedule** divides only the current entry into actions the app can run. Neither is written by hand: the AI writes them, and the app checks them.

```mermaid
flowchart TD
    start(["A new day at 04:00,<br/>or the first launch of the day"])
    goal["Rewrite the current goal<br/>if memories give a reason"]
    plan["Make the plan<br/>5 to 8 entries"]
    split["Split the current entry<br/>into 1 to 8 actions"]
    run["Run the actions by the clock"]
    over{"Is the day over?"}

    start --> goal --> plan --> split --> run
    run -- "the entry ends" --> over
    over -- "no" --> split
    over -- "yes" --> start
```

## The plan of a day

- **A day runs from 04:00 to 04:00** in the PC's local time, so staying up past midnight still belongs to the same day.
- There is one plan per day. If one is already saved, it is used as it is, and the AI is not asked. Closing and opening the app does not change it.
- A plan made at noon covers only noon to 04:00.

What the AI gets:

| Material | Why |
| --- | --- |
| The eight items of the [persona](../architecture/data.md#persona) | The day should fit its traits, lifestyle and goal |
| The date, the day of the week, and the range to plan | |
| What the character can do: the descriptions of all registered actions | It must plan only things it can do |
| The previous plan, with a note that it may not have gone that way | To avoid repeating the same day |

What comes back is a list of start times and sentences. An entry lasts until the next one starts, so there are no gaps and no overlaps to fix. The app drops entries it cannot use (a time it cannot read, an empty sentence, and so on) and gives up only if nothing is left.

:::info Memories are not used here
The planner does not get memories directly. What the character has learned reaches the plan through its [goal](./reflection.md#goal-revision).
:::

## Splitting an entry into actions

When an entry's time comes, it is split into actions. The AI chooses from the list of registered actions and writes, for each one:

- when it starts,
- the ID of the action,
- **the detail**: one sentence on what exactly to do this time, such as "Recall the shape of Orion and think about where Betelgeuse is".

The detail is what gives a small set of actions some variety. It is passed to the action, and when the action starts, it becomes a memory.

The result is not saved. After a restart, the rest of the entry is split again.

## Following the clock

- One action runs at a time, until its end time. If it ends early or fails, the character waits for that time.
- Actions whose time is already over are skipped, for example after the PC was asleep.
- If the AI cannot be reached, the app asks again after 30 seconds, then doubles the wait up to 10 minutes. When the usage limit has been reached, it waits for as long as OpenAI says, or for 30 minutes if OpenAI does not say.
- If waiting will not help (not signed in, a request that is wrong), the day stops and the reason goes to the console.

## Remaking the plan

Plans change along the way. A remake replaces only what comes after now. Past entries stay, and the current one is cut off there, so that the new plan can take over.

| Trigger | How it is noticed |
| --- | --- |
| You press **作り直す** ("Remake") in the plan panel | No reason is given, so the AI is asked to make the rest different from before |
| Something came up in a conversation | After each reply the AI is asked whether the plan has to change, for example because of a promise. The reason goes along with the request, and the AI is told to leave unrelated entries alone |
| A [reaction](./reaction.md) | The character itself wants to do something else. At most once every two hours |

The current action goes on until the new plan is ready. If the remake fails, the old plan simply continues.

## Where to look

| | |
| --- | --- |
| Making and remaking plans | [`Hmcs.Planning/DailyPlanner.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Planning/Src/DailyPlanner.cs), `DailyPlanPrompt.cs`, `ReplanPrompt.cs` |
| Splitting an entry | [`PlanDecomposer.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Planning/Src/PlanDecomposer.cs), `DecompositionPrompt.cs` |
| Following the clock | [`Hmcs.Living/DayLoop.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/DayLoop.cs) |
| Specs (Japanese) | [daily-planning](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/daily-planning/spec.md), [plan-decomposition](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/plan-decomposition/spec.md), [day-loop](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/day-loop/spec.md), [replanning](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/replanning/spec.md) |
