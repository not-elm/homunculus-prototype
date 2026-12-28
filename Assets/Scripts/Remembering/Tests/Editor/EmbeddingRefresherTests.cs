using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>違うモデルで作った埋め込みを、今のモデルの埋め込みに付け直すことを確かめる。</summary>
    public sealed class EmbeddingRefresherTests
    {
        const string OldModel = "old-embedding";

        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと偽の AI を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
        }

        /// <summary>データベースを閉じて、フォルダーを消す。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>違うモデルの埋め込みが、すべて今のモデルのものに替わり、ほかの項目は変わらない。AI には頼まない。</summary>
        [Test]
        public async Task RefreshAsync_OldEmbeddings_ReplacesOnlyEmbeddings()
        {
            await SaveOldAsync(MemorySource.Action, "1 件目", At(16, 9), 3);
            await SaveOldAsync(MemorySource.Conversation, "2 件目", At(16, 10), 7);
            await SaveOldAsync(MemorySource.Action, "3 件目", At(16, 11), 5);
            var before = await sandbox.ReadMemoriesAsync();

            await RefreshAsync();

            var after = await sandbox.ReadMemoriesAsync();
            Assert.That(after.Select(memory => memory.Embedding.ModelName), Is.All.EqualTo(FakeEmbeddingModel.ModelName));
            Assert.That(
                after.Select(memory => memory.Embedding.Vector), Is.EqualTo(after.Select(memory => FakeEmbeddingModel.VectorOf(memory.Text))));
            Assert.That(after.Select(DescribeWithoutEmbedding), Is.EqualTo(before.Select(DescribeWithoutEmbedding)));
            Assert.That(sandbox.Embedder.Texts, Is.EqualTo(new[] { "1 件目", "2 件目", "3 件目" }));
            Assert.That(sandbox.Model.ImportanceTexts, Is.Empty);
        }

        /// <summary>今のモデルの埋め込みと、埋め込みのない記憶には、触らない。何もしなければ、ログも出さない。</summary>
        [Test]
        public async Task RefreshAsync_NothingOutdated_DoesNothing()
        {
            await sandbox.SaveFilledAsync(MemorySource.Action, "今のモデル", At(16, 9));
            await sandbox.SaveObservationAsync("埋め込みがまだない", At(16, 10));

            await RefreshAsync();

            Assert.That(sandbox.Embedder.Texts, Is.Empty);
            Assert.That((await sandbox.ReadMemoriesAsync()).Last().Embedding, Is.Null);
            Assert.That(sandbox.Logs, Is.Empty);
        }

        /// <summary>2 件目で失敗したら、1 件目だけが替わり、残りは前の埋め込みのままで残る。次に頼むと、残りだけを付け直す。</summary>
        [Test]
        public async Task RefreshAsync_FailsOnSecond_LeavesRestUntilNextTime()
        {
            await SaveOldAsync(MemorySource.Action, "1 件目", At(16, 9), 3);
            await SaveOldAsync(MemorySource.Action, "2 件目", At(16, 10), 3);
            await SaveOldAsync(MemorySource.Action, "3 件目", At(16, 11), 3);
            var failing = new FailingEmbeddingModel(sandbox.Embedder, "2 件目");

            await RefreshAsync(failing);
            var afterFailure = await ReadModelNamesAsync();
            await RefreshAsync();

            Assert.That(afterFailure, Is.EqualTo(new[] { FakeEmbeddingModel.ModelName, OldModel, OldModel }));
            Assert.That(await ReadModelNamesAsync(), Is.All.EqualTo(FakeEmbeddingModel.ModelName));
            Assert.That(sandbox.Embedder.Texts, Is.EqualTo(new[] { "1 件目", "2 件目", "3 件目" }));
            Assert.That(sandbox.Logs, Has.Some.Contains(nameof(LlmFailureKind.NeedsUserAction)));
            Assert.That(sandbox.Logs, Has.None.Contains("件目"));
        }

        /// <summary>AI に頼めなくても、埋め込みは付け直される。</summary>
        [Test]
        public async Task RefreshAsync_AiUnavailable_StillReplaces()
        {
            await SaveOldAsync(MemorySource.Action, "星座の本を開く", At(16, 9), null);
            sandbox.Model.FailImportance(new LlmException(LlmFailureKind.Temporary, "つながりません。"));

            await RefreshAsync();
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            var memory = (await sandbox.ReadMemoriesAsync()).Single();
            Assert.That(memory.Embedding.ModelName, Is.EqualTo(FakeEmbeddingModel.ModelName));
            Assert.That(memory.Importance, Is.Null);
        }

        /// <summary>重要度の付いた記憶を付け直しても、新しくできた記憶としては知らされず、内省も関係のまとめも頼まれない。</summary>
        [Test]
        public async Task RefreshAsync_FilledMemories_AreNotTreatedAsNew()
        {
            await SaveOldAsync(MemorySource.Conversation, "利用者と星の話をした。", At(16, 9), 7);
            var filled = CollectFilled();

            await RefreshAsync();
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            Assert.That(filled, Is.Empty);
            Assert.That(sandbox.Model.ImportanceTexts, Is.Empty);
        }

        /// <summary>重要度がまだない記憶は、付け直したあとに重要度が付くと、新しくできた記憶として 1 回だけ知らされる。</summary>
        [Test]
        public async Task RefreshAsync_ThenFill_RaisesFilledOnceWithNewEmbedding()
        {
            await SaveOldAsync(MemorySource.Conversation, "利用者と星の話をした。", At(16, 9), null);
            var filled = CollectFilled();

            await RefreshAsync();
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            var memory = filled.Single();
            Assert.That(memory.Embedding.ModelName, Is.EqualTo(FakeEmbeddingModel.ModelName));
            Assert.That(memory.Importance, Is.EqualTo(FakeMemoryModel.DefaultImportance));
            Assert.That(sandbox.Embedder.Texts.Count, Is.EqualTo(1));
        }

        /// <summary>取り消されていれば、取り消しとして終わる。</summary>
        [Test]
        public async Task RefreshAsync_Canceled_EndsAsCanceled()
        {
            await SaveOldAsync(MemorySource.Action, "1 件目", At(16, 9), 3);

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await CreateRefresher(sandbox.Embedder).RefreshAsync(sandbox.Persona.Id, new CancellationToken(true)));

            Assert.That(await ReadModelNamesAsync(), Is.EqualTo(new[] { OldModel }));
        }

        UniTask RefreshAsync(IEmbeddingModel embedder = null)
        {
            return CreateRefresher(embedder ?? sandbox.Embedder).RefreshAsync(sandbox.Persona.Id, CancellationToken.None);
        }

        EmbeddingRefresher CreateRefresher(IEmbeddingModel embedder)
        {
            return new EmbeddingRefresher(sandbox.Store, embedder, FakeEmbeddingModel.ModelName);
        }

        UniTask<MemoryRecord> SaveOldAsync(MemorySource source, string text, DateTime created, int? importance)
        {
            var memory = new MemoryRecord(
                0, sandbox.Persona.Id, MemoryKind.Observation, source, text, created, created.AddHours(1), importance,
                new MemoryEmbedding(new[] { 1f, 0f }, OldModel), null);
            return sandbox.Store.AddAsync(memory, CancellationToken.None);
        }

        async UniTask<string[]> ReadModelNamesAsync()
        {
            return (await sandbox.ReadMemoriesAsync()).Select(memory => memory.Embedding.ModelName).ToArray();
        }

        List<MemoryRecord> CollectFilled()
        {
            var filled = new List<MemoryRecord>();
            sandbox.Keeper.Filled += filled.Add;
            return filled;
        }

        static object DescribeWithoutEmbedding(MemoryRecord memory)
        {
            return (memory.Seq, memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed, memory.Importance);
        }

        /// <summary>決まった文だけを、手当てが要る失敗にし、ほかはそのまま頼むモデル。</summary>
        sealed class FailingEmbeddingModel : IEmbeddingModel
        {
            readonly IEmbeddingModel inner;
            readonly string failingText;

            internal FailingEmbeddingModel(IEmbeddingModel inner, string failingText)
            {
                this.inner = inner;
                this.failingText = failingText;
            }

            /// <inheritdoc />
            public UniTask<EmbeddingResult> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
            {
                return texts.Contains(failingText)
                    ? throw new LlmException(LlmFailureKind.NeedsUserAction, "モデルを使えません。")
                    : inner.EmbedAsync(texts, cancellationToken);
            }
        }
    }
}
