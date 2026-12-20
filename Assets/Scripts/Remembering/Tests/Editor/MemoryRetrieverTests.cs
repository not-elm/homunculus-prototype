using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>問いの埋め込みで、新しさ、重要度、近さの 3 つの点の合計の高い順に記憶を選ぶことを確かめる。</summary>
    public sealed class MemoryRetrieverTests
    {
        static readonly float[] Near = { 1f, 0f };
        static readonly float[] Middle = { 1f, 1f };
        static readonly float[] Far = { 0f, 1f };

        MemorySandbox sandbox;
        DateTime now;

        /// <summary>テストごとに、空のデータベースを開き、今を 16 日の 14 時にする。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            now = At(16, 14);
        }

        /// <summary>止めて、データベースを閉じる。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>重要度と最後に使った時刻が同じなら、問いに近い記憶が選ばれる。</summary>
        [Test]
        public async Task SelectAsync_DifferentRelevance_PicksNearer()
        {
            await AddAsync("遠い", Far, 5, At(16, 13));
            await AddAsync("近い", Near, 5, At(16, 13));

            Assert.That(await SelectTextsAsync(1, Near), Is.EqualTo(new[] { "近い" }));
        }

        /// <summary>重要度と近さが同じなら、最後に使ったのが 1 時間前の記憶が、1 日前の記憶より先に選ばれる。</summary>
        [Test]
        public async Task SelectAsync_DifferentRecency_PicksRecentlyUsed()
        {
            await AddAsync("1 時間前", Near, 5, At(16, 13));
            await AddAsync("1 日前", Near, 5, At(15, 14));

            Assert.That(await SelectTextsAsync(1, Near), Is.EqualTo(new[] { "1 時間前" }));
        }

        /// <summary>近さと最後に使った時刻が同じなら、重要度 8 の記憶が、重要度 3 の記憶より先に選ばれる。</summary>
        [Test]
        public async Task SelectAsync_DifferentImportance_PicksMoreImportant()
        {
            await AddAsync("重要度 8", Near, 8, At(16, 13));
            await AddAsync("重要度 3", Near, 3, At(16, 13));

            Assert.That(await SelectTextsAsync(1, Near), Is.EqualTo(new[] { "重要度 8" }));
        }

        /// <summary>
        /// 問いにいちばん近いが 1 週間前に使った重要度 2 の A、近さは中ほどで 1 時間前に使った重要度 9 の B、
        /// いちばん遠く 1 日前に使った重要度 5 の C からは、B が選ばれる。
        /// </summary>
        [Test]
        public async Task SelectAsync_ThreeScoresTogether_PicksBestTotal()
        {
            await AddAsync("A", Near, 2, At(9, 14));
            await AddAsync("B", Middle, 9, At(16, 13));
            await AddAsync("C", Far, 5, At(15, 14));

            Assert.That(await SelectTextsAsync(1, Near), Is.EqualTo(new[] { "B" }));
        }

        /// <summary>3 つの点がすべて同じなら、あとに足した記憶が選ばれる。</summary>
        [Test]
        public async Task SelectAsync_SameScores_PicksLaterAdded()
        {
            await AddAsync("先に足した", Near, 5, At(16, 13));
            await AddAsync("あとに足した", Near, 5, At(16, 13));

            Assert.That(await SelectTextsAsync(1, Near), Is.EqualTo(new[] { "あとに足した" }));
        }

        /// <summary>最後に使った時刻が今より後の記憶は、新しさの時間を 0 として、今に使った記憶と同じ新しさにする。</summary>
        [Test]
        public async Task SelectAsync_LastUsedAfterNow_CountsAsNow()
        {
            await AddAsync("今より後", Near, 5, At(16, 16));
            await AddAsync("今", Near, 5, At(16, 14));

            Assert.That(await SelectTextsAsync(1, Near), Is.EqualTo(new[] { "今" }));
        }

        /// <summary>候補が件数より少なければ、すべてが、作った時刻の古い順に選ばれる。</summary>
        [Test]
        public async Task SelectAsync_FewerCandidatesThanCount_PicksAll()
        {
            await AddAsync("2", Far, 1, At(16, 10));
            await AddAsync("1", Near, 9, At(16, 9));
            await AddAsync("3", Middle, 4, At(16, 11));

            Assert.That(await SelectTextsAsync(15, Near), Is.EqualTo(new[] { "1", "2", "3" }));
        }

        /// <summary>記憶がまだないキャラクターでは、エラーにせず、何も選ばない。</summary>
        [Test]
        public async Task SelectAsync_NoMemory_PicksNothing()
        {
            var selection = await SelectAsync(15, Near);

            Assert.That(selection.Candidates, Is.Empty);
            Assert.That(selection.Memories, Is.Empty);
        }

        /// <summary>重要度か埋め込みがない記憶と、ほかのモデルの埋め込みの記憶は、選ばない。</summary>
        [Test]
        public async Task SelectAsync_UnfilledOrOtherModel_IsNotPicked()
        {
            await sandbox.SaveObservationAsync("何もない", At(16, 9));
            await sandbox.Store.AddAsync(
                new MemoryRecord(
                    0, sandbox.Persona.Id, MemoryKind.Observation, MemorySource.Action, "ほかのモデル", At(16, 9), At(16, 9), 5,
                    new MemoryEmbedding(Near, "other-model"), null),
                CancellationToken.None);
            await AddAsync("候補", Far, 5, At(16, 9));

            Assert.That(await SelectTextsAsync(15, Near), Is.EqualTo(new[] { "候補" }));
        }

        /// <summary>
        /// 2 つの問いで同じ記憶が選ばれたら 1 件にし、作った時刻の古い順に、同じ時刻なら足した順に返す。
        /// 最後に使った時刻と重要度は同じにして、近さだけで選ばれるようにする。
        /// </summary>
        [Test]
        public async Task SelectAsync_TwoQueriesOverlap_ReturnsEachOnceInCreatedOrder()
        {
            await AddAsync("10 時の近い", Near, 5, At(16, 12), At(16, 10));
            await AddAsync("9 時の中ほど", Middle, 5, At(16, 12), At(16, 9));
            await AddAsync("10 時の遠い", Far, 5, At(16, 12), At(16, 10));

            var selection = await SelectAsync(2, Near, Far);

            Assert.That(selection.Memories.Select(memory => memory.Text), Is.EqualTo(new[] { "9 時の中ほど", "10 時の近い", "10 時の遠い" }));
        }

        /// <summary>候補のすべてが同じ値なら、のばした値はどれも 0.5 になる。違う値なら、最小が 0、最大が 1 になる。</summary>
        [Test]
        public void Normalize_AllSame_IsHalf()
        {
            Assert.That(MemoryRetriever.Normalize(new[] { 3.0, 3.0, 3.0 }), Is.EqualTo(new[] { 0.5, 0.5, 0.5 }));
            Assert.That(MemoryRetriever.Normalize(new[] { 2.0, 6.0, 4.0 }), Is.EqualTo(new[] { 0.0, 1.0, 0.5 }));
        }

        /// <summary>重要度がすべて同じ 3 件では、残りの 2 つの点で選ぶ順が決まる。選んだ記憶は、作った時刻の古い順に返る。</summary>
        [Test]
        public async Task SelectAsync_SameImportance_RanksByOtherTwo()
        {
            await AddAsync("遠くて古い", Far, 4, At(15, 14));
            await AddAsync("近くて新しい", Near, 4, At(16, 13));
            await AddAsync("中ほど", Middle, 4, At(16, 1));

            Assert.That(await SelectTextsAsync(1, Near), Is.EqualTo(new[] { "近くて新しい" }));
            Assert.That(await SelectTextsAsync(2, Near), Is.EqualTo(new[] { "中ほど", "近くて新しい" }));
        }

        /// <summary>問いがない頼みと、1 件より少ない件数は、引数の誤りとして断る。</summary>
        [Test]
        public async Task SelectAsync_InvalidArguments_AreRefused()
        {
            var retriever = CreateRetriever();

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () =>
                await retriever.SelectAsync(sandbox.Persona.Id, null, 1, CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
                await retriever.SelectAsync(sandbox.Persona.Id, new[] { Near }, 0, CancellationToken.None));
        }

        /// <summary>14 時に 3 件から 1 件を選ぶと、選んだ記憶の最後に使った時刻だけが 14 時になる。</summary>
        [Test]
        public async Task SelectAsync_Picked_LastUsedBecomesNow()
        {
            await AddAsync("遠い 1", Far, 5, At(16, 9));
            await AddAsync("近い", Near, 5, At(16, 9));
            await AddAsync("遠い 2", Far, 5, At(16, 9));

            await SelectAsync(1, Near);

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(
                memories.Select(memory => (memory.Text, memory.LastUsed)),
                Is.EqualTo(new[] { ("遠い 1", At(16, 9)), ("近い", At(16, 14)), ("遠い 2", At(16, 9)) }));
        }

        /// <summary>最後に使った時刻を書けなくても、選んだ記憶はそのまま返り、例外は外に出ない。ログに記憶の文は出ない。</summary>
        [Test]
        public async Task SelectAsync_CannotWriteLastUsed_StillReturnsPicked()
        {
            await AddAsync("近いひみつの記憶", Near, 5, At(16, 9));
            await AddAsync("遠いひみつの記憶", Far, 5, At(16, 9));
            await sandbox.ExecuteAsync(
                "CREATE TRIGGER refuse BEFORE UPDATE OF last_used ON memories BEGIN SELECT RAISE(ABORT, 'refused'); END");

            var selection = await SelectAsync(1, Near);

            Assert.That(selection.Memories.Select(memory => memory.Text), Is.EqualTo(new[] { "近いひみつの記憶" }));
            Assert.That((await sandbox.ReadMemoriesAsync()).Select(memory => memory.LastUsed), Is.All.EqualTo(At(16, 9)));
            Assert.That(sandbox.Logs, Has.Some.Contains("最後に使った時刻"));
            Assert.That(sandbox.Logs, Has.None.Contains("ひみつ"));
        }

        /// <summary>
        /// 2 つの問いでは、問いごとに、件数までの上位が、作った時刻の古い順に返る。2 つの問いで同じ記憶が選ばれたら、どちらの結果にも入る。
        /// 最後に使った時刻と重要度は同じにして、近さだけで選ばれるようにする。
        /// </summary>
        [Test]
        public async Task SelectEachAsync_TwoQueries_ReturnsTopOfEachInCreatedOrder()
        {
            await AddAsync("10 時の近い", Near, 5, At(16, 12), At(16, 10));
            await AddAsync("9 時の中ほど", Middle, 5, At(16, 12), At(16, 9));
            await AddAsync("10 時の遠い", Far, 5, At(16, 12), At(16, 10));

            var each = await SelectEachAsync(CreateRetriever(), 2, Near, Far);

            Assert.That(each.Select(memories => memories.Select(memory => memory.Text)), Is.EqualTo(new[]
            {
                new[] { "9 時の中ほど", "10 時の近い" },
                new[] { "9 時の中ほど", "10 時の遠い" }
            }));
        }

        /// <summary>候補は 1 回だけ読み、選んだ記憶の最後に使った時刻は、すべての問いを選び終えてから、重なりを除いて 1 回で書く。</summary>
        [Test]
        public async Task SelectEachAsync_ReadsCandidatesOnceAndTouchesOnce()
        {
            await AddAsync("10 時の近い", Near, 5, At(16, 12), At(16, 10));
            await AddAsync("9 時の中ほど", Middle, 5, At(16, 12), At(16, 9));
            await AddAsync("10 時の遠い", Far, 5, At(16, 12), At(16, 10));
            var store = new CountingMemoryStore(sandbox.Store);

            var each = await SelectEachAsync(new MemoryRetriever(store, FakeEmbeddingModel.ModelName, () => now), 2, Near, Far);

            Assert.That(store.RetrievableReads, Is.EqualTo(1));
            Assert.That(store.LastUsedWrites.Count, Is.EqualTo(1));
            Assert.That(store.LastUsedWrites[0], Is.EquivalentTo(each.SelectMany(memories => memories).Select(memory => memory.Seq).Distinct()));
            Assert.That(store.LastUsedWrites[0].Length, Is.EqualTo(3));
            Assert.That((await sandbox.ReadMemoriesAsync()).Select(memory => memory.LastUsed), Is.All.EqualTo(now));
        }

        /// <summary>記憶がまだないキャラクターでは、問いごとに空の結果が返り、最後に使った時刻は書かない。</summary>
        [Test]
        public async Task SelectEachAsync_NoMemory_ReturnsEmptyForEachQuery()
        {
            var store = new CountingMemoryStore(sandbox.Store);

            var each = await SelectEachAsync(new MemoryRetriever(store, FakeEmbeddingModel.ModelName, () => now), 15, Near, Far);

            Assert.That(each.Count, Is.EqualTo(2));
            Assert.That(each, Is.All.Empty);
            Assert.That(store.LastUsedWrites, Is.Empty);
        }

        /// <summary>問いごとに選ぶ頼みも、問いがない頼みと、1 件より少ない件数は、引数の誤りとして断る。</summary>
        [Test]
        public async Task SelectEachAsync_InvalidArguments_AreRefused()
        {
            var retriever = CreateRetriever();

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () =>
                await retriever.SelectEachAsync(sandbox.Persona.Id, null, 1, CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentOutOfRangeException>(async () =>
                await retriever.SelectEachAsync(sandbox.Persona.Id, new[] { Near }, 0, CancellationToken.None));
        }

        /// <summary>記憶を足す。重要度と、偽のモデルの埋め込みを付けておく。</summary>
        /// <param name="text">記憶の文。</param>
        /// <param name="vector">埋め込み。</param>
        /// <param name="importance">重要度。</param>
        /// <param name="lastUsed">最後に使った時刻。</param>
        /// <param name="created">作った時刻。渡さなければ、最後に使った時刻にする。</param>
        async UniTask AddAsync(string text, float[] vector, int importance, DateTime lastUsed, DateTime? created = null)
        {
            await sandbox.Store.AddAsync(
                new MemoryRecord(
                    0, sandbox.Persona.Id, MemoryKind.Observation, MemorySource.Action, text, created ?? lastUsed, lastUsed,
                    importance, new MemoryEmbedding(vector, FakeEmbeddingModel.ModelName), null),
                CancellationToken.None);
        }

        async UniTask<string[]> SelectTextsAsync(int count, params float[][] queries)
        {
            var selection = await SelectAsync(count, queries);
            return selection.Memories.Select(memory => memory.Text).ToArray();
        }

        UniTask<MemorySelection> SelectAsync(int count, params float[][] queries)
        {
            return CreateRetriever().SelectAsync(
                sandbox.Persona.Id, queries.Cast<IReadOnlyList<float>>().ToArray(), count, CancellationToken.None);
        }

        UniTask<IReadOnlyList<IReadOnlyList<MemoryRecord>>> SelectEachAsync(
            MemoryRetriever retriever, int count, params float[][] queries)
        {
            return retriever.SelectEachAsync(
                sandbox.Persona.Id, queries.Cast<IReadOnlyList<float>>().ToArray(), count, CancellationToken.None);
        }

        MemoryRetriever CreateRetriever()
        {
            return new MemoryRetriever(sandbox.Store, FakeEmbeddingModel.ModelName, () => now);
        }
    }
}
