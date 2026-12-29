---
title: AI connection
description: What the AI is asked for, how the app signs in with ChatGPT, how embeddings work, and how to replace the model.
---

# AI connection

The app needs two things from AI: a language model, and embeddings. Both are behind interfaces in the SDK.

| Interface | Members | Implementation |
| --- | --- | --- |
| [`ILanguageModel`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/ILanguageModel.cs) | `GenerateJsonAsync`: an answer that follows a JSON Schema<br/>`StreamTextAsync`: text, piece by piece | `Hmcs.Llm.OpenAI`, model `gpt-6.2-sol` |
| [`IEmbeddingModel`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/IEmbeddingModel.cs) | `EmbedAsync`: texts to numbers | `Hmcs.Llm.Ruri`, on the PC |

## What the AI is asked for

There are 13 kinds of request. All except the reply ask for JSON in a fixed shape, so the app can check each answer before using it.

| Request | When | Prompt |
| --- | --- | --- |
| Rewrite the goal | Before the plan of a new day | `GoalRevisionPrompt` |
| Plan the day | Once a day | `DailyPlanPrompt` |
| Split an entry into actions | When an entry's time comes, and again after a restart or a remake | `DecompositionPrompt` |
| Remake the plan | On request, after a promise, or as a reaction | `ReplanPrompt` |
| Think | When an action asks for it, at least 5 minutes apart | `ThinkingPrompt` |
| Score the importance | For every memory | `ImportancePrompt` |
| Ask questions for a reflection | When 40 points have added up | `ReflectionQuestionPrompt` |
| Answer one of them | Up to 3 times per reflection | `ReflectionInsightPrompt` |
| React? | After an action or a thought (at most once an hour), and after reflections | `ReactionPrompt` |
| Reply | For everything you say. Streamed as text | `ConversationPrompt` |
| Check after a reply | After every reply | `ReplyJudgePrompt` |
| Summarize a conversation | When a conversation has ended | `ConversationSummaryPrompt` |
| Summarize the relationship | When a conversation has become a memory | `RelationshipPrompt` |

The prompts are string constants in the module that uses them. They are written in Japanese.

The app checks every answer in code. It drops what it cannot use, such as entries with unreadable times, actions that do not exist, or evidence that was never passed, and goes on with the rest.

The table is for the current code. The [intended design](../status.md#docs-and-code) adds requests for planning hour by hour, for reading screenshots, and for studying. A request ([`LanguageModelRequest`](https://github.com/not-elm/homunculus-prototype/blob/main/Packages/com.notelm.homunculus.sdk/Runtime/Llm/LanguageModelRequest.cs)) can only carry text so far, so reading screenshots means extending it to pictures.

### Size and speed

Measured with `gpt-6.2-sol`, in one to three trials each (eight for thinking):

| Request | Input tokens | Output tokens | Time |
| --- | --- | --- | --- |
| Plan the day | 609–872 | 187–474 | 2.6–6.4 s |
| Split an entry (20 minutes to 5 hours) | 880–891 | 68–553 | 1.5–8.1 s |
| Reply, without memories | 348–547 | 29–93 | 1–3 s until the first words |
| Think, with up to 4 memories | 504–871 | 82–108 | – |

For how many requests a day needs, see [Open problems](../open-problems.md#cost).

## Signing in with ChatGPT

The app uses the quota of the user's ChatGPT plan instead of an API key, following [OpenAI's guide for open-source apps](https://developers.openai.com/siwc/token-sharing-open-source). There is no key or secret in the repository.

- The browser opens OpenAI's page. The result comes back to a port on `127.0.0.1` that only this PC can reach.
- The tokens are kept in one file. On Windows it is encrypted for the OS user with DPAPI. On macOS it is only protected by file permissions.
- Tokens are renewed before they expire. Signing out revokes them and removes them from the file.
- The quota cannot be used for embeddings, which is why those are computed on the PC.
- The limit is shared by all apps that use the plan. The app cannot see how much is left, but **利用状況を見る** ("See usage") in the ChatGPT panel opens the page of ChatGPT that shows it. A limit for each app can be set there.
- If the account has ChatGPT credits, those may be used besides the plan.
- Using the plan from other apps is still a preview at OpenAI, so it may change. The sign-in and the sorting of its failures are kept inside `Hmcs.Llm.OpenAI`.

## Embeddings {#embeddings}

[ruri-v3-30m](https://huggingface.co/cl-nagoya/ruri-v3-30m) (Apache 2.0) runs through Unity's Inference Engine on the CPU. Measured on Windows:

| | |
| --- | --- |
| Size of the model file | 147 MB |
| One sentence | 17 ms, of which about 1 ms on the main thread |
| Additional memory for the app | about 0.3–0.4 GB |
| Difference from the original implementation | None that shows: a cosine similarity of 1.00000 on 20 sentences |

Smaller weights (Float16, Uint8) were tried. They saved disk space but hardly any memory, and used more of the main thread, so the full weights are used.

If you change the model, old memories are embedded again at the next start. The database remembers which model made each embedding, and only embeddings of the same model are compared.

## Using another model {#replacing}

The author's conclusion is that this idea needs a [local model](../open-problems.md#conclusion). The app is prepared for that, but nobody has done it yet. What it takes:

1. **Implement `ILanguageModel`.** `GenerateJsonAsync` must return JSON that follows the given schema, so a runtime that can force the output into a schema helps a lot. Sort failures into the [five kinds](./running.md#when-the-ai-fails), because the retries depend on them.
2. **Use it.** In [`EntryPoint.Living.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/App/Src/EntryPoint.Living.cs), replace `connection.CreateLanguageModel(ModelName)` with yours.
3. **Remove the condition of being signed in.** It is in `LiveWhileSignedInAsync` in the same file, and in the menu items in `EntryPoint.Talk.cs`, `EntryPoint.Plan.cs` and `EntryPoint.Account.cs`. `InviteToSignInAsync` in `EntryPoint.Account.cs` opens the sign-in panel at every start, so that has to go too.

If your server offers a Responses API that is compatible with OpenAI's, most of `Hmcs.Llm.OpenAI` can probably be reused. What has to change is `OpenAIConnection`: its address is a constant, and it asks for a ChatGPT token before every request. An internal constructor already takes both from outside, and the tests use it to talk to a local server. This has not been tried with a real one.

Several requests can be under way at the same time, for example a reply while a reflection runs in the background. If your model can only do one at a time, replies should go first.

:::tip
A mix is also possible: a good model for replies and plans, and a small local one for what happens often and is simple, such as scoring the importance. Each part receives its `ILanguageModel` separately, so only the wiring has to change.
:::
