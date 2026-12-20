using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>内省のどの段に失敗しても、例外を外に出さず、書けた考えを残し、次の機会にやり直すことを確かめる。</summary>
    public sealed class ReflectionFailureTests
    {
        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、記憶を足す部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>問いの頼みが通信の失敗で終わると、内省の記憶は増えず、問いの頼みは 1 回だけで、合計は変わらない。</summary>
        [Test]
        public async Task QuestionsFail_KeepsNothing()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            sandbox.Model.FailQuestions(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            await sandbox.StartReflectorAsync();

            Assert.That(await ReadReflectionTextsAsync(), Is.Empty);
            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Model.InsightCalls, Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(40));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省の問いを作れなかった（LlmException: Temporary）。"));
        }

        /// <summary>問いを埋め込みにできなければ、考えは頼まず、何も残さない。</summary>
        [Test]
        public async Task EmbeddingFails_KeepsNothing()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            await sandbox.StartReflectorAsync();

            Assert.That(await ReadReflectionTextsAsync(), Is.Empty);
            Assert.That(sandbox.Model.InsightCalls, Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(40));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省の問いを、埋め込みにできなかった（LlmException: Temporary）。"));
        }

        /// <summary>
        /// 記憶を選べなければ、考えは頼まず、何も残さない。
        /// 選ぶ候補の、いちばん古い記憶の埋め込みを壊しておく。問いの材料の新しい 100 件には入らない。
        /// </summary>
        [Test]
        public async Task SelectionFails_KeepsNothing()
        {
            var observations = await sandbox.SaveFilledObservationsAsync(101, 1);
            await sandbox.ExecuteAsync($"UPDATE memories SET embedding = x'0000' WHERE seq = {observations[0].Seq}");

            await sandbox.StartReflectorAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Model.InsightCalls, Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(101));
            Assert.That(sandbox.Logs, Has.Some.StartsWith("[Memory] 内省の記憶を選べなかった（"));
        }

        /// <summary>
        /// 3 つの問いのうち、2 つ目の考えの頼みが失敗すると、1 つ目と 3 つ目の考えが残り、その内省を始めたときに数えていた観察は、
        /// 次から数えない。
        /// </summary>
        [Test]
        public async Task OneInsightFails_KeepsOthers()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            sandbox.Model.ReplyQuestions("問い 1", "問い 2", "問い 3");
            sandbox.Model.ReplyInsight("考え 1", 1);
            sandbox.Model.FailInsight(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Model.ReplyInsight("考え 3", 1);

            await sandbox.StartReflectorAsync();

            Assert.That(await ReadReflectionTextsAsync(), Is.EqualTo(new[] { "考え 1", "考え 3" }));
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(0));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省の考えを書けなかった（LlmException: Temporary）。"));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省した（問い 3 個、残した考え 2 件）。"));
        }

        /// <summary>問いを作れずに終えたあと、観察に重要度 2 と埋め込みが付き、AI が答えると、もう一度内省し、内省の記憶が残る。</summary>
        [Test]
        public async Task AfterFailure_NextObservation_ReflectsAgain()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            sandbox.Model.FailQuestions(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            await sandbox.StartReflectorAsync();

            sandbox.Model.ReplyImportance(2);
            sandbox.Keeper.AddObservation(MemorySource.Action, "散歩を始めた", At(16, 13));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(2));
            Assert.That(await ReadReflectionTextsAsync(), Is.Not.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(0));
        }

        /// <summary>
        /// 1 つ目の考えを残したあと、2 つ目の考えを頼んでいる間に閉じて起動し直すと、1 つ目の内省の記憶は残っていて、
        /// 起動のあとに内省は始まらない。
        /// </summary>
        [Test]
        public async Task CloseWhileReflecting_KeepsWhatWasKept()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            sandbox.Model.ReplyQuestions("問い 1", "問い 2");
            sandbox.Model.ReplyInsight("考え 1", 1);
            var gate = sandbox.Model.ReplyInsightLater("考え 2", 1);
            sandbox.StartReflector();
            await MemorySandbox.UntilAsync(() => sandbox.Model.InsightCalls.Count == 2);

            var reopening = sandbox.ReopenAsync();
            gate.TrySetResult();
            await reopening;
            await sandbox.StartReflectorAsync();

            Assert.That(await ReadReflectionTextsAsync(), Is.EqualTo(new[] { "考え 1" }));
            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
        }

        /// <summary>内省の記憶を保存先に書けなくても、例外は外に出ず、ログに失敗の種類だけが出て、合計は変わらない。</summary>
        [Test]
        public async Task SaveFails_LogsKindOnly()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            await sandbox.RefuseMemoryRowsAsync();
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");

            await sandbox.StartReflectorAsync();

            Assert.That(await ReadReflectionTextsAsync(), Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(40));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 内省を保存できなかった（IOException）。"));
        }

        /// <summary>ログには、記憶の文、問い、考え、AI の答え、例外の文が出ない。</summary>
        [Test]
        public async Task Logs_DoNotContainTexts()
        {
            for (var i = 0; i < 4; i++) await sandbox.SaveFilledAsync(MemorySource.Action, $"ひみつの行動 {i}", At(16, 9 + i), 10);
            sandbox.Model.ReplyQuestions("ひみつの問い 1", "ひみつの問い 2", "ひみつの問い 3");
            sandbox.Model.ReplyInsight("ひみつの考え", 1);
            sandbox.Model.ReplyInsightText("{\"insight\": \"  \", \"note\": \"ひみつの答え\"}");
            sandbox.Model.FailInsight(new LlmException(LlmFailureKind.UnusableAnswer, "ひみつの例外"));

            await sandbox.StartReflectorAsync();

            Assert.That(await ReadReflectionTextsAsync(), Is.EqualTo(new[] { "ひみつの考え" }));
            Assert.That(sandbox.Logs, Has.Some.StartsWith("[Memory] 内省の考えを書けなかった"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        async UniTask<string[]> ReadReflectionTextsAsync()
        {
            var memories = await sandbox.ReadMemoriesAsync();
            return memories.Where(memory => memory.Kind == MemoryKind.Reflection).Select(memory => memory.Text).ToArray();
        }
    }
}
