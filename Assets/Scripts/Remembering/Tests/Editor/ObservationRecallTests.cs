using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>反応の判断のために、関係のまとめと判断する観察を問いにして記憶を選ぶことと、失敗しても止まらないことを確かめる。</summary>
    public sealed class ObservationRecallTests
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

        /// <summary>
        /// 関係のまとめがあるときは、埋め込みの頼みは 1 回で、関係のまとめと、観察の文の、2 つの問いが入る。
        /// 返る記憶に、判断する観察そのものは入らず、ほかの記憶が、作った時刻の古い順に並ぶ。
        /// </summary>
        [Test]
        public async Task RecallAsync_WithSummary_AsksTwoQueriesAndDropsObservation()
        {
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と星の話をした。", At(16, 10));
            await sandbox.SaveFilledAsync(MemorySource.Action, "窓を拭く", At(16, 9));
            var observation = await sandbox.SaveFilledAsync(MemorySource.Action, "星座の本を開く", At(16, 14));
            await sandbox.StartRelationshipAsync();
            var before = sandbox.Embedder.Requests.Count;

            var memories = await CreateRecall().RecallAsync(sandbox.Persona, new[] { observation }, CancellationToken.None);

            Assert.That(sandbox.Embedder.Requests.Count - before, Is.EqualTo(1));
            Assert.That(sandbox.Embedder.Requests.Last(), Is.EqualTo(new[] { FakeMemoryModel.DefaultRelationship, "星座の本を開く" }));
            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(new[] { "窓を拭く", "利用者と星の話をした。" }));
        }

        /// <summary>関係のまとめがないときは、問いは 1 つだけで、2 つの観察の文が 1 行ずつ入る。どちらの観察も、返る記憶に入らない。</summary>
        [Test]
        public async Task RecallAsync_WithoutSummary_JoinsObservationsIntoOneQuery()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "窓を拭く", At(16, 9));
            var first = await sandbox.SaveFilledAsync(MemorySource.Action, "星座の本を開く", At(16, 13));
            var second = await sandbox.SaveFilledAsync(MemorySource.Action, "お茶をいれる", At(16, 14));
            await sandbox.StartRelationshipAsync();

            var memories = await CreateRecall().RecallAsync(sandbox.Persona, new[] { first, second }, CancellationToken.None);

            Assert.That(sandbox.Embedder.Requests.Last(), Is.EqualTo(new[] { "星座の本を開く\nお茶をいれる" }));
            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(new[] { "窓を拭く" }));
        }

        /// <summary>埋め込みの頼みが失敗したら、何も選ばずに返り、頼み直さない。ログには種類だけが出る。</summary>
        [Test]
        public async Task RecallAsync_EmbeddingFails_ReturnsEmptyWithoutRetry()
        {
            var observation = await sandbox.SaveFilledAsync(MemorySource.Action, "ひみつの本を開く", At(16, 14));
            await sandbox.StartRelationshipAsync();
            sandbox.Embedder.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            var memories = await CreateRecall().RecallAsync(sandbox.Persona, new[] { observation }, CancellationToken.None);

            Assert.That(memories, Is.Empty);
            Assert.That(sandbox.Embedder.Requests.Count, Is.EqualTo(1));
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 反応の判断のための記憶を選べなかった（LlmException: Temporary）。"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>記憶の保存先を読めなければ、何も選ばずに返る。</summary>
        [Test]
        public async Task RecallAsync_CannotReadMemories_ReturnsEmpty()
        {
            var observation = await sandbox.SaveFilledAsync(MemorySource.Action, "星座の本を開く", At(16, 14));
            await sandbox.StartRelationshipAsync();
            await sandbox.ExecuteAsync("UPDATE memories SET created = '9時ごろ'");

            var memories = await CreateRecall().RecallAsync(sandbox.Persona, new[] { observation }, CancellationToken.None);

            Assert.That(memories, Is.Empty);
            Assert.That(sandbox.Logs, Does.Contain("[Memory] 反応の判断のための記憶を選べなかった（IOException）。"));
        }

        /// <summary>選べたら、数と時間をログに出す。観察の文も、記憶の文も出さない。</summary>
        [Test]
        public async Task RecallAsync_Picked_LogsCountsWithoutText()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "ひみつの記憶", At(16, 9));
            var observation = await sandbox.SaveFilledAsync(MemorySource.Action, "ひみつの観察", At(16, 14));
            await sandbox.StartRelationshipAsync();

            await CreateRecall().RecallAsync(sandbox.Persona, new[] { observation }, CancellationToken.None);

            Assert.That(sandbox.Logs, Has.Some.StartsWith("[Memory] 反応の判断のために記憶を選んだ（問い 1 個、候補 2 件、選んだ 2 件、埋め込み "));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>取り消された合図で頼むと、何も頼まずに、取り消しとして終わる。</summary>
        [Test]
        public async Task RecallAsync_Canceled_EndsAsCanceled()
        {
            var observation = await sandbox.SaveFilledAsync(MemorySource.Action, "星座の本を開く", At(16, 14));
            await sandbox.StartRelationshipAsync();
            using var canceled = new CancellationTokenSource();
            canceled.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () =>
                await CreateRecall().RecallAsync(sandbox.Persona, new[] { observation }, canceled.Token));

            Assert.That(sandbox.Embedder.Requests, Is.Empty);
        }

        /// <summary>観察がないときと、ほかのペルソナのためには、何も頼まず、何も選ばない。</summary>
        [Test]
        public async Task RecallAsync_NothingToAsk_ReturnsEmpty()
        {
            var observation = await sandbox.SaveFilledAsync(MemorySource.Action, "星座の本を開く", At(16, 14));
            await sandbox.StartRelationshipAsync();
            var recall = CreateRecall();

            var withoutObservations = await recall.RecallAsync(sandbox.Persona, Array.Empty<MemoryRecord>(), CancellationToken.None);
            var forOther = await recall.RecallAsync(PersonaSamples.Create(), new[] { observation }, CancellationToken.None);

            Assert.That(withoutObservations, Is.Empty);
            Assert.That(forOther, Is.Empty);
            Assert.That(sandbox.Embedder.Requests, Is.Empty);
        }

        ObservationRecall CreateRecall()
        {
            var retriever = new MemoryRetriever(sandbox.Store, FakeEmbeddingModel.ModelName, () => sandbox.Now);
            return new ObservationRecall(sandbox.Embedder, retriever, sandbox.Relationship);
        }
    }
}
