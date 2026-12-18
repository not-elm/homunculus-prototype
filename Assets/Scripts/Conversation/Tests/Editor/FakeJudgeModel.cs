using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>決めておいた判断を、頼まれた順に、JSON の答えとして返す、偽の AI。</summary>
    internal sealed class FakeJudgeModel : ILanguageModel
    {
        readonly Queue<UniTask<LanguageModelAnswer>> replies = new Queue<UniTask<LanguageModelAnswer>>();
        readonly List<(LanguageModelRequest Request, JsonAnswerFormat Format, CancellationToken CancellationToken)> calls =
            new List<(LanguageModelRequest, JsonAnswerFormat, CancellationToken)>();

        /// <summary>これまでに受けた頼み。</summary>
        internal IReadOnlyList<(LanguageModelRequest Request, JsonAnswerFormat Format, CancellationToken CancellationToken)>
            Calls => calls;

        /// <summary>最初に受けた頼みの、指示と発言をつないだ全文。</summary>
        internal string Material =>
            string.Join("\n", calls[0].Request.Messages.Select(message => message.Text).Prepend(calls[0].Request.Instructions));

        /// <summary>次の頼みに、会話は区切られず、計画のことは渡した判断だと、計画も聞いたときの形で答えるようにする。</summary>
        /// <param name="replan">計画を変える必要が出たか。</param>
        /// <param name="reason">理由の文。引用符と逆斜線を含めない。</param>
        internal void Reply(bool replan, string reason)
        {
            Reply(false, false, replan, reason);
        }

        /// <summary>次の頼みに、渡した判断を、計画も聞いたときの形で答えるようにする。</summary>
        /// <param name="newConversation">新しい会話が始まったか。</param>
        /// <param name="ended">会話が終わったか。</param>
        /// <param name="replan">計画を変える必要が出たか。</param>
        /// <param name="reason">理由の文。引用符と逆斜線を含めない。</param>
        internal void Reply(bool newConversation, bool ended, bool replan, string reason)
        {
            ReplyText(
                $"{{\"new_conversation\": {ToJson(newConversation)}, \"conversation_ended\": {ToJson(ended)}, "
                + $"\"replan\": {ToJson(replan)}, \"reason\": \"{reason}\"}}");
        }

        /// <summary>次の頼みに、渡した区切りを、計画を聞かないときの形で答えるようにする。</summary>
        /// <param name="newConversation">新しい会話が始まったか。</param>
        /// <param name="ended">会話が終わったか。</param>
        internal void ReplyBoundaries(bool newConversation, bool ended)
        {
            ReplyText($"{{\"new_conversation\": {ToJson(newConversation)}, \"conversation_ended\": {ToJson(ended)}}}");
        }

        /// <summary>次の頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyText(string text)
        {
            replies.Enqueue(UniTask.FromResult(new LanguageModelAnswer(text, null)));
        }

        /// <summary>次の頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void Fail(Exception error)
        {
            replies.Enqueue(UniTask.FromException<LanguageModelAnswer>(error));
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken)
        {
            calls.Add((request, format, cancellationToken));
            if (replies.Count == 0) throw new InvalidOperationException("答えを決めていない頼みが来ました。");

            return replies.Dequeue();
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> StreamTextAsync(
            LanguageModelRequest request, Action<string> onText, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        static string ToJson(bool value)
        {
            return value ? "true" : "false";
        }
    }
}
