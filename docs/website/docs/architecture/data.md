---
title: Data
description: What is stored on the PC, the tables of the database, and what is sent to the AI.
---

# Data

Everything is stored on the PC, in the folder described in [Getting started](../getting-started.md#where-your-data-is). The app has no server of its own.

## What leaves the PC

| Sent to OpenAI | Not sent |
| --- | --- |
| The persona, plans, and descriptions of the actions | Anything about your screen, files or other apps. The current code does not look at them |
| What you and the character said | Texts for embeddings. They are computed on the PC |
| The memories picked out for a request | The database itself |

:::caution The intended design sends the screen, too
[Observing the user](../autonomy/observation.md#observing-the-user) means showing an AI screenshots of the desktop. If that AI is in the cloud, whatever is on the screen leaves the PC.
:::

Requests ask OpenAI not to store them (`store: false`). What happens with the data beyond that is up to OpenAI's terms and your ChatGPT settings.

The console log contains no texts written by you or the AI, no tokens, and no mail addresses. It does contain folder paths, and with them your Windows user name, so look through it before you attach it to a bug report.

## Persona {#persona}

A persona has eight items. All of them are given to the AI in every request.

| Item | Example |
| --- | --- |
| Name | ミナ |
| Age | 20, or unknown |
| Gender | Male, female, neither, or unknown |
| First person | わたし. Japanese has many words for "I", and they say a lot about a character |
| Innate traits | Quiet, keeps at things |
| Current traits | Interested in stars |
| Lifestyle | Gets up at 8:00 and goes to bed at 23:00 |
| Current goal | Learn ten winter constellations. The character [rewrites this itself](../autonomy/reflection.md#goal-revision) |

The example is the provisional persona that the app creates at the first start. There is no screen for editing it yet. To use another one, change [`ProvisionalPersona.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/ProvisionalPersona.cs) and start without a `memory.db`, or edit the table with an SQLite tool while the app is closed.

## Tables

`memory.db` is one SQLite file.

```mermaid
erDiagram
    personas ||--o{ plan_entries : "plans"
    personas ||--o{ chat_utterances : "talks"
    personas ||--o{ activity_records : "log"
    personas ||--o{ memories : "remembers"
    personas ||--o| relationship_summaries : "sees the user as"
    personas ||--o{ goal_revisions : "changes its goal"
    activity_records ||--o{ activity_record_details : "details"
    memories ||--o{ reflection_evidence : "is based on"
    goal_revisions ||--o{ goal_revision_evidence : "is based on"
```

| Table | Content |
| --- | --- |
| `personas` | The eight items |
| `plan_entries` | The plan of each day: start time and sentence. A remake replaces the rows of the day |
| `chat_utterances` | Everything said, by whom and when |
| `activity_records`, `activity_record_details` | The log in the plan panel. For you to read, never used by the character |
| `memories` | The [memory stream](../autonomy/memory.md) with importance, embedding and the name of the embedding model |
| `conversation_ends`, `memory_chat_marks` | Where conversations end, and up to where they have become memories |
| `relationship_summaries` | One summary per persona |
| `reflection_evidence`, `reflection_marks` | Which memories a reflection is based on, and up to where observations have been counted |
| `goal_revisions`, `goal_revision_evidence` | The old and the new goal per day, and the reasons |

The schema is in [`MemoryDatabaseSchema.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Memory/Sqlite/Src/MemoryDatabaseSchema.cs). It is at version 8, and a database of an older version is brought up to date when it is opened. If you change the schema, add a step at the end of `Migrations` and leave the earlier ones alone.
