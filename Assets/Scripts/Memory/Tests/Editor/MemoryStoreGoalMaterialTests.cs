using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using Hmcs.Remembering;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using static Hmcs.Memory.Tests.Editor.MemorySamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>目標の書き換えの材料を読むための、記憶のいちばん大きい番号を読む口と、番号の範囲の内省を読む口を確かめる。</summary>
    public sealed class MemoryStoreGoalMaterialTests
    {
        static readonly Guid PersonaId = new Guid("6a7b8c90-0000-4000-8000-000000000021");
        static readonly Guid OtherId = new Guid("6a7b8c90-0000-4000-8000-000000000022");

        TemporaryFolder folder;
        MemoryDatabase database;

        /// <summary>テストごとに、空のデータベースを開く。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            database = await MemoryDatabase.OpenAsync(folder.File("memory.db"), CancellationToken.None);
        }

        /// <summary>データベースを閉じて、フォルダを消す。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await database.DisposeAsync();
            folder.Dispose();
        }

        /// <summary>記憶がなければ 0 を返し、あれば、そのキャラクターの記憶のいちばん大きい番号を返す。ほかのキャラクターの記憶は数えない。</summary>
        [Test]
        public async Task ReadLastSeqAsync_ReturnsLargestSeqOfThatCharacter()
        {
            Assert.That(await ReadLastSeqAsync(PersonaId), Is.EqualTo(0));

            await AddAsync(Observation(PersonaId, At(13, 12)));
            var last = await AddAsync(Reflection(PersonaId, At(13, 9), "考え"));
            await AddAsync(Observation(OtherId, At(13, 14)));

            Assert.That(await ReadLastSeqAsync(PersonaId), Is.EqualTo(last.Seq));
        }

        /// <summary>
        /// 範囲の中の内省だけを、番号の大きいほうから件数まで選び、作った時刻の古い順に返す。
        /// 範囲の下の端の番号は含まず、上の端の番号は含む。観察と、範囲の外の内省と、ほかのキャラクターの内省は返さない。
        /// </summary>
        [Test]
        public async Task ReadReflectionsAsync_ReturnsNewestReflectionsInRangeOldestFirst()
        {
            var lower = await AddAsync(Reflection(PersonaId, At(13, 8), "下の端"));
            await AddAsync(Reflection(PersonaId, At(13, 15), "1 つ目"));
            await AddAsync(Observation(PersonaId, At(13, 16), "観察"));
            await AddAsync(Reflection(OtherId, At(13, 16), "ほかのキャラクター"));
            await AddAsync(Reflection(PersonaId, At(13, 10), "2 つ目"));
            var upper = await AddAsync(Reflection(PersonaId, At(13, 12), "上の端"));
            await AddAsync(Reflection(PersonaId, At(13, 13), "範囲の外"));

            var all = await ReadReflectionsAsync(lower.Seq, upper.Seq, 30);
            var newest = await ReadReflectionsAsync(lower.Seq, upper.Seq, 2);

            Assert.That(all.Select(memory => memory.Text), Is.EqualTo(new[] { "2 つ目", "上の端", "1 つ目" }));
            Assert.That(newest.Select(memory => memory.Text), Is.EqualTo(new[] { "2 つ目", "上の端" }));
        }

        /// <summary>範囲に内省がなければ、空を返す。範囲が空でも、断らない。</summary>
        [Test]
        public async Task ReadReflectionsAsync_NoReflectionInRange_ReturnsEmpty()
        {
            var observation = await AddAsync(Observation(PersonaId, At(13, 9)));

            Assert.That(await ReadReflectionsAsync(0, observation.Seq, 30), Is.Empty);
            Assert.That(await ReadReflectionsAsync(observation.Seq, observation.Seq, 30), Is.Empty);
        }

        /// <summary>0 より小さい番号、上の端より大きい下の端、1 より少ない件数は、引数の誤りとして断る。</summary>
        [Test]
        public async Task ReadReflectionsAsync_InvalidArguments_AreRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await ReadReflectionsAsync(-1, 5, 30));
            await AsyncAssert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await ReadReflectionsAsync(6, 5, 30));
            await AsyncAssert.ThrowsAsync<ArgumentOutOfRangeException>(async () => await ReadReflectionsAsync(0, 5, 0));
        }

        /// <summary>メインスレッドの外からの頼みは断る。</summary>
        [Test]
        public async Task ReadLastSeqAsync_OutsideMainThread_IsRefused()
        {
            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await ReadLastSeqAsync(PersonaId)));
        }

        static MemoryRecord Reflection(Guid personaId, DateTime created, string text)
        {
            return new MemoryRecord(personaId, MemoryKind.Reflection, MemorySource.Reflection, text, created);
        }

        UniTask<MemoryRecord> AddAsync(MemoryRecord memory)
        {
            return database.Memories.AddAsync(memory, CancellationToken.None);
        }

        UniTask<long> ReadLastSeqAsync(Guid personaId)
        {
            return database.Memories.ReadLastSeqAsync(personaId, CancellationToken.None);
        }

        UniTask<IReadOnlyList<MemoryRecord>> ReadReflectionsAsync(long afterSeq, long upToSeq, int count)
        {
            return database.Memories.ReadReflectionsAsync(PersonaId, afterSeq, upToSeq, count, CancellationToken.None);
        }
    }
}
