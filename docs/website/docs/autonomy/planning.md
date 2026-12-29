---
title: Planning
description: How a day is planned from the goal and memories, broken down into actions, and updated along the way.
---

# Planning

:::note This page describes the intended design
The code does not do all of this yet. See [where the docs and the code differ](../status.md#docs-and-code).
:::

As in the [paper](https://arxiv.org/abs/2304.03442), planning starts with something rough and refines it recursively: first a plan for the whole day, then hour by hour, then actions. It is based on the character's **current goal** and the **memories** related to it. None of it is written by hand: the AI writes it, and the app checks it.

| Level | What is split | Example |
| --- | --- | --- |
| **Plan of the day** | The day, into 5 to 8 entries | 13:00–17:00 Learn winter constellations |
| **Hourly plan** | The current entry, hour by hour | 14:00–15:00 Look into the constellations around Orion |
| **Actions** | The current hour, into registered actions | 14:00–14:30 Study: "Find out what Canis Major looks like and how to spot it" |

```mermaid
flowchart TD
    start(["A new day at 04:00,<br/>or the first launch of the day"])
    goal["Rewrite the current goal<br/>if memories give a reason"]
    recall["Search all memories for<br/>those related to the goal"]
    day["Make the <b>plan of the day</b><br/>5 to 8 entries"]
    hours["Split the current entry<br/><b>hour by hour</b>"]
    split["Split the current hour<br/>into <b>actions</b>"]
    run["Run the actions<br/>one by one"]
    update["Update the rest<br/>of the plan"]

    start --> goal --> recall --> day --> hours --> split --> run
    run -- "ended early" --> update --> split
    run -- "next hour" --> split
    run -- "next entry" --> hours
    run -- "next day" --> start
```

## The plan of a day

- **A day runs from 04:00 to 04:00** in the PC's local time, so staying up past midnight still belongs to the same day.
- There is one plan per day. If one is already saved, it is used as it is, and the AI is not asked. Closing and opening the app does not change it.
- A plan made at noon covers only noon to 04:00.

What the AI gets:

| Material | Why |
| --- | --- |
| **The current goal** | The day should lead toward it |
| **A list of memories related to the goal**: 15 of them, [picked out](./memory.md#who-asks-what) of all its memories | The plan should pick up from what the character has done and realized |
| The other items of the [persona](../architecture/data.md#persona) | The day should fit its traits and lifestyle |
| The date, the day of the week, and the range to plan | |
| What the character can do: the descriptions of all registered actions | It must plan only things it can do |
| The previous plan, with a note that it may not have gone that way | To avoid repeating the same day |

The AI is asked to base the plan on the goal and the memories. If the goal is "learn ten winter constellations" and there is a memory that says "I can draw Orion without looking now", the day starts with the next constellation. If no memories can be picked out, the plan is made without them, so that the day does not stop.

What comes back is a list of start times and sentences. An entry lasts until the next one starts, so there are no gaps and no overlaps to fix. The app drops entries it cannot use (a time it cannot read, an empty sentence, and so on) and gives up only if nothing is left.

## Breaking it down

When an entry's time comes, it is split hour by hour. When each of those hours begins, it is split into actions. Both times the AI gets the goal and the memories, as for the plan of the day, together with the plan one level up and the range to split.

- **Only the current part is broken down.** Plans change along the way, so details for later would be wasted.
- **What needs no splitting is not split.** An entry of an hour or less goes straight to actions. Something that goes on without a break, such as sleeping, is a single action.
- **Only the plan of the day is saved.** After a restart, the rest of the current entry is split again.

### Splitting into actions

The AI chooses from the list of registered actions and writes, for each one:

- when it starts,
- the ID of the action,
- **the detail**: one sentence on what exactly to do this time, such as "Find out what Canis Major looks like and how to spot it".

The detail is what gives a small set of actions some variety. It is passed to the action, and when the action starts, it becomes a memory.

## Following the clock

- One action runs at a time. When its end time comes, it is stopped and the next one starts.
- **If it ends early, the character does not wait for that time.** The app [updates the rest of the plan](#updating-the-plan) from what was done and the time it is now, decides the next action, and starts it right away. The same goes for an action that fails.
- Actions that end at once, or keep failing, would each cost another request. When that goes on, the app leaves a gap before the next update.
- Actions whose time is already over are skipped, for example after the PC was asleep.
- If the AI cannot be reached, the app asks again after 30 seconds, then doubles the wait up to 10 minutes. When the usage limit has been reached, it waits for as long as OpenAI says, or for 30 minutes if OpenAI does not say.
- If waiting will not help (not signed in, a request that is wrong), the day stops and the reason goes to the console.

## Updating the plan

Plans change along the way. An update replaces only what comes after now. Past entries stay, and the current one is cut off there, so that the new plan can take over.

| Trigger | How it is noticed |
| --- | --- |
| **An action ended early** | It ends before its end time. What was done goes along with the request, the time from now on is planned anew, and the next action is decided |
| You press **作り直す** ("Remake") in the plan panel | No reason is given, so the AI is asked to make the rest different from before |
| Something came up in a conversation | After each reply the AI is asked whether the plan has to change, for example because of a promise. The reason goes along with the request, and the AI is told to leave unrelated entries alone |
| A [reaction](./reaction.md) | The character itself wants to do something else. At most once every two hours |

The current action goes on until the new plan is ready. Only after an early end is there nothing to go on with, so the character waits for the new plan. If the update fails, the old plan simply continues.

## Where to look

| | |
| --- | --- |
| Making and updating plans | [`Hmcs.Planning/DailyPlanner.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Planning/Src/DailyPlanner.cs), `DailyPlanPrompt.cs`, `ReplanPrompt.cs` |
| Splitting into actions | [`PlanDecomposer.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Planning/Src/PlanDecomposer.cs), `DecompositionPrompt.cs` |
| Following the clock | [`Hmcs.Living/DayLoop.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/DayLoop.cs) |
| Picking out memories | [`MemoryRetriever.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/MemoryRetriever.cs) |
| Specs of the current code (Japanese) | [daily-planning](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/daily-planning/spec.md), [plan-decomposition](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/plan-decomposition/spec.md), [day-loop](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/day-loop/spec.md), [replanning](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/replanning/spec.md) |
