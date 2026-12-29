---
title: Conversation
description: The materials and rules for a reply, and the check after it.
---

# Conversation

The user talks to the character by typing.

## Replies {#what-a-reply-is-made-from}

| Material | Content |
| --- | --- |
| Persona | All [eight items](../architecture/data.md#persona) |
| Now | The date, the day of the week and the time, and when the previous utterance was |
| Today's plan | All entries, with a note that they are plans and may not have happened |
| Memories | 15 each related to the relationship with the user and to what is being talked about, picked out [of all memories](./memory.md#who-asks-what) |
| The conversation so far | The latest 40 utterances |

- One to three spoken sentences, shown piece by piece as they arrive.
- The character says so when it does not know something, and does not present its own thoughts about the user as facts.
- After a long gap, it starts afresh instead of continuing.
- If the memories cannot be picked out, the reply is written without them.
- If the reply fails, what the user wrote stays saved, and a message tells whether waiting will help. Nothing is sent again automatically.

## The check after a reply {#after-a-reply}

After every reply, the AI looks at the last ten utterances and answers three questions. The conversation does not wait for this.

1. Did the user's message start a new conversation?
2. Did this reply end the conversation?
3. Does the rest of today's plan have to change, for example because a time was agreed on or a request was accepted?

The first two decide [where a conversation ends](./observation.md#where-a-conversation-ends). If the third is a yes, the AI also writes the reason with a clock time, and the plan is [updated](./planning.md#updating-the-plan).
