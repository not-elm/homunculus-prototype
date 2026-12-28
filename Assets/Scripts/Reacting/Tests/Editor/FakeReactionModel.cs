using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Newtonsoft.Json.Linq;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>決めておいた反応の判断を、頼まれた順に答える、偽の AI。決めていなければ、何もしないと答える。</summary>
    internal sealed class FakeReactionModel : ILanguageModel
    {
        readonly Queue<Func<CancellationToken, UniTask<LanguageModelAnswer>>> replies =
            new Queue<Func<CancellationToken, UniTask<LanguageModelAnswer>>>();

        readonly List<(LanguageModelRequest Request, JsonAnswerFormat Format, CancellationToken CancellationToken)> calls =
            new List<(LanguageModelRequest, JsonAnswerFormat, CancellationToken)>();

        /// <summary>これまでに受けた頼み。</summary>
        internal IReadOnlyList<(LanguageModelRequest Request, JsonAnswerFormat Format, CancellationToken CancellationToken)>
            Calls => calls;

        /// <summary>これまでに受けた頼みの、判断する観察の行。頼みごとに、入った順に並ぶ。</summary>
        internal IReadOnlyList<string[]> Observations => calls.Select(call => ObservationsOf(call.Request)).ToArray();

        /// <summary>答えの JSON を作る。</summary>
        /// <param name="speech">話しかける文。話しかけないなら null。</param>
        /// <param name="reason">計画を変える理由。変えないなら null。</param>
        internal static string Json(string speech, string reason)
        {
            return new JObject(
                new JProperty("speak", speech != null), new JProperty("speech", speech ?? ""),
                new JProperty("replan", reason != null), new JProperty("reason", reason ?? "")).ToString();
        }

        /// <summary>次の頼みに、話しかける、または計画を変えると答えるようにする。</summary>
        /// <param name="speech">話しかける文。話しかけないなら null。</param>
        /// <param name="reason">計画を変える理由。変えないなら null。</param>
        internal void Reply(string speech = null, string reason = null)
        {
            ReplyText(Json(speech, reason));
        }

        /// <summary>次の頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyText(string text)
        {
            replies.Enqueue(_ => UniTask.FromResult(new LanguageModelAnswer(text, null)));
        }

        /// <summary>次の頼みに、返した合図を終えるまで待ってから、話しかける、または計画を変えると答えるようにする。</summary>
        /// <param name="speech">話しかける文。話しかけないなら null。</param>
        /// <param name="reason">計画を変える理由。変えないなら null。</param>
        /// <returns>終えると、答えが届く合図。</returns>
        internal UniTaskCompletionSource ReplyLater(string speech = null, string reason = null)
        {
            var gate = new UniTaskCompletionSource();
            replies.Enqueue(async cancellationToken =>
            {
                await gate.Task.AttachExternalCancellation(cancellationToken);
                return new LanguageModelAnswer(Json(speech, reason), null);
            });
            return gate;
        }

        /// <summary>次の頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void Fail(Exception error)
        {
            replies.Enqueue(_ => UniTask.FromException<LanguageModelAnswer>(error));
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken)
        {
            calls.Add((request, format, cancellationToken));
            return replies.Count > 0
                ? replies.Dequeue()(cancellationToken)
                : UniTask.FromResult(new LanguageModelAnswer(Json(null, null), null));
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> StreamTextAsync(
            LanguageModelRequest request, Action<string> onText, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        static string[] ObservationsOf(LanguageModelRequest request)
        {
            const string Heading = "# 受け止めること\n";
            var text = request.Messages.Single().Text;
            return text.Substring(text.IndexOf(Heading, StringComparison.Ordinal) + Heading.Length).Split('\n');
        }
    }
}
