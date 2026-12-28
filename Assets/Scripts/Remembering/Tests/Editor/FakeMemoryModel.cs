using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Newtonsoft.Json.Linq;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>
    /// 重要度、会話のまとめ、関係のまとめ、内省の問い、内省の考え、目標の書き換え、行動の間の考えの頼みに、決めておいた答えを、
    /// 頼まれた順に返す、偽の AI。
    /// 会話の返事も、決まった文で返す。
    /// 重要度の答えを決めていなければ、重要度 <see cref="DefaultImportance"/> を答える。会話のまとめの答えを決めていない頼みは、失敗にする。
    /// 関係のまとめの答えを決めていなければ、<see cref="DefaultRelationship"/> を答える。
    /// 内省の問いの答えを決めていなければ、<see cref="DefaultQuestions"/> を答える。
    /// 内省の考えの答えを決めていなければ、<see cref="DefaultInsightOf"/> の考えと、根拠の番号 1 を答える。
    /// 目標の書き換えの答えを決めていなければ、そのままにすると答える。目標の書き換えの頼みだけは、取り消されたら、答えを待たずに終わる。
    /// 行動の間の考えの答えを決めていなければ、<see cref="DefaultThought"/> を答える。
    /// </summary>
    internal sealed class FakeMemoryModel : ILanguageModel
    {
        /// <summary>答えを決めていない重要度の頼みに、答える重要度。</summary>
        internal const int DefaultImportance = 3;

        /// <summary>答えを決めていない関係のまとめの頼みに、答えるまとめ。</summary>
        internal const string DefaultRelationship = "利用者は、よく話しかけてくれる人だ。";

        /// <summary>答えを決めていない、行動の間の考えの頼みに、答える考え。</summary>
        internal const string DefaultThought = "環が氷だと知って、少し身近に感じた";

        const string ImportanceFormat = "memory_importance";
        const string SummaryFormat = "conversation_summary";
        const string RelationshipFormat = "relationship_summary";
        const string QuestionsFormat = "reflection_questions";
        const string InsightFormat = "reflection_insight";
        const string GoalFormat = "goal_revision";
        const string ThoughtFormat = "thought";
        const string KeepGoalJson = "{\"change\": false, \"goal\": \"\", \"evidence\": []}";
        const string MemoryHeading = "# 記憶\n";
        const string QuestionHeading = "# 問い\n";

        /// <summary>答えを決めていない内省の問いの頼みに、答える問い。</summary>
        internal static readonly string[] DefaultQuestions = { "利用者は何が好きか。", "最近は何をしていたか。", "何を大事にしているか。" };

        readonly Queue<Func<UniTask<LanguageModelAnswer>>> importanceReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> summaryReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> relationshipReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> questionReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> insightReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> goalReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly Queue<Func<UniTask<LanguageModelAnswer>>> thoughtReplies = new Queue<Func<UniTask<LanguageModelAnswer>>>();
        readonly List<(LanguageModelRequest Request, JsonAnswerFormat Format)> calls = new List<(LanguageModelRequest, JsonAnswerFormat)>();
        readonly List<LanguageModelRequest> chatRequests = new List<LanguageModelRequest>();

        /// <summary>これまでに受けた、重要度の頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> ImportanceCalls => RequestsOf(ImportanceFormat);

        /// <summary>これまでに受けた、まとめの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> SummaryCalls => RequestsOf(SummaryFormat);

        /// <summary>これまでに受けた、関係のまとめの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> RelationshipCalls => RequestsOf(RelationshipFormat);

        /// <summary>これまでに受けた、内省の問いの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> QuestionCalls => RequestsOf(QuestionsFormat);

        /// <summary>これまでに受けた、内省の考えの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> InsightCalls => RequestsOf(InsightFormat);

        /// <summary>これまでに受けた、目標の書き換えの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> GoalCalls => RequestsOf(GoalFormat);

        /// <summary>これまでに受けた、行動の間の考えの頼み。</summary>
        internal IReadOnlyList<LanguageModelRequest> ThoughtCalls => RequestsOf(ThoughtFormat);

        /// <summary>最後に受けた、答えの形を決めた頼みの、取り消しの合図。</summary>
        internal CancellationToken LastCancellationToken { get; private set; }

        /// <summary>これまでに受けた内省の考えの頼みの、問い。頼まれた順に並ぶ。</summary>
        internal IReadOnlyList<string> InsightQuestions => InsightCalls.Select(QuestionOf).ToArray();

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

        /// <summary>答えを決めていない内省の考えの頼みに、答える考えの文を返す。</summary>
        /// <param name="question">考えの頼みの問い。</param>
        internal static string DefaultInsightOf(string question)
        {
            return $"{question}の答えを考えた。";
        }

        /// <summary>内省の考えの頼みの、番号の付いた記憶の行を、頼みに入った順に返す。</summary>
        /// <param name="request">内省の考えの頼み。</param>
        internal static string[] NumberedLinesOf(LanguageModelRequest request)
        {
            return MemoryTextOf(request).Split('\n');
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

        /// <summary>次の内省の問いの頼みに、渡した問いを答えるようにする。</summary>
        /// <param name="questions">答える問い。</param>
        internal void ReplyQuestions(params string[] questions)
        {
            ReplyQuestionsText(QuestionsJson(questions));
        }

        /// <summary>次の内省の問いの頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyQuestionsText(string text)
        {
            questionReplies.Enqueue(() => AnswerAsync(text));
        }

        /// <summary>次の内省の問いの頼みに、渡した問いを答えるようにする。答えは、返した合図を終えるまで届かない。</summary>
        /// <param name="questions">答える問い。</param>
        /// <returns>終えると、答えが届く合図。</returns>
        internal UniTaskCompletionSource ReplyQuestionsLater(params string[] questions)
        {
            var gate = new UniTaskCompletionSource();
            questionReplies.Enqueue(() => AnswerAfterAsync(gate.Task, QuestionsJson(questions)));
            return gate;
        }

        /// <summary>次の内省の問いの頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void FailQuestions(Exception error)
        {
            questionReplies.Enqueue(() => FailAsync(error));
        }

        /// <summary>次の内省の考えの頼みに、渡した考えと根拠の番号を答えるようにする。</summary>
        /// <param name="insight">考えの文。</param>
        /// <param name="evidence">根拠の記憶の番号。</param>
        internal void ReplyInsight(string insight, params int[] evidence)
        {
            ReplyInsightText(InsightJson(insight, evidence));
        }

        /// <summary>次の内省の考えの頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyInsightText(string text)
        {
            insightReplies.Enqueue(() => AnswerAsync(text));
        }

        /// <summary>次の内省の考えの頼みに、渡した考えと根拠の番号を答えるようにする。答えは、返した合図を終えるまで届かない。</summary>
        /// <param name="insight">考えの文。</param>
        /// <param name="evidence">根拠の記憶の番号。</param>
        /// <returns>終えると、答えが届く合図。</returns>
        internal UniTaskCompletionSource ReplyInsightLater(string insight, params int[] evidence)
        {
            var gate = new UniTaskCompletionSource();
            insightReplies.Enqueue(() => AnswerAfterAsync(gate.Task, InsightJson(insight, evidence)));
            return gate;
        }

        /// <summary>次の内省の考えの頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void FailInsight(Exception error)
        {
            insightReplies.Enqueue(() => FailAsync(error));
        }

        /// <summary>次の目標の書き換えの頼みに、渡した目標と根拠の番号で書き換えると答えるようにする。</summary>
        /// <param name="goal">新しい目標。引用符と逆斜線を含めない。</param>
        /// <param name="evidence">根拠の記憶の番号。</param>
        internal void ReplyGoal(string goal, params int[] evidence)
        {
            ReplyGoalText(GoalJson(goal, evidence));
        }

        /// <summary>次の目標の書き換えの頼みに、そのままにすると答えるようにする。</summary>
        internal void ReplyKeepGoal()
        {
            ReplyGoalText(KeepGoalJson);
        }

        /// <summary>次の目標の書き換えの頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyGoalText(string text)
        {
            goalReplies.Enqueue(() => AnswerAsync(text));
        }

        /// <summary>次の目標の書き換えの頼みに、渡した目標と根拠の番号で書き換えると答えるようにする。答えは、返した合図を終えるまで届かない。</summary>
        /// <param name="goal">新しい目標。引用符と逆斜線を含めない。</param>
        /// <param name="evidence">根拠の記憶の番号。</param>
        /// <returns>終えると、答えが届く合図。</returns>
        internal UniTaskCompletionSource ReplyGoalLater(string goal, params int[] evidence)
        {
            var gate = new UniTaskCompletionSource();
            goalReplies.Enqueue(() => AnswerAfterAsync(gate.Task, GoalJson(goal, evidence)));
            return gate;
        }

        /// <summary>次の目標の書き換えの頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void FailGoal(Exception error)
        {
            goalReplies.Enqueue(() => FailAsync(error));
        }

        /// <summary>次の行動の間の考えの頼みに、渡した文を考えとして答えるようにする。</summary>
        /// <param name="thought">考えの文。</param>
        internal void ReplyThought(string thought)
        {
            ReplyThoughtText(ThoughtJson(thought));
        }

        /// <summary>次の行動の間の考えの頼みに、渡した文をそのまま答えるようにする。</summary>
        /// <param name="text">答えの全文。</param>
        internal void ReplyThoughtText(string text)
        {
            thoughtReplies.Enqueue(() => AnswerAsync(text));
        }

        /// <summary>次の行動の間の考えの頼みに、渡した文を考えとして答えるようにする。答えは、返した合図を終えるまで届かない。</summary>
        /// <param name="thought">考えの文。</param>
        /// <returns>終えると、答えが届く合図。</returns>
        internal UniTaskCompletionSource ReplyThoughtLater(string thought)
        {
            var gate = new UniTaskCompletionSource();
            thoughtReplies.Enqueue(() => AnswerAfterAsync(gate.Task, ThoughtJson(thought)));
            return gate;
        }

        /// <summary>次の行動の間の考えの頼みを、失敗させる。</summary>
        /// <param name="error">失敗として投げる例外。</param>
        internal void FailThought(Exception error)
        {
            thoughtReplies.Enqueue(() => FailAsync(error));
        }

        /// <inheritdoc />
        public UniTask<LanguageModelAnswer> GenerateJsonAsync(
            LanguageModelRequest request, JsonAnswerFormat format, CancellationToken cancellationToken)
        {
            calls.Add((request, format));
            LastCancellationToken = cancellationToken;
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
                QuestionsFormat => questionReplies.Count > 0
                    ? questionReplies.Dequeue()()
                    : AnswerAsync(QuestionsJson(DefaultQuestions)),
                InsightFormat => insightReplies.Count > 0
                    ? insightReplies.Dequeue()()
                    : AnswerAsync(InsightJson(DefaultInsightOf(QuestionOf(request)), new[] { 1 })),
                GoalFormat => (goalReplies.Count > 0 ? goalReplies.Dequeue()() : AnswerAsync(KeepGoalJson))
                    .AttachExternalCancellation(cancellationToken),
                ThoughtFormat => thoughtReplies.Count > 0
                    ? thoughtReplies.Dequeue()()
                    : AnswerAsync(ThoughtJson(DefaultThought)),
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

        /// <summary>内省の考えの頼みから、問いを取り出す。</summary>
        /// <param name="request">内省の考えの頼み。</param>
        static string QuestionOf(LanguageModelRequest request)
        {
            var material = request.Messages[0].Text;
            var start = material.IndexOf(QuestionHeading, StringComparison.Ordinal) + QuestionHeading.Length;
            var end = material.IndexOf("\n\n" + MemoryHeading, start, StringComparison.Ordinal);
            return material.Substring(start, end - start);
        }

        static string QuestionsJson(IEnumerable<string> questions)
        {
            return new JObject(new JProperty("questions", new JArray(questions))).ToString();
        }

        static string InsightJson(string insight, IEnumerable<int> evidence)
        {
            return new JObject(new JProperty("insight", insight), new JProperty("evidence", new JArray(evidence))).ToString();
        }

        static string GoalJson(string goal, IEnumerable<int> evidence)
        {
            return new JObject(
                new JProperty("change", true), new JProperty("goal", goal), new JProperty("evidence", new JArray(evidence))).ToString();
        }

        static string ThoughtJson(string thought)
        {
            return new JObject(new JProperty("thought", thought)).ToString();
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
