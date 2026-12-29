---
title: Memory
description: What a memory consists of, and how useful memories are picked out.
---

# Memory

A persona's memories form one long list in the order they were made, the **memory stream**. They cannot all be sent to the AI each time, so the app picks out a few that matter now.

## What a memory consists of

| Item | Meaning |
| --- | --- |
| Kind | **Observation** (something that happened), **thought** (something it thought during an action), or **reflection** (something it realized) |
| Text | One to three sentences in plain language |
| Created | When it happened |
| Last used | When it was last picked out |
| Importance | 1 to 10, scored by the AI |
| Embedding | 256 numbers that stand for the meaning of the text, computed on the PC |

The text is saved first. Importance and embedding are filled in afterwards, and if that fails they are filled in later. So a memory is never lost because the AI could not be reached, but it cannot be picked out until both are there. The oldest memory is filled in first, and the first failure stops the rest. So one memory that can never be scored holds up all the newer ones.

### Importance

The AI scores each memory from the character's point of view, with examples for both ends of the scale.

| For | 1 is like | 10 is like |
| --- | --- | --- |
| Actions | Brushing teeth, making the bed | A break-up, passing an exam |
| Conversations | A morning greeting | Talking about breaking up, a quarrel |
| Thoughts and reflections | "A morning walk feels good" | "What I value most is the time I spend with the user" |

Everyday actions come out as 1 or 2.

## Picking out memories {#retrieval}

Given a question (any text), each memory gets three points:

| Point | How |
| --- | --- |
| Recency | 0.995 to the power of the hours since it was last used |
| Importance | The score |
| Relevance | Cosine similarity between the embeddings of the question and the memory |

Each of the three is stretched to 0–1 among the candidates, and the sum decides. This is the formula in the paper, with real hours instead of game hours. The memories picked out count as used now, so what is recalled often stays easy to recall.

:::note The published code of the paper differs from its text
The published code ranks memories by when they were last used instead of measuring hours, in a way that gives the most recently used memory the lowest recency, and it weights recency with 0.5, relevance with 3 and importance with 2. This prototype follows the text.
:::

### Who asks what

| For | Question | Number |
| --- | --- | --- |
| A reply | (1) the relationship summary, (2) the last 4 utterances | 15 each |
| A reaction | (1) the relationship summary, (2) what it is reacting to | 15 each |
| A thought | The topic | 15 |
| A reflection | Each of the 3 questions it asked itself | 15 each |
| Rewriting the goal | The current goal | 15 |
| The relationship summary | "The user" | 50 |

The memories are passed to the AI in the order they happened, each with its date, time and kind. The date matters: this character may live for months, and without it, it would talk about something from last month as if it had just happened.

### The relationship summary

Two or three sentences about you and the character, from the character's side. It is rewritten in the background whenever a conversation becomes a memory. It is used only as a question for picking out memories, and is not shown to the AI when it writes a reply.

It has a side effect: the 50 memories picked out for it count as used now. Until there are more than 50, recency makes no difference right after each summary.

## Embeddings

The embeddings are computed on the PC by [ruri-v3-30m](https://huggingface.co/cl-nagoya/ruri-v3-30m), a small model for Japanese, through Unity's Inference Engine. No text leaves the PC for this. See [AI connection](../architecture/ai-connection.md#embeddings) for the numbers.

:::caution
The model is made for Japanese. If you want the character to speak another language, replace it.
:::

## Where to look

| | |
| --- | --- |
| Adding memories | [`MemoryKeeper.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/MemoryKeeper.cs) |
| Picking them out | [`MemoryRetriever.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/MemoryRetriever.cs) |
| The relationship summary | [`RelationshipKeeper.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/RelationshipKeeper.cs) |
| Specs (Japanese) | [memory-stream](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/memory-stream/spec.md), [memory-retrieval](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/memory-retrieval/spec.md), [text-embedding](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/text-embedding/spec.md) |
