---
title: Introduction
description: A prototype of a desktop character that lives on its own with the help of generative AI.
slug: /
---

# homunculus-prototype

homunculus-prototype is a Unity app where a 3D character (a [VRM](https://vrm.dev/en/) model) lives through the day on its own. With the help of a generative AI, the character plans its day, acts on the plan, remembers what it did and what you talked about, thinks those memories over, and now and then changes the plan or speaks to you first.

The design follows the paper [Generative Agents: Interactive Simulacra of Human Behavior](https://arxiv.org/abs/2304.03442). In the paper, 25 agents live together in a sandbox town. This prototype tries the same idea with a single character that lives on one person's PC, in real time.

:::note Development has stopped
The author has stopped working on this project and published it so that anyone who likes the idea can carry it on. Almost all of the code was written by Claude Code, so the code itself may not be much of a reference. The architecture may be, and that is what these docs describe. Some pages describe the intended design, which [differs from the code](./status.md#docs-and-code) in places.
:::

## What it can do now

| | |
| --- | --- |
| **Plan** | Makes a plan of about 5 to 8 entries for the day, breaks the current one down into actions, and follows the clock |
| **Act** | Does the actions that are registered, such as sleeping and eating. Extensions (MODs) can add more |
| **Remember** | Keeps its actions, conversations and thoughts, and searches all of them for the ones that matter when it needs them |
| **Reflect** | Once enough has happened, asks itself questions about its memories and writes down what it realized |
| **Change its goal** | Before it makes the next day's plan, gives itself a new goal if its memories give it a reason |
| **React** | Speaks to you first, or remakes the rest of the day's plan |
| **Talk** | Answers in character, with its plan and memories at hand |

It does not see your screen or what you do on your PC yet. The author considers [observing the user](./autonomy/observation.md#observing-the-user) essential, but it could not be built for [security reasons](./open-problems.md#security).

## Where to go next

| If you want to… | Read |
| --- | --- |
| see it move | [Getting started](./getting-started.md) |
| know how the autonomy works | [How the character lives](./autonomy/overview.md) |
| know how the code is organized | [Modules](./architecture/modules.md) |
| use a local model instead of ChatGPT | [AI connection](./architecture/ai-connection.md) |
| add an action | [Writing an action](./extending/write-an-action.md) |
| build something on this idea | [What is done and what is not](./status.md), [Open problems](./open-problems.md) |

## Language

These docs and the README are in English and Japanese. Everything else in the repository is in Japanese only: the text in the app, the prompts, the comments in the code, and the design notes.
