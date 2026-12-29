---
title: Observation
description: What the character notices, what it does not, and how to add a new source.
---

# Observation

An observation is a memory of something that happened. Everything else starts from observations: without them there is no reflection, no reaction, and no growth. The author considers this an especially important element, but there is little this prototype can observe.

## What it observes

| Source | When | What is written |
| --- | --- | --- |
| Its own actions | When an action starts | The [detail](./planning.md#splitting-an-entry-into-actions) as it is, for example "Recall the shape of Orion" |
| Conversations with you | When a conversation has ended | A summary in two or three sentences, from the character's side, including what is worth remembering about you |
| Being ignored | When it spoke first and you did not answer | What it said, and that there was no answer |

- Only the start of an action is recorded. The prompts tell the AI that something started is not necessarily something finished.
- Lines an action writes to the log are not memories. The log is for you, the memory stream is for the character.

### Where a conversation ends

A chat window has no clear end, so the AI decides. After every reply it looks at the last ten utterances and answers two questions: did your latest message start a new conversation, and did this reply end one? The utterances between two such points become one observation.

The app also ends a conversation by itself in two cases: right before the character speaks first, and at the next start if the app was closed in the middle.

## What it does not observe

- Whether you are at the PC
- What you do on the PC: windows, keyboard, mouse
- What is on the screen

The original idea was to pick up roughly what you are doing through event hooks of the Windows API, and to have an AI work out the details from screenshots. It was not built. With a cloud AI, screenshots of somebody's desktop leave the PC. With a local AI, a model that can read screens has to stay in memory while you work. [Open problems](../open-problems.md#security) has more on this.

## Adding a new source

Technically it does not take much:

1. Write something that notices an event and calls `MemoryKeeper.AddObservation(source, text, created)`. [`ActionObserver.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/ActionObserver.cs) is the shortest example.
2. Add a value to [`MemorySource`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Remembering/Src/MemorySource.cs). Handle it wherever the source decides something: `MemoryRow.cs` (how it is stored), `ImportancePrompt.cs` (the examples shown when the [importance](./memory.md#importance) is scored) and `MemoryLines.cs` (what the AI is told it is). The `memories` table checks the value too, so it has to be rebuilt in a new version of the database. Version 7 in [`MemoryDatabaseSchema.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Memory/Sqlite/Src/MemoryDatabaseSchema.cs) did exactly that for reflections. If you miss one of these, all you get is a warning in the console.
3. Connect it in [`EntryPoint.Living.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/EntryPoint.Living.cs).

From there on the new observation is scored, recalled, reflected on and reacted to like any other. Each one costs at least one request for its importance, so think about how many a day it will produce.

## Where to look

Specs (Japanese): [memory-stream](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/memory-stream/spec.md)
