---
title: Memory
description: The kinds of memories, what a memory consists of, and how memories are picked out.
---

# Memory

Each character has a memory area of its own, called the memory stream.

There is only one memory area here because this follows a paper written in 2023. The field of LLM memory has probably come a long way since then, so take this only as a reference.

## Kinds of memories {#kinds}

| Kind | What is kept | When |
| --- | --- | --- |
| [Observation](./observation.md) | What the user is doing. One or two sentences | When the user starts doing something else |
| [Action](./action.md#running-an-action) | What the character [is going to do](./planning.md). One sentence | When an action starts |
| [Conversation](./conversation.md#where-a-conversation-ends) | A summary of what was said with the user. Two or three sentences | When a conversation ends |
| [Thought](./action.md#built-in-actions) | What it thought during an action. One to three sentences | When it has thought |
| [Reflection](./reflection.md#reflection) | What it realized. One or two sentences | When it has reflected |

## What a memory consists of

| Item | Content |
| --- | --- |
| Kind | One of the five above |
| Text | What is kept, as listed above |
| Created | When it happened |
| Last used | When it was last picked out |
| Importance | 1 to 10, scored by the AI |
| Embedding | Numbers that stand for the meaning of the text, [computed on the PC](../architecture/ai-connection.md#embeddings) |

The text is saved first. Importance and embedding are filled in afterwards. A memory can be picked out once it has both.

### Importance

The AI scores a memory from the character's point of view, with examples for both ends of the scale.

| For | 1 is like | 10 is like |
| --- | --- | --- |
| Observations and actions | Brushing teeth, making the bed | A break-up, passing an exam |
| Conversations | A morning greeting | Talking about breaking up, a quarrel |
| Thoughts and reflections | "A morning walk feels good" | "What I value most is the time I spend with the user" |

## Picking out memories {#retrieval}

Given a text that says what the memories should relate to, every memory gets three points.

| Point | Calculation |
| --- | --- |
| Recency | `0.995^h`, where `h` is the number of hours since it was last used |
| Importance | The memory's score from 1 to 10 |
| Relevance | Cosine similarity between the embeddings of that text and the memory |

Each point is scaled so that the lowest among all memories becomes 0 and the highest becomes 1. The three are added with equal weights, and the highest sums are picked. "Last used" of the picked memories is set to now.

### Where memories are used {#who-asks-what}

| For | Memories related to | Passed to the AI |
| --- | --- | --- |
| [Planning](./planning.md#materials) | The current goal | 15 |
| [A reply](./conversation.md#what-a-reply-is-made-from) | (1) the relationship summary, (2) what is being talked about (the last 4 utterances) | 15 each |
| [A reaction](./reaction.md#from-a-memory-to-a-reaction) | (1) the relationship summary, (2) what triggered the reaction | 15 each |
| [A thought](./action.md#built-in-actions) | The topic | 15 |
| Asking the questions of a [reflection](./reflection.md#reflection) | The observations, actions and conversations since the last reflection | 100 |
| Answering those questions | Each question | 15 each |
| [Goal revision](./reflection.md#goal-revision) | The current goal | 15 |
| The relationship summary | "The user" | 50 |

The memories are passed to the AI in the order they happened, each with its date, time and kind.

### The relationship summary

Two or three sentences on the relationship with the user, from the character's side. It is rewritten whenever a conversation becomes a memory. It is used only to pick out memories, and is not passed to the AI for a reply or a reaction.
