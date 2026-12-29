---
title: Modules
description: How the code is divided, what each assembly does, and which way the dependencies point.
---

# Modules

The app is divided into small assemblies. Three rules hold it together:

1. **The app only knows contracts.** The language model, the embeddings, and the stores are interfaces. OpenAI, the local embedding model and SQLite are behind them.
2. **Modules do not wire themselves up.** Planning does not know who runs the day, and memory does not know who reflects on it. `Hmcs.App` creates everything and connects it.
3. **Extensions see only the SDK.** What an extension may use lives in its own package, and the built-in extension is built and loaded in exactly the same way as anyone else's.

```mermaid
flowchart TB
    app["<b>Hmcs.App</b><br/>creates and connects everything"]

    subgraph ui["On screen"]
        direction LR
        menu["Menu"]
        talk["Talk"]
        planview["PlanView"]
        account["Account"]
    end

    subgraph mind["The character"]
        direction LR
        living["Living"]
        planning["Planning"]
        remembering["Remembering"]
        reacting["Reacting"]
        conversation["Conversation"]
    end

    subgraph body["Actions and body"]
        direction LR
        host["Actions.Host"]
        characters["Characters"]
        modshost["Mods.Host"]
    end

    subgraph sdk["SDK package: contracts only"]
        direction TB
        actions["Actions"]
        llm["Llm"]
        memory["Memory"]
        mods["Mods"]
    end

    subgraph outside["Behind the contracts"]
        direction LR
        openai["Llm.OpenAI"]
        ruri["Llm.Ruri"]
        sqlite["Memory.Sqlite"]
    end

    app --> ui
    app --> mind
    app --> body
    app --> outside
    mind --> sdk
    body --> sdk
    outside --> sdk
```

The diagram leaves out some lines. The tables below list the dependencies in full, without the `Hmcs.` prefix.

## SDK package

`Packages/com.notelm.homunculus.sdk`

| Assembly | What it holds | Depends on |
| --- | --- | --- |
| `Actions` | `ActionDefinition`, `IActionContext`, `ICharacterBody` | – |
| `Llm` | `ILanguageModel`, `IEmbeddingModel`, requests, answers, kinds of failure | – |
| `Memory` | Persona, plan, utterance, log record, and the interfaces of their stores | – |
| `Mods` | The manifest of an extension, and the name of the folder for user extensions | – |
| `Mods.Editor` | Building extensions in the Unity editor | Actions, Mods |

## The character

`Assets/Scripts`

| Assembly | What it does | Depends on |
| --- | --- | --- |
| `Living` | Runs the day: plan → split → act → next entry. Records the log, and turns actions into observations | Memory, Llm, Actions, Actions.Host, Planning, Remembering |
| `Planning` | Makes and remakes plans, and splits an entry into actions | Actions, Memory, Llm, Prompting |
| `Remembering` | Keeps memories, picks them out, summarizes conversations, thinks, reflects, rewrites the goal | Memory, Llm, Prompting |
| `Reacting` | Decides whether to speak first or to change the plan | Memory, Llm, Prompting, Remembering |
| `Conversation` | Writes replies, and checks what follows from them | Memory, Llm, Prompting, Remembering |
| `Prompting` | Turns personas, plans and times into text for prompts | Memory |

## Actions and body

| Assembly | What it does | Depends on |
| --- | --- | --- |
| `Actions.Host` | The registry of actions, and the runner that runs them one at a time | Actions |
| `Actions.BuiltIn` | What is behind the app's own actions, such as `sleep` | Actions |
| `Characters` | Moves the loaded VRM, and gives it colliders for clicks | Actions |
| `Mods.Host` | Loads extensions: the DLLs first, then the assets | Actions, Mods |
| `Mods.BuiltIn` | The built-in extension with `eat` and others, in `Assets/Mods` | Actions |

## On screen

| Assembly | What it does | Depends on |
| --- | --- | --- |
| `Menu` | The right-click menu | Overlay |
| `Talk` | The bubble and the input field | Overlay |
| `PlanView` | The plan panel and its log | Memory, Overlay |
| `Account` | The ChatGPT panel | Llm.OpenAI, Overlay |
| `Overlay` | Finds the place next to the character's head and trunk | – |

The UI is built with UI Toolkit. How it should look is written in [`DESIGN.md`](https://github.com/not-elm/homunculus-prototype/blob/main/DESIGN.md) (Japanese).

## Behind the contracts

| Assembly | What it does | Depends on |
| --- | --- | --- |
| `Llm.OpenAI` | Signs in with ChatGPT, and talks to the Responses API | Llm |
| `Llm.Ruri` | Computes embeddings on the PC | Llm |
| `Memory.Sqlite` | Stores everything in one SQLite file | Memory, Remembering |

## Conventions

- **Threads:** public members are called on Unity's main thread, and continue there. HTTP, SQL and the embedding model run elsewhere.
- **Async:** everything that takes time returns a `UniTask`, takes a `CancellationToken` as its last parameter, and ends with `OperationCanceledException` when canceled.
- **Logs:** the console never gets texts written by you or the AI, tokens, or mail addresses. It gets kinds, counts, IDs and folder paths. The log you see in the app is a separate thing, stored in the database.

If you want to read the code, start with [`EntryPoint.Living.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/EntryPoint.Living.cs), where everything is connected, and [`DayLoop.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/DayLoop.cs), which runs the day.
