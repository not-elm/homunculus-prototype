using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Newtonsoft.Json.Linq;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>決めておいた答えを、頼まれた順に返す、偽の AI。</summary>
    internal sealed class FakeLanguageModel : ILanguageModel
    {
        static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(10);

        readonly Queue<UniTask<LanguageModelAnswer>> replies = new Queue<UniTask<LanguageModelAnswer>>();
        readonly List<FakeCall> calls = new List<FakeCall>();

        /// <summary>これまでに受けた頼み。</summary>
        internal IReadOnlyList<FakeCall> Calls => calls;

        /// <summary>次の頼みに、予定の並びを答えるようにする。</summary>
        /// <param name="entries">始まる時刻と、することの文の組。</param>
        internal void Reply(params (string Start, string Activity)[] entries)
        {
            ReplyText(ToJson(entries));
        }

        /// <summary>次の頼みに、行動の並びを答えるようにする。</summary>
        /// <param name="steps">始まる時刻、行動の識別子、することの文の組。</param>
        internal void ReplySteps(params (string Start, string ActionId, string Detail)[] steps)
        {
            ReplyText(ToJson(steps));
        }

        /// <summary>次の頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        /// <param name="usage">使った量。知らせないなら null。</param>
        internal void ReplyText(string text, TokenUsage usage = null)
        {
            replies.Enqueue(UniTask.FromResult(new LanguageModelAnswer(text, usage)));
        }

        /// <summary>次の頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void Fail(Exception error)
        {
            replies.Enqueue(UniTask.FromException<LanguageModelAnswer>(error));
        }

        /// <summary>次の頼みを待たせる。返したものに答えか失敗を入れると、待っている頼みが終わる。</summary>
        internal UniTaskCompletionSource<LanguageModelAnswer> Hold()
        {
            var held = new UniTaskCompletionSource<LanguageModelAnswer>();
            replies.Enqueue(held.Task);
            return held;
        }

        /// <summary>受けた頼みが、指定した数になるまで待つ。</summary>
        /// <param name="count">待つ頼みの数。</param>
        internal UniTask WaitForCallsAsync(int count)
        {
            return UniTask.WaitUntil(() => calls.Count >= count).Timeout(CallTimeout);
        }

        /// <summary>予定の並びを、求められる形の答えにする。</summary>
        /// <param name="entries">始まる時刻と、することの文の組。</param>
        internal static LanguageModelAnswer ToAnswer(params (string Start, string Activity)[] entries)
        {
            return new LanguageModelAnswer(ToJson(entries), null);
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken)
        {
            calls.Add(new FakeCall(request, format, cancellationToken));
            if (replies.Count == 0) throw new InvalidOperationException("答えを決めていない頼みが来ました。");

            return replies.Dequeue().AttachExternalCancellation(cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> StreamTextAsync(
            LanguageModelRequest request, Action<string> onText, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        static string ToJson((string Start, string Activity)[] entries)
        {
            var items = entries.Select(entry => new JObject { ["start_time"] = entry.Start, ["activity"] = entry.Activity });
            return new JObject { ["entries"] = new JArray(items) }.ToString();
        }

        static string ToJson((string Start, string ActionId, string Detail)[] steps)
        {
            var items = steps.Select(step => new JObject
            {
                ["start_time"] = step.Start, ["action_id"] = step.ActionId, ["detail"] = step.Detail
            });
            return new JObject { ["steps"] = new JArray(items) }.ToString();
        }
    }
}
