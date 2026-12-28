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
    /// <summary>選ぶ候補の記憶を読む口と、最後に使った時刻を書く口を確かめる。</summary>
    public sealed class MemoryStoreRetrievalTests
    {
        const string EmbeddingModel = "text-embedding-3-small";
        const string OtherModel = "other-embedding";

        static readonly Guid PersonaId = new Guid("3c4d5e6f-0000-4000-8000-000000000001");
        static readonly Guid OtherId = new Guid("3c4d5e6f-0000-4000-8000-000000000002");

        TemporaryFolder folder;
        string databasePath;
        MemoryDatabase database;

        /// <summary>テストごとに、空のデータベースを開く。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            database = await OpenAsync();
        }

        /// <summary>データベースを閉じて、フォルダを消す。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await database.DisposeAsync();
            folder.Dispose();
        }

        /// <summary>
        /// 候補は、そのキャラクターの、重要度が付き、渡したモデルの埋め込みが付いた記憶だけで、作った時刻の順に、同じ時刻なら足した順に並ぶ。
        /// 重要度がない、埋め込みがまだない、ほかのモデルの埋め込み、ほかのキャラクターの記憶は、読まれない。
        /// </summary>
        [Test]
        public async Task ReadRetrievableAsync_ReturnsOnlyFilledMemoriesOfModelAndPersona()
        {
            await AddFilledAsync(Observation(PersonaId, At(16, 11), "11 時の候補"), 4, EmbeddingModel);
            await AddFilledAsync(Observation(PersonaId, At(16, 9), "9 時の候補 1"), 2, EmbeddingModel);
            await AddFilledAsync(Conversation(PersonaId, At(16, 9), 1, 2, "9 時の候補 2"), 7, EmbeddingModel);
            await AddFilledAsync(Observation(PersonaId, At(16, 10), "ほかのモデル"), 5, OtherModel);
            await AddFilledAsync(Observation(OtherId, At(16, 10), "ほかのキャラクター"), 5, EmbeddingModel);
            var importanceOnly = await AddAsync(Observation(PersonaId, At(16, 10), "埋め込みがまだない"));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(importanceOnly.WithImportance(6), CancellationToken.None);
            var embeddingOnly = await AddAsync(Observation(PersonaId, At(16, 10), "重要度がない"));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(
                embeddingOnly.WithEmbedding(new MemoryEmbedding(new[] { 1f }, EmbeddingModel)), CancellationToken.None);
            await AddAsync(Observation(PersonaId, At(16, 10), "何もない"));

            var candidates = await ReadRetrievableAsync(PersonaId);

            Assert.That(candidates.Select(memory => memory.Text), Is.EqualTo(new[] { "9 時の候補 1", "9 時の候補 2", "11 時の候補" }));
            Assert.That(candidates.Select(memory => memory.Importance), Is.EqualTo(new int?[] { 2, 7, 4 }));
            Assert.That(candidates[1].Utterances.Last, Is.EqualTo(2));
        }

        /// <summary>記憶がまだないキャラクターでは、エラーにせず、空の一覧が返る。</summary>
        [Test]
        public async Task ReadRetrievableAsync_NoMemory_ReturnsEmpty()
        {
            Assert.That(await ReadRetrievableAsync(PersonaId), Is.Empty);
        }

        /// <summary>
        /// 違うモデルの埋め込みが付いた記憶だけが、重要度の有無によらず、作った時刻の古い順に、同じ時刻なら足した順に返る。
        /// 埋め込みがまだない、渡したモデルの埋め込み、ほかのキャラクターの記憶は、読まれない。
        /// </summary>
        [Test]
        public async Task ReadEmbeddedByOtherModelsAsync_ReturnsOnlyOtherModelsOfPersona()
        {
            await AddFilledAsync(Observation(PersonaId, At(16, 11), "11 時"), 4, OtherModel);
            await AddFilledAsync(Observation(PersonaId, At(16, 9), "9 時の 1"), 2, OtherModel);
            await AddFilledAsync(Conversation(PersonaId, At(16, 9), 1, 2, "9 時の 2"), 7, "third-embedding");
            var embeddingOnly = await AddAsync(Observation(PersonaId, At(16, 10), "重要度がない"));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(
                embeddingOnly.WithEmbedding(new MemoryEmbedding(new[] { 1f }, OtherModel)), CancellationToken.None);
            await AddFilledAsync(Observation(PersonaId, At(16, 10), "今のモデル"), 5, EmbeddingModel);
            await AddFilledAsync(Observation(OtherId, At(16, 10), "ほかのキャラクター"), 5, OtherModel);
            await AddAsync(Observation(PersonaId, At(16, 10), "埋め込みがまだない"));

            var memories = await database.Memories.ReadEmbeddedByOtherModelsAsync(PersonaId, EmbeddingModel, CancellationToken.None);

            Assert.That(memories.Select(memory => memory.Text), Is.EqualTo(new[] { "9 時の 1", "9 時の 2", "重要度がない", "11 時" }));
        }

        /// <summary>メインスレッドの外から読もうとすると、断る。</summary>
        [Test]
        public async Task ReadEmbeddedByOtherModelsAsync_OffMainThread_IsRefused()
        {
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await Task.Run(
                async () => await database.Memories.ReadEmbeddedByOtherModelsAsync(PersonaId, EmbeddingModel, CancellationToken.None)));
        }

        /// <summary>渡した記憶だけの、最後に使った時刻が変わり、閉じて開き直しても残る。ほかの値は変わらない。</summary>
        [Test]
        public async Task UpdateLastUsedAsync_GivenMemories_ChangeAndSurviveReopen()
        {
            var first = await AddFilledAsync(Observation(PersonaId, At(16, 9), "1"), 3, EmbeddingModel);
            var second = await AddFilledAsync(Observation(PersonaId, At(16, 10), "2"), 3, EmbeddingModel);
            var third = await AddFilledAsync(Observation(PersonaId, At(16, 11), "3"), 3, EmbeddingModel);

            await database.Memories.UpdateLastUsedAsync(new[] { first, third }, At(16, 14), CancellationToken.None);
            await database.DisposeAsync();
            database = await OpenAsync();

            var memories = await ReadRetrievableAsync(PersonaId);
            Assert.That(memories.Select(memory => memory.LastUsed), Is.EqualTo(new[] { At(16, 14), At(16, 10), At(16, 14) }));
            Assert.That(memories.Select(memory => memory.Created), Is.EqualTo(new[] { At(16, 9), At(16, 10), At(16, 11) }));
            Assert.That(second.LastUsed, Is.EqualTo(At(16, 10)));
        }

        /// <summary>ほかのキャラクターの、同じ番号の記憶は書き換えない。</summary>
        [Test]
        public async Task UpdateLastUsedAsync_OtherPersonaRecord_ChangesNothing()
        {
            var mine = await AddFilledAsync(Observation(PersonaId, At(16, 9), "自分"), 3, EmbeddingModel);
            var forged = new MemoryRecord(
                mine.Seq, OtherId, mine.Kind, mine.Source, mine.Text, mine.Created, mine.LastUsed, mine.Importance, mine.Embedding,
                mine.Utterances);

            await database.Memories.UpdateLastUsedAsync(new[] { forged }, At(16, 14), CancellationToken.None);

            Assert.That((await ReadRetrievableAsync(PersonaId)).Single().LastUsed, Is.EqualTo(At(16, 9)));
        }

        /// <summary>記憶の一覧がない頼み、まだ保存していない記憶、UTC の時刻は、引数の誤りとして断る。空の一覧は、何もしない。</summary>
        [Test]
        public async Task UpdateLastUsedAsync_InvalidArguments_AreRefused()
        {
            var saved = await AddFilledAsync(Observation(PersonaId, At(16, 9)), 3, EmbeddingModel);

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await database.Memories.UpdateLastUsedAsync(null, At(16, 14), CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await database.Memories.UpdateLastUsedAsync(
                new[] { Observation(PersonaId, At(16, 9)) }, At(16, 14), CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await database.Memories.UpdateLastUsedAsync(
                new[] { saved }, new DateTime(2026, 12, 16, 14, 0, 0, DateTimeKind.Utc), CancellationToken.None));
            await database.Memories.UpdateLastUsedAsync(Array.Empty<MemoryRecord>(), At(16, 14), CancellationToken.None);

            Assert.That((await ReadRetrievableAsync(PersonaId)).Single().LastUsed, Is.EqualTo(At(16, 9)));
        }

        /// <summary>記憶を足し、重要度と、渡したモデルの埋め込みを付けて、付けたあとの記憶を返す。</summary>
        /// <param name="memory">足す記憶。</param>
        /// <param name="importance">付ける重要度。</param>
        /// <param name="modelName">埋め込みのモデルの名前。</param>
        async UniTask<MemoryRecord> AddFilledAsync(MemoryRecord memory, int importance, string modelName)
        {
            var added = memory.Utterances == null
                ? await AddAsync(memory)
                : await database.Memories.AddConversationAsync(memory, CancellationToken.None);
            var filled = added.WithImportance(importance).WithEmbedding(new MemoryEmbedding(new[] { 1f, 0f }, modelName));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(filled, CancellationToken.None);
            return filled;
        }

        UniTask<MemoryRecord> AddAsync(MemoryRecord memory)
        {
            return database.Memories.AddAsync(memory, CancellationToken.None);
        }

        UniTask<IReadOnlyList<MemoryRecord>> ReadRetrievableAsync(Guid personaId)
        {
            return database.Memories.ReadRetrievableAsync(personaId, EmbeddingModel, CancellationToken.None);
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
