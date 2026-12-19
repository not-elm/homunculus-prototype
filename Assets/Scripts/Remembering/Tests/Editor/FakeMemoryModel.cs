using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>
    /// 重要度、会話のまとめ、関係のまとめの頼みに、決めておいた答えを、頼まれた順に返す、偽の AI。会話の返事も、決まった文で返す。
    /// 重要度の答えを決めていなければ、重要度 <see cref="DefaultImportance"/> を答える。会話のまとめの答えを決めていない頼みは、失敗にする。
    /// 関係のまとめの答えを決めていなければ、<see cref="DefaultRelationship"/> を答える。
    /// </summary>
    internal sealed class FakeMemoryModel : ILanguageModel
    {
        /// <summary>答えを決めていない重要度の頼みに、答える重要度。</summary>
        internal const int DefaultImportance = 3;

        /// <summary>答えを決めていない関係のまとめの頼みに、答えるまとめ。</summary>
        internal const string DefaultRelationship = "利用者は、よく話しかけてくれる人だ。";

        const string ImportanceFormat = "memory_importance";
        const string SummaryFormat = "conversation_summary";
        const string RelationshipFormat = "relationship_summary";
        const string MemoryHeading = "# 記憶\n";

        readonly Queue<Func<UniTask<LanguageModelAnswer>>> importanceReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> summaryReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> relationshipReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly List<(LanguageModelRequest Request, JsonAnswerFormat Format)> calls = new List<(LanguageModelRequest, JsonAnswerFormat)>();
        readonly List<LanguageModelRequest> chatRequests = new List<LanguageModelRequest>();

        /// <summary>これまでに受けた、重要度の頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> ImportanceCalls => RequestsOf(ImportanceFormat);

        /// <summary>これまでに受けた、まとめの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> SummaryCalls => RequestsOf(SummaryFormat);

        /// <summary>これまでに受けた、関係のまとめの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> RelationshipCalls => RequestsOf(RelationshipFormat);

        /// <summary>これまでに受けた重要度の頼みの、記憶の文。頼まれた順に並ぶ。</summary>
        internal IReadOnlyList<string> ImportanceTexts => ImportanceCalls.Select(MemoryTextOf).ToArray();

        /// <summary>会話の返事を頼まれた回数。</summary>
        internal int ChatCalls => chatRequests.Count;

        /// <summary>これまでに受けた、会話の返事の頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> ChatRequests => chatRequests;

        /// <summary>会話の返事として返す文。</summary>
        internal string ChatReply { get; set; } = "こんにちは。";

        /// <summary>頼みの、指示と発言をつないだ全文を返す。</summary>
        /// <param name="request">全文にする頼み。</param>
        internal static string MaterialOf(LanguageModelRequest request)
        {
            return string.Join("\n", request.Messages.Select(message => message.Text).Prepend(request.Instructions));
        }

        /// <summary>次の重要度の頼みに、渡した重要度を答えるようにする。</summary>
        /// <param name="importance">答える重要度。</param>
        internal void ReplyImportance(int importance)
        {
            ReplyImportanceText($"{{\"importance\": {importance}}}");
        }

        /// <summary>次の重要度の頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyImportanceText(string text)
        {
            importanceReplies.Enqueue(() => AnswerAsync(text));
        }

        /// <summary>次の重要度の頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void FailImportance(Exception error)
        {
            importanceReplies.Enqueue(() => FailAsync(error));
        }

        /// <summary>次のまとめの頼みに、渡した文をまとめとして答えるようにする。</summary>
        /// <param name="summary">まとめの文。引用符と逆斜線を含めない。</param>
        internal void ReplySummary(string summary)
        {
            ReplySummaryText($"{{\"summary\": \"{summary}\"}}");
        }

        /// <summary>次のまとめの頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplySummaryText(string text)
        {
            summaryReplies.Enqueue(() => AnswerAsync(text));
        }

        /// <summary>次のまとめの頼みに、渡した文をまとめとして答えるようにする。答えは、返した合図を終えるまで届かない。</summary>
        /// <param name="summary">まとめの文。引用符と逆斜線を含めない。</param>
        /// <returns>終えると、答えが届く合図。</returns>
        internal UniTaskCompletionSource ReplySummaryLater(string summary)
        {
            var gate = new UniTaskCompletionSource();
            summaryReplies.Enqueue(() => AnswerAfterAsync(gate.Task, $"{{\"summary\": \"{summary}\"}}"));
            return gate;
        }

        /// <summary>次のまとめの頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void FailSummary(Exception error)
        {
            summaryReplies.Enqueue(() => FailAsync(error));
        }

        /// <summary>次の関係のまとめの頼みに、渡した文をまとめとして答えるようにする。</summary>
        /// <param name="summary">まとめの文。引用符と逆斜線を含めない。</param>
        internal void ReplyRelationship(string summary)
        {
            ReplyRelationshipText($"{{\"summary\": \"{summary}\"}}");
        }

        /// <summary>次の関係のまとめの頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyRelationshipText(string text)
        {
            relationshipReplies.Enqueue(() => AnswerAsync(text));
        }

        /// <summary>次の関係のまとめの頼みに、渡した文をまとめとして答えるようにする。答えは、返した合図を終えるまで届かない。</summary>
        /// <param name="summary">まとめの文。引用符と逆斜線を含めない。</param>
        /// <returns>終えると、答えが届く合図。</returns>
        internal UniTaskCompletionSource ReplyRelationshipLater(string summary)
        {
            var gate = new UniTaskCompletionSource();
            relationshipReplies.Enqueue(() => AnswerAfterAsync(gate.Task, $"{{\"summary\": \"{summary}\"}}"));
            return gate;
        }

        /// <summary>次の関係のまとめの頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void FailRelationship(Exception error)
        {
            relationshipReplies.Enqueue(() => FailAsync(error));
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken)
        {
            calls.Add((request, format));
            return format.Name switch
            {
                ImportanceFormat => importanceReplies.Count > 0
                    ? importanceReplies.Dequeue()()
                    : AnswerAsync($"{{\"importance\": {DefaultImportance}}}"),
                SummaryFormat => summaryReplies.Count > 0
                    ? summaryReplies.Dequeue()()
                    : FailAsync(new InvalidOperationException("答えを決めていない、まとめの頼みが来ました。")),
                RelationshipFormat => relationshipReplies.Count > 0
                    ? relationshipReplies.Dequeue()()
                    : AnswerAsync($"{{\"summary\": \"{DefaultRelationship}\"}}"),
                _ => throw new NotSupportedException($"知らない答えの形 {format.Name} です。")
            };
        }

        /// <inheritdoc />
        public async UniTask<LanguageModelAnswer> StreamTextAsync(
            LanguageModelRequest request, Action<string> onText, CancellationToken cancellationToken)
        {
            chatRequests.Add(request);
            await UniTask.Yield();
            onText(ChatReply);
            return new LanguageModelAnswer(ChatReply, null);
        }

        /// <summary>重要度の頼みから、記憶の文を取り出す。</summary>
        /// <param name="request">重要度の頼み。</param>
        static string MemoryTextOf(LanguageModelRequest request)
        {
            var material = request.Messages[0].Text;
            var start = material.IndexOf(MemoryHeading, StringComparison.Ordinal);
            return start < 0 ? null : material.Substring(start + MemoryHeading.Length);
        }

        static async UniTask<LanguageModelAnswer> AnswerAsync(string text)
        {
            await UniTask.Yield();
            return new LanguageModelAnswer(text, new TokenUsage(100, 10));
        }

        /// <summary>合図が終わるのを待ってから、渡した文を答える。</summary>
        /// <param name="gate">答えを待たせる合図。</param>
        /// <param name="text">答えの全文。</param>
        static async UniTask<LanguageModelAnswer> AnswerAfterAsync(UniTask gate, string text)
        {
            await gate;
            return await AnswerAsync(text);
        }

        static async UniTask<LanguageModelAnswer> FailAsync(Exception error)
        {
            await UniTask.Yield();
            throw error;
        }

        IReadOnlyList<LanguageModelRequest> RequestsOf(string formatName)
        {
            return calls.Where(call => call.Format.Name == formatName).Select(call => call.Request).ToArray();
        }
    }
}
