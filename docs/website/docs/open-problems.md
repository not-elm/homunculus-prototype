---
title: Open problems
description: Security, the range of actions, and cost, with the numbers behind them.
---

# Open problems

These are the problems the author ran into. The [README](https://github.com/not-elm/homunculus-prototype#readme) states them in short. This page adds the background and the numbers.

## Security {#security}

**To observe the user, the character has to show an AI what is on the screen.** In the paper, agents react to what they perceive around them. The world around this character is your desktop, which is why the author considers [observing the user](./autonomy/observation.md#observing-the-user) essential.

Getting a rough idea through event hooks of the Windows API stays on the PC. The hard part is the details: where should an AI read the screenshots?

| Where the screenshot is read | Problem |
| --- | --- |
| Cloud AI | Whatever is on the screen leaves the PC: mails, passwords being typed, work under an NDA, other people's messages. Asking for consent once does not make that safe |
| Local AI | Nothing leaves the PC, but a model that can read screens has to be in memory all the time, next to whatever you are working on |

Neither problem has been solved, so observing the user is not in the code yet.

A related point: anything the character reads from the screen or the web ends up in prompts. Text written by strangers could then steer it. At the moment there is little to steer, because the AI can only choose actions, write text and change plans. That changes as soon as it gets tools.

## The range of actions {#limited-actions}

**There is little to do on a desktop.** The paper's town has houses, shops, a café, objects with states, and 24 other agents. An agent that goes to a café meets somebody, and that leads to something. Here there is a character in a window. It has no place to go and nobody to meet, and "eating" is a gesture without food.

Few actions mean few events, few events mean few reactions, and without them there is nothing to grow from.

The current answer is to put the variety into *what it learns and thinks about*. The thinking has [been tried](./autonomy/action.md#thinking), and the thoughts did move on from one to the next. But all of that happens in its head. It is not doing anything.

Letting the AI control the desktop would widen the range a little, but it makes the security problem worse.

## Cost {#cost}

**The more it thinks, the more it costs.** The paper reports that simulating 25 agents for two days cost thousands of dollars in tokens. One character is cheaper, but it is supposed to run every day.

Requests per day for the current code, with the app running all day and nobody talking to it. These are estimates based on the limits in the code and on measured plans, not on a full real day.

| What | Usual day | Busy day |
| --- | --- | --- |
| Goal, plan, splitting entries | 12 | 16 |
| Scoring the importance of actions | 35 | 112 |
| Reflections (7 requests each) | 14 | 35 |
| Deciding whether to react | 12 | 21 |
| Remembering that it was not answered | 8 | 10 |
| Remaking the plan as a reaction, and what follows | 5 | 40 |
| Thinking, and scoring the thoughts | 12–30 | 96 |
| **Total** | **about 100–120** | **about 330** |

Every message you send adds at least two: the reply, and the [check after it](./autonomy/conversation.md#after-a-reply).

Whether the quota of a ChatGPT Plus plan lasts for this is **not known**. Other apps share the same limit, and the app cannot see how much is left.

The table does not include what is listed under [where the docs and the code differ](./status.md#docs-and-code). The intended design needs more:

- **Planning hour by hour.** With 15 waking hours, the requests for the goal and the plan go from 12 to about 25.
- **Updating the plan whenever an action ends early.** Each update adds at least one request.
- **Observing the user.** Each screenshot adds two: one to read it, and one to score the importance.
- **Studying.** Every answer raises a new question, so it is a loop of searching, reading and thinking that fills the whole time set aside for it. One hour of that could easily cost more than the rest of the day.

Things that already keep the number down: only the current entry is broken down, reactions to actions and thoughts are decided at most once an hour, thoughts are at least five minutes apart, and embeddings are computed on the PC.

## Where this leads {#conclusion}

All three problems point the same way. A local model would keep the screen on the PC, and it could think all day for free. But it needs a PC that can hold it in memory next to whatever the user is really doing, and it must stay out of the way.

The author's conclusion is that this idea becomes practical once good models run on ordinary PCs, or even phones, without getting in the way. By then, the operating system may well come with a companion of its own.

If you want to try it with a local model today, [AI connection](./architecture/ai-connection.md#replacing) says what has to be replaced.

## Smaller problems

- **The day waits for the AI.** If splitting an entry takes 8 seconds, the character stands around for 8 seconds. The same goes for updating the plan after an action that ended early.
- **Everything goes through one model.** Scoring a memory from 1 to 10 uses the same large model as a reply.
- **Memories are never forgotten.** All of them are read into memory each time some are picked out. This is fine for months, but there is no plan for years.
