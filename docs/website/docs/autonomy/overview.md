---
title: How the character lives
description: The loop of planning, acting, observing, remembering, reflecting and reacting, and how it differs from the paper.
---

# How the character lives

:::note This page describes the intended design
The code does not do all of this yet. See [where the docs and the code differ](../status.md#docs-and-code).
:::

The autonomy is a loop. The character makes a plan from its goal and its memories, does what the plan says, remembers what it did and saw, and thinks about what it remembers. What it thinks changes its goal and its plan, and so changes what it does next.

```mermaid
flowchart TD
    persona["<b>Persona</b><br/>traits, lifestyle,<br/>current goal"]
    plan["<b>Plan</b><br/>day → hours → actions"]
    action["<b>Action</b><br/>one at a time, by the clock"]
    talk["<b>Conversation</b><br/>with you"]
    watch["<b>Observation</b><br/>what you do on the PC"]
    memory[("<b>Memory stream</b><br/>observations, thoughts,<br/>reflections")]
    reflection["<b>Reflection</b>"]
    reaction["<b>Reaction</b>"]
    goal["<b>Goal revision</b><br/>before each new day"]

    persona --> plan --> action
    action -- "ended early" --> plan
    memory -- "memories<br/>about the goal" --> plan
    action -- "what it did,<br/>what it thought" --> memory
    watch -- "what it saw" --> memory
    talk -- "what was<br/>said" --> memory
    memory -- "what it<br/>recalls" --> talk
    memory --> reflection -- "what it<br/>realized" --> memory
    memory --> reaction
    reaction -- "update<br/>the plan" --> plan
    reaction -- "speak first" --> talk
    talk -- "a promise or a request" --> plan
    memory --> goal --> persona
```

| Part | In one sentence | Page |
| --- | --- | --- |
| Planning | Plans the day in broad strokes from its goal and memories, then breaks it down into hours, and those into actions | [Planning](./planning.md) |
| Action | Runs registered actions one by one, and lets them move the body, think, and write to the log | [Action](./action.md) |
| Observation | Turns what you do, what it does, and what is said into memories | [Observation](./observation.md) |
| Memory | Scores all memories, and picks out the useful ones by recency, importance and relevance | [Memory](./memory.md) |
| Reflection | Once enough has happened, asks itself questions about its memories and keeps the answers, which can lead to a new goal | [Reflection and goals](./reflection.md) |
| Reaction | Decides whether something it saw, did or thought is worth talking about, or worth changing the plan for | [Reaction](./reaction.md) |
| Conversation | Answers in character, and notices promises | [Conversation](./conversation.md) |

## Compared with the paper

The elements come from [Generative Agents](https://arxiv.org/abs/2304.03442). The paper's agents live with others in a sandbox town that has its own clock. This character lives alone, in real time, and every request to the AI counts against somebody's quota. Most of the differences come from that.

| Element | In the paper | In this prototype |
| --- | --- | --- |
| Observation | Events the agent perceives directly: its own behavior, and that of other agents and objects | What you do on the PC, its own actions, and its conversations with you |
| Memory stream | Observations, reflections and plans | Observations, thoughts and reflections. Plans are kept in a separate table |
| Retrieval | Recency (0.995 per game hour) + importance + relevance, each scaled to 0–1, with equal weights | The same: all memories are scored. The hours are real |
| Reflection | Starts when the importance of recent events adds up to more than 150. The latest 100 records, 3 questions, 5 insights for each | Starts at 40. 100 memories picked out of all of them, 3 questions, 1 insight for each |
| Planning | 5 to 8 broad chunks, then hour-long chunks, then 5 to 15 minutes | The same recursion: 5 to 8 entries, then hours, then registered actions. Only the current part is broken down |
| Reaction | At every time step, decides whether to continue the plan or react | Only when there is a new memory other than a conversation, and at most once an hour except for reflections |
| Dialogue | Each utterance is based on the memories about the other agent and the dialogue so far | The same idea, plus today's plan |
| Goal | A summary of the agent, goals included, is made anew from its memories at regular intervals | The persona is fixed except for the current goal, which memories can change before each new day's plan |

This character's ordinary actions score only 1 or 2. Counting only its own actions and conversations, we estimate that a threshold of 40 makes it reflect about twice a day. With the paper's 150 it would be once in two days. The paper's agents reflected two or three times a day. Once it observes what you do as well, the scores add up faster, and the 40 will have to be reconsidered.

## A day, as an example

This is an invented example to show how the parts fit together.

| Time | What happens |
| --- | --- |
| 04:00 | A new day starts. The character rewrites its goal if its memories give it a reason. It makes a plan from the goal and the memories related to it, and keeps sleeping |
| 08:00 | The plan says "have breakfast, then start on the constellations". The entry is split hour by hour, and the first hour into two actions: eat, then study. It starts to eat, and that becomes a memory, with a score for its importance |
| 08:01 | The new memory triggers the question "should I react?". Usually the answer is no |
| 08:20 | Breakfast is over ten minutes early. Instead of waiting, the character updates the plan and starts to study |
| 08:40 | While studying, it writes a short thought about Orion. That becomes a memory too, but less than an hour has passed, so the question is not asked again |
| 10:30 | It notices that you have moved to another window, and has the AI look at a screenshot. "The user is editing a photo of the night sky" becomes a memory |
| 10:31 | More than an hour has passed since the last time, so it is asked again whether to react. It happens to be studying constellations, so it speaks to you first |
| 12:10 | You ask it to look for a constellation together at 21:00. It answers, notices the promise, and updates the plan from 12:10 on |
| 17:00 | The scores of what it has observed since the last time add up to 40. It reflects, and keeps a realization about you or about itself |
| 17:01 | The once-an-hour limit does not apply to reflections, so it is asked right away whether to react. It decides to change its evening to get ready for 21:00 |
| 23:00 | It goes to sleep. It does not react while sleeping |
