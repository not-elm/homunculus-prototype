---
title: Overview
description: The specification of a desktop character that lives its own day with the help of generative AI.
slug: /
---

# homunculus-prototype specification

This is the specification of a desktop character that lives its own day with the help of generative AI. The character is a 3D model ([VRM](https://vrm.dev/en/)) and lives in real time. Its autonomy is based on the paper [Generative Agents: Interactive Simulacra of Human Behavior](https://arxiv.org/abs/2304.03442).

## Autonomy

The character makes a plan from its goal and its memories, acts on the plan, and remembers what happens. It thinks about what it remembers, and that changes its next goal and its next plan.

```mermaid
flowchart TD
    persona["<b>Persona</b><br/>traits, lifestyle,<br/>current goal"]
    plan["<b>Plan</b><br/>day → hours → actions"]
    action["<b>Action</b><br/>one at a time, by the clock"]
    talk["<b>Conversation</b><br/>with the user"]
    watch["<b>Observation</b><br/>what the user does on the PC"]
    memory[("<b>Memory stream</b><br/>observations, actions,<br/>conversations, thoughts,<br/>reflections")]
    reflection["<b>Reflection</b>"]
    reaction["<b>Reaction</b>"]
    goal["<b>Goal revision</b><br/>before each new day"]

    persona --> plan --> action
    action -- "ended early" --> plan
    memory -- "memories<br/>about the goal" --> plan
    action -- "what it did,<br/>what it thought" --> memory
    watch -- "what it saw" --> memory
    talk -- "what was<br/>said" --> memory
    memory -- "what it<br/>recalls" --> talk
    memory --> reflection -- "what it<br/>realized" --> memory
    memory --> reaction
    reaction -- "update<br/>the plan" --> plan
    reaction -- "speak first" --> talk
    talk -- "a promise or a request" --> plan
    memory --> goal --> persona
```

| Element | Role |
| --- | --- |
| [Planning](./autonomy/planning.md) | Plans the day roughly, then breaks it down into hours and actions |
| [Action](./autonomy/action.md) | Runs the registered actions one at a time |
| [Observation](./autonomy/observation.md) | Gets to know what the user is doing on the PC, and keeps it as a memory |
| [Memory](./autonomy/memory.md) | Scores all memories, and picks out the related ones |
| [Reflection and goals](./autonomy/reflection.md) | Keeps what the character realizes from its memories, and rewrites its goal |
| [Reaction](./autonomy/reaction.md) | Decides whether to speak first, or to change the plan |
| [Conversation](./autonomy/conversation.md) | Replies as the character |

## Principles

- The character lives by its own interests. Helping the user is not the center of its goals, or of what it brings up itself.
- Its interests show in what it learns and thinks about, not in what it does. [Extensions](./extending/mods.md) widen what it can do.
- The app sets the limits, such as how often the character may speak. The AI decides only whether it wants to.
- The app checks the AI's answers before using them. It drops the unusable parts and goes on with the rest.
- What was said and done is saved first, so that nothing is lost when the AI fails.
