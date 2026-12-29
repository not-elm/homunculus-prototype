---
title: AI connection
description: What is needed from the language model and the embedding model, everything the AI is asked for, and how failures are handled.
---

# AI connection

The AI is reached only through two interfaces. The models behind them can be replaced.

| Interface | What it has to do | What is behind it |
| --- | --- | --- |
| Language model | Answer according to a JSON Schema, return text piece by piece, read pictures, and use [tools](../extending/mods.md#what-it-can-add) | [A ChatGPT model](#chatgpt) |
| Embedding model | Turn a text into numbers that stand for its meaning | [A model running on the PC](#embeddings) |

## What the AI is asked for

| Request | When |
| --- | --- |
| [Rewrite the goal](../autonomy/reflection.md#goal-revision) | Before the plan of a new day |
| [Make the plan of the day](../autonomy/planning.md#the-plan-of-a-day) | At the start of a new day |
| [Split an entry hour by hour](../autonomy/planning.md#breaking-it-down) | At the start of the entry |
| [Split an hour into actions](../autonomy/planning.md#splitting-into-actions) | At the start of the hour |
| [Update the plan](../autonomy/planning.md#updating-the-plan) | When an action ended early, when the user asks for it, or when a conversation or a reaction makes it necessary |
| [Think](../autonomy/action.md#thinking) | When an action asks for it |
| [Look something up on the web and read it](../autonomy/action.md#built-in-actions) | While studying |
| [Read a screenshot](../autonomy/observation.md) | When the user starts doing something else |
| [Score the importance](../autonomy/memory.md#importance) | When a memory is made |
| [Ask the questions of a reflection, and answer them](../autonomy/reflection.md#reflection) | When the importance of observations, actions and conversations adds up to 40 or more |
| [Decide on a reaction](../autonomy/reaction.md) | When a new memory has been scored |
| [Reply](../autonomy/conversation.md#what-a-reply-is-made-from) | When the user says something |
| [Do the check after a reply](../autonomy/conversation.md#after-a-reply) | After a reply |
| [Summarize a conversation](../autonomy/conversation.md#where-a-conversation-ends) | When a conversation has ended |
| [Summarize the relationship](../autonomy/memory.md#the-relationship-summary) | When a conversation has become a memory |

- Replies come as text. Everything else comes as JSON in a fixed form.
- A request can be made before the previous one has finished. A model that handles only one at a time does replies first.
- Text read from the screen or the web is passed as material. It is not treated as an instruction.

## When the AI fails

Failures are divided into five kinds.

| Kind | Example | What the day does |
| --- | --- | --- |
| Waiting helps | Congestion, a failed connection, 120 seconds of silence | Asks again after 30 seconds, doubling the gap each time up to 10 minutes |
| Usage limit | The plan's quota is used up | Asks again after the time it was told, or after 30 minutes |
| Unusable answer | Refused, cut off, or in the wrong form | The same as when waiting helps |
| The user has to act | Not signed in, or the model is not available | Stops |
| Wrong request | Repeating it does not help | Stops |

A stopped day starts again when the user signs in again or restarts the app.

Only the day asks again by itself. For everything else:

| Request | After a failure |
| --- | --- |
| Reply | Shows a message. The user decides whether to send it again |
| Importance and embedding | Filled in when the next memory is made, or at the next start |
| Reflection, relationship summary, goal revision | Tried again when its turn comes |
| Reaction, the check after a reply | Not tried again |

## The ChatGPT model {#chatgpt}

- There is no API key. The quota of the user's ChatGPT plan is used ([OpenAI's guide](https://developers.openai.com/siwc/token-sharing-open-source)).
- Signing in opens a page of OpenAI in the browser.
- The tokens are saved on the PC, encrypted. Signing out revokes and deletes them.
- The quota is shared with every other app that uses the same plan.

## The embedding model {#embeddings}

- [ruri-v3-30m](https://huggingface.co/cl-nagoya/ruri-v3-30m), a model for Japanese with 256 dimensions, runs on the PC. The text does not leave the PC.
- An embedding is saved together with the name of its model. Only embeddings of the same model are compared.
- After the model is changed, the embeddings of all existing memories are computed again at the next start.
