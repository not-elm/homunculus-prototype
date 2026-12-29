---
title: Conversation
description: What a reply is made from, and what happens after it.
---

# Conversation

You talk to the character by typing. It answers as the person it is, knowing what it plans to do today and remembering what matters.

## What a reply is made from

| Material | Detail |
| --- | --- |
| Persona | All [eight items](../architecture/data.md#persona) |
| Now | The date, day of the week and time, and when the previous utterance was. After a long gap it starts afresh instead of continuing |
| Today's plan | All entries, with a note that they are plans and may not have happened |
| Memories | Up to 30, [picked out](./memory.md#who-asks-what) of all its memories: those related to its relationship with you, and those related to what you are talking about now |
| The conversation so far | The latest 40 utterances |

The reply appears piece by piece as it arrives. The instructions ask for one to three spoken sentences, for honesty about what it does not know, and for not presenting its own thoughts about you as facts.

If picking out memories fails, the reply is written without them. If the reply itself fails, what you wrote stays saved, and a message tells you whether waiting will help. Nothing is sent again automatically.

## After a reply

Once a reply has been shown, one more request looks back at the last ten utterances. It does not hold up the conversation. It answers:

1. **Did your message start a new conversation?**
2. **Did this reply end the conversation?** Both are needed to turn conversations into [memories](./observation.md#where-a-conversation-ends).
3. **Does the rest of today's plan have to change?** For example, you agreed on a time, or it accepted a request. If so, it writes the reason with a clock time, and the plan is [updated](./planning.md#updating-the-plan).

So a promise such as "let's look at the stars at nine" ends up in the plan without any special command. If this check fails, though, it is not repeated, and the promise is missed.

## Where to look

| | |
| --- | --- |
| Replies | [`Conversationalist.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Conversation/Src/Conversationalist.cs), [`ConversationPrompt.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Conversation/Src/ConversationPrompt.cs) |
| The check after a reply | [`ReplyJudge.cs`](https://github.com/not-elm/homunculus-prototype/blob/main/Assets/Scripts/Conversation/Src/ReplyJudge.cs) |
| The panel | [`Hmcs.Talk`](https://github.com/not-elm/homunculus-prototype/tree/main/Assets/Scripts/Talk/Src) |
| Specs (Japanese) | [conversation](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/conversation/spec.md), [conversation-ui](https://github.com/not-elm/homunculus-prototype/blob/main/openspec/specs/conversation-ui/spec.md) |
