---
title: Modules
description: The modules of the app and their roles, how they are connected, and what happens from launch on.
---

# Modules

## How they are connected {#rules}

1. The language model, the embedding model and the storage are behind interfaces. The code that uses them does not know what is behind.
2. Only the entry point of the app creates and connects everything. A module does not create other modules.
3. Extensions see only the SDK. The built-in actions are built in the same form as an extension, and loaded in the same way.

```mermaid
flowchart LR
    app["<b>Entry point of the app</b><br/>creates and connects everything"]
    ui["<b>On screen</b><br/>menu, conversation,<br/>plan, settings,<br/>sign-in"]
    mind["<b>The character</b><br/>day loop, planning,<br/>observation, memory,<br/>reaction, conversation"]
    body["<b>Actions and body</b><br/>running actions,<br/>body, loading<br/>extensions"]
    outside["<b>Behind the interfaces</b><br/>language model,<br/>embedding model,<br/>database"]
    mods["<b>Extensions</b><br/>actions, screens,<br/>AI tools"]
    sdk["<b>SDK</b><br/>interfaces, and the form of an extension"]

    app --> ui
    app --> mind
    app --> body
    app --> outside
    mind --> sdk
    body --> sdk
    outside --> sdk
    mods --> sdk
```

## The character

| Module | Role |
| --- | --- |
| Day loop | Runs planning, actions and updates by the clock |
| Planning | Makes, breaks down and updates [plans](../autonomy/planning.md) |
| Observation | Gets to know [what the user is doing on the PC](../autonomy/observation.md), and keeps it as a memory |
| Memory | Keeps actions and conversations as [memories](../autonomy/memory.md), picks out memories, thinks during actions, [reflects, and rewrites the goal](../autonomy/reflection.md) |
| Reaction | Decides [whether to speak first, or to change the plan](../autonomy/reaction.md) |
| Conversation | Writes [replies](../autonomy/conversation.md), and does the check after them |

## Actions and body

| Module | Role |
| --- | --- |
| Running actions | Registers [actions](../autonomy/action.md), and runs them one at a time |
| Body | Loads a VRM (1.0 or 0.x), and plays animations |
| Loading extensions | Loads the bundled [extensions](../extending/mods.md) and those of the user |

## On screen

| Screen | What it is for |
| --- | --- |
| Menu | Opens with a right click on the character. Opening the other screens, and quitting the app |
| Conversation | Talking through a bubble and an input field next to the character |
| Plan panel | Seeing today's plan and the log of events, and having the rest of the plan redone |
| ChatGPT panel | Signing in and out, and opening the usage page |
| Settings | Choosing the VRM, and editing the [persona](./data.md#persona) |

## From launch on {#life-cycle}

1. Show the character. This does not wait for the rest.
2. Load the extensions, and register the actions.
3. Wait until the user has signed in with ChatGPT.
4. Start memory and conversation. From here on, the user can talk to the character.
5. Prepare today's plan, and run the day.

- When the user signs out, requests under way are canceled and the day stops. After signing in again, it continues from step 4.
- The user can still talk to the character when the day has stopped because of a failure.
- The character's life goes on while the window is behind others. During that time, at most 30 frames per second are drawn.
