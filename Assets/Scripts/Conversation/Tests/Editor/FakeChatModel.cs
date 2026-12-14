using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>決めておいた返事を、頼まれた順に、部分に分けて届ける、偽の AI。</summary>
    internal sealed class FakeChatModel : ILanguageModel
    {
        static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(10);

        readonly Queue<Func<Action<string>, CancellationToken, UniTask<LanguageModelAnswer>>> replies =
            new Queue<Func<Action<string>, CancellationToken, UniTask<LanguageModelAnswer>>>();

        readonly List<FakeChatCall> calls = new List<FakeChatCall>();

        /// <summary>これまでに受けた頼み。</summary>
        internal IReadOnlyList<FakeChatCall> Calls => calls;

        /// <summary>次の頼みに、渡した部分を順に届けて、つないだものを全文として答えるようにする。</summary>
        /// <param name="pieces">届ける部分。</param>
        internal void Reply(params string[] pieces)
        {
            ReplyWithUsage(null, pieces);
        }

        /// <summary>次の頼みに、渡した部分を順に届けて、使った量と一緒に答えるようにする。</summary>
        /// <param name="usage">使った量。知らせないなら null。</param>
        /// <param name="pieces">届ける部分。</param>
        internal void ReplyWithUsage(TokenUsage usage, params string[] pieces)
        {
            replies.Enqueue((onText, _) => UniTask.FromResult(Deliver(onText, pieces, usage)));
        }

        /// <summary>次の頼みに、渡した部分を順に届けたあとで、失敗するようにする。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        /// <param name="pieces">失敗の前に届ける部分。</param>
        internal void FailAfter(Exception error, params string[] pieces)
        {
            replies.Enqueue((onText, _) =>
            {
                Deliver(onText, pieces, null);
                return UniTask.FromException<LanguageModelAnswer>(error);
            });
        }

        /// <summary>次の頼みを待たせる。返したもので、部分を届け、返事を終わらせる。</summary>
        internal HeldReply Hold()
        {
            var held = new HeldReply();
            replies.Enqueue(held.StartAsync);
            return held;
        }

        /// <summary>受けた頼みが、指定した数になるまで待つ。</summary>
        /// <param name="count">待つ頼みの数。</param>
        internal UniTask WaitForCallsAsync(int count)
        {
            return UniTask.WaitUntil(() => calls.Count >= count).Timeout(CallTimeout);
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken)
        {
            throw new NotSupportedException();
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> StreamTextAsync(
            LanguageModelRequest request, Action<string> onText, CancellationToken cancellationToken)
        {
            calls.Add(new FakeChatCall(request, cancellationToken));
            if (replies.Count == 0) throw new InvalidOperationException("返事を決めていない頼みが来ました。");

            return replies.Dequeue()(onText, cancellationToken);
        }

        static LanguageModelAnswer Deliver(Action<string> onText, string[] pieces, TokenUsage usage)
        {
            foreach (var piece in pieces) onText(piece);

            return new LanguageModelAnswer(string.Concat(pieces), usage);
        }
    }
}
