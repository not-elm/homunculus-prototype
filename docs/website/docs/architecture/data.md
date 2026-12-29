---
title: Data
description: The items of a persona, what is saved on the PC, and what is sent to the AI.
---

# Data

All data is saved on the user's PC. The app has no server of its own.

## Persona

A persona consists of eight items.

| Item | Example |
| --- | --- |
| Name | ミナ (Mina) |
| Age | 20. May be unknown |
| Gender | Male, female, neither, or unknown |
| First person | わたし. The word it uses for "I" |
| Innate traits | Quiet, and steady at what it does |
| Learned traits | Interested in the stars |
| Lifestyle | Gets up at 8 and goes to bed at 23 |
| Current goal | Learn ten winter constellations. The character [rewrites this itself](../autonomy/reflection.md#goal-revision) |

## What is saved {#what-is-stored}

Everything is in one SQLite file, in the app's data folder of the OS user (Unity's `persistentDataPath`). Only the sign-in tokens are in a separate file, [encrypted](./ai-connection.md#chatgpt).

| Data | Content |
| --- | --- |
| Persona | The eight items |
| Plans | The entries of each day, with start time and text |
| Conversation | All utterances with their times, and where conversations end |
| Memories | The [memory stream](../autonomy/memory.md). Reflections are linked to the memories they are based on |
| Relationship summary | [The relationship with the user](../autonomy/memory.md#the-relationship-summary) |
| Goal revisions | The old goal, the new goal, and the memories they are based on, for each day |
| Log of events | What the plan panel shows. It is for the user to read, and the character does not use it |

## What is sent to the AI {#what-leaves-the-pc}

Sent:

- The persona, the plan, and the descriptions of actions
- What the user and the character said
- The memories picked out
- Screenshots of the desktop ([observing the user](../autonomy/observation.md#observing-the-user))

Not sent:

- Text to be turned into embeddings. That is done on the PC
- What the user types in other apps. It is not captured
- The log of events

Text written by the user or the AI, tokens, and email addresses are not written to the developer log (the console).
