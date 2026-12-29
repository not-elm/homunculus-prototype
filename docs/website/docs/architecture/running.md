---
title: From launch to a running day
description: What happens at start-up, when you sign in and out, when the AI fails, and while the window is in the background.
---

# From launch to a running day

## Start-up

Two things start at the same time: loading the VRM, and the character's life. The life waits for the body only when it needs it.

```mermaid
flowchart TD
    launch(["Launch"])
    vrm["Load the VRM"]
    body["The character appears,<br/>with its right-click menu"]
    register["Register the app's own actions"]
    restore["Read the saved sign-in"]
    mods["Load the bundled extensions,<br/>then the user's"]
    signed{"Signed in?"}
    open["Open the database"]
    refresh["Recompute embeddings<br/>if the model has changed"]
    parts["Start memory, reflection<br/>and conversation"]
    day["Run the day"]

    launch --> vrm --> body --> day
    launch --> register --> restore --> mods --> signed
    signed -- "wait until yes" --> open --> refresh --> parts --> day
```

You can talk to the character as soon as memory and conversation are ready, even if the day itself has stopped.

## Signing in and out

The character lives only while you are signed in. Signing out cancels the requests under way, stops the day, and closes the database. Signing in again starts from opening the database, without a restart, and today's plan continues where it was.

## When the AI fails

Failures are sorted by what the caller should do about them, not by status codes. The whole app relies on these five kinds ([`LlmFailureKind`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/LlmFailureKind.cs)).

| Kind | Meaning | What the day does |
| --- | --- | --- |
| `Temporary` | Waiting will fix it: congestion, network trouble, 120 seconds of silence | Asks again after 30 seconds, doubling up to 10 minutes |
| `UsageLimitReached` | The plan's limit has been reached | Asks again after the time OpenAI names, or after 30 minutes if it names none |
| `UnusableAnswer` | Refused, cut off, or not in the requested shape | Asks again, like `Temporary` |
| `NeedsUserAction` | Not signed in, or an account or model that cannot be used | Stops |
| `InvalidRequest` | The request itself is wrong. Repeating it will not help | Stops |

A day that has stopped does not start again by itself. Sign out and in again, or restart the app.

Only the day asks again by itself. Everything else gives up quietly and waits for the next occasion:

- A reply that failed shows a message. You decide whether to send it again.
- Memories without a score are filled in when the next memory arrives, or at the next start.
- Reflections, the relationship summary and the goal are tried again the next time their turn comes.

A failure in one of these never stops the day or the conversation.

## Watching it run

The character lives by the PC's clock, and there is no fast-forward. The console tells you what has run. In the built app, that is `Player.log`.

| A line that starts with | What has happened |
| --- | --- |
| `[App] 計画を用意した` | There is a plan for the day |
| `[App] 予定を分けた` | The current entry was split into actions |
| `[App] 行動を始めた` | An action started |
| `[Memory] 考えた` | It thought about something during an action |
| `[Reacting] 反応を判断した` | The AI decided whether to react. The line says what it decided |
| `[Memory] 内省した` | It reflected |
| `[Memory] 目標を書き換えた`, `[Memory] 目標はそのままにした` | It changed its goal, or kept it |

The parts read the time from a function that `EntryPoint` passes to them, `() => DateTime.Now`. That is the place for a faster clock. Only `PlanPanel` and `TalkView` have a `Clock` of their own. In an early test, nine hours went by in nine minutes this way.

## In the background

The character's life goes on while the window is behind others. It is meant to go on when the window is minimized, too, but that has not been checked. While the window is not in front, the app draws at most 30 frames per second. Measured on Windows with a GeForce RTX 5070 Ti at 960×720:

| | Frames per second | CPU (one core = 100%) | GPU |
| --- | --- | --- | --- |
| Limited to 30 | 30 | 24% | 3% |
| Not limited | about 1,000 | 477% | 21% |

There is no limit yet while the window is in front.

## Where to look

| | |
| --- | --- |
| Wiring | [`EntryPoint*.cs`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Scripts/App/Src): one file for each concern |
| Which VRM is loaded | [`CharacterFile.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/CharacterFile.cs) |
| Living only while signed in | [`SignedInPeriods.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/SignedInPeriods.cs) |
| Waiting before asking again | [`RetryPace.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Living/Src/RetryPace.cs) |
| Specs (Japanese) | [day-loop](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/day-loop/spec.md), [chatgpt-sign-in](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/chatgpt-sign-in/spec.md) |
