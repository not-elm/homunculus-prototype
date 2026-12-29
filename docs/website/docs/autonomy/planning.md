---
title: Planning
description: How a day is planned, broken down, followed and updated.
---

# Planning

The character makes a plan for the day, and breaks it down recursively into hours and then into actions.

| Level | Split | When | Example |
| --- | --- | --- | --- |
| **Plan of the day** | The day, into 5 to 8 entries | At the start of a new day | 13:00–17:00 Learn winter constellations |
| **Hourly plan** | The current entry, hour by hour | At the start of the entry | 14:00–15:00 Look into the constellations around Orion |
| **Actions** | The current hour, into registered [actions](./action.md) | At the start of the hour | 14:00–14:30 Study: "Find out what Canis Major looks like and how to spot it" |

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
    run -- "ended early" --> update --> hours
    run -- "next hour" --> split
    run -- "next entry" --> hours
    run -- "next day" --> start
```

## Materials

At every level, and when [updating the plan](#updating-the-plan), the AI gets:

- **The current goal**
- **A list of memories related to the goal:** 15, [picked out of all memories](./memory.md#who-asks-what)
- The [persona](../architecture/data.md#persona)
- The date, the day of the week, and the range to split
- The descriptions of all registered actions
- The plan to build on: the previous plan for the plan of the day, the plan one level up when breaking it down, and the current plan when updating

If the memories cannot be picked out, the plan is made without them.

## The plan of a day

- A day runs from 04:00 to 04:00 the next day, in the PC's local time.
- There is one plan per day. It is saved, and stays the same after a restart.
- A plan made during the day covers the time from then until 04:00.
- It does not repeat the day of the previous plan.
- The AI answers with a list of start times and sentences. An entry lasts until the next one starts.
- Entries with an unreadable time or no text are dropped. If none are left, the request has failed.

## Breaking it down

- Only the current entry and the current hour are broken down. Later ones wait until their time comes.
- An entry of an hour or less is split directly into actions.
- Something that goes on without a break, such as sleeping, is a single action.
- The result is not saved. After a restart, the rest of the current entry is split again.

### Splitting into actions

For each action, the AI answers with:

- The start time
- The ID of the action, chosen from the registered ones
- The `detail`: one sentence on what exactly to do this time

## Following the clock

- Actions run one at a time. At its end time, an action is stopped and the next one starts.
- If an action ends early, the character does not wait for the end time. The plan is [updated](#updating-the-plan), and the next action starts. The same goes for an action that fails.
- If actions keep ending right away or failing, the gap before the next update grows from 30 seconds up to 10 minutes.
- Actions whose end time has passed are skipped.
- When a request to the AI fails, [the rules for failures](../architecture/ai-connection.md#when-the-ai-fails) apply.

## Updating the plan

The entries after now are replaced by a new plan, which is broken down again from the current entry on. Past entries stay.

| Trigger | What the AI is told |
| --- | --- |
| An action ended early | What was done, and the time it is now |
| The user pressed **作り直す** ("Redo") in the plan panel | Make the rest different from before. Keep promises to the user |
| A [conversation](./conversation.md#after-a-reply) made it necessary | The reason. Keep the other entries |
| A [reaction](./reaction.md) decided on it | The reason. Keep the other entries |

- The current action goes on until the new plan is ready. After an early end, the character waits for it.
- If the update fails, the old plan continues.
