using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using Hmcs.Remembering;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using static Hmcs.Memory.Tests.Editor.MemorySamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>記憶を足して、作った時刻の順に読み戻せることと、重要度と埋め込みを付けられることを確かめる。</summary>
    public sealed class MemoryStoreTests
    {
        const string EmbeddingModel = "text-embedding-3-small";

        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");
        static readonly Guid OtherId = new Guid("7c9e6679-7425-40de-944b-e07fc1f90ae7");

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
        /// 足したばかりの観察は、種類、文、作った時刻を保ち、最後に使った時刻は作った時刻で、重要度と埋め込みはまだ付いていない。
        /// 足すと、保存先が付けた番号が入って返る。
        /// </summary>
        [Test]
        public async Task AddAsync_NewObservation_IsReadBackWithoutImportanceAndEmbedding()
        {
            var added = await AddAsync(Observation(PersonaId, At(16, 9), "星座の本を開く"));

            var memory = (await ReadAsync()).Single();

            Assert.That(added.Seq, Is.GreaterThan(0));
            Assert.That(memory.Seq, Is.EqualTo(added.Seq));
            Assert.That(
                (memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed),
                Is.EqualTo((MemoryKind.Observation, MemorySource.Action, "星座の本を開く", At(16, 9), At(16, 9))));
            Assert.That(memory.Importance, Is.Null);
            Assert.That(memory.Embedding, Is.Null);
            Assert.That(memory.Utterances, Is.Null);
        }

        /// <summary>記憶を足しても、活動のログの記録は増えない。</summary>
        [Test]
        public async Task AddAsync_Memory_DoesNotAddActivityRecord()
        {
            await AddAsync(Observation(PersonaId, At(16, 9)));

            var records = await database.ActivityLog.ReadAsync(PersonaId, At(16, 4), At(17, 4), CancellationToken.None);

            Assert.That(records, Is.Empty);
        }

        /// <summary>足した記憶は、データベースを閉じて開き直しても、同じ順番、同じ値で返る。</summary>
        [Test]
        public async Task AddAsync_TwoMemories_SurviveReopen()
        {
            var first = await AddAsync(Observation(PersonaId, At(16, 9), "星座の本を開く"));
            await AddAsync(Observation(PersonaId, At(16, 9, 20), "体を伸ばす"));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(
                first.WithImportance(3).WithEmbedding(new MemoryEmbedding(new[] { 0.5f, -0.25f }, EmbeddingModel)),
                CancellationToken.None);
            var before = await ReadAsync();

            await database.DisposeAsync();
            database = await OpenAsync();

            Assert.That(ToTuples(await ReadAsync()), Is.EqualTo(ToTuples(before)));
            Assert.That((await ReadAsync()).Select(memory => memory.Text), Is.EqualTo(new[] { "星座の本を開く", "体を伸ばす" }));
        }

        /// <summary>作った時刻が前の記憶を、あとから足すと、前に並ぶ。</summary>
        [Test]
        public async Task AddAsync_EarlierCreatedAddedLater_IsReadFirst()
        {
            await AddAsync(Observation(PersonaId, At(16, 10), "10 時の観察"));
            await AddAsync(Observation(PersonaId, At(16, 9, 50), "9 時 50 分の観察"));

            Assert.That((await ReadAsync()).Select(memory => memory.Text), Is.EqualTo(new[] { "9 時 50 分の観察", "10 時の観察" }));
        }

        /// <summary>作った時刻が同じ記憶は、足した順に並ぶ。</summary>
        [Test]
        public async Task AddAsync_SameCreated_KeepsAddOrder()
        {
            foreach (var text in new[] { "3", "1", "2" }) await AddAsync(Observation(PersonaId, At(16, 9), text));

            Assert.That((await ReadAsync()).Select(memory => memory.Text), Is.EqualTo(new[] { "3", "1", "2" }));
        }

        /// <summary>ほかのキャラクターの記憶は返らない。</summary>
        [Test]
        public async Task ReadAsync_OtherPersona_IsNotReturned()
        {
            await AddAsync(Observation(PersonaId, At(16, 9), "自分の観察"));
            await AddAsync(Observation(OtherId, At(16, 9), "ほかの観察"));

            Assert.That((await ReadAsync()).Select(memory => memory.Text), Is.EqualTo(new[] { "自分の観察" }));
        }

        /// <summary>日本語、絵文字、改行、引用符を含む文は、保存したとおりに戻る。</summary>
        [Test]
        public async Task AddAsync_TextWithEmojiAndNewlines_IsKept()
        {
            const string text = "星座の本を開く🌟\n「オリオン座」を探す\r\nIt's \"fine\"; --";
            await AddAsync(Observation(PersonaId, At(16, 9), text));

            Assert.That((await ReadAsync()).Single().Text, Is.EqualTo(text));
        }

        /// <summary>重要度と、埋め込みとモデルの名前は、付けたとおりに戻る。数値は、32 ビットの浮動小数として同じ値になる。</summary>
        [Test]
        public async Task UpdateImportanceAndEmbeddingAsync_Values_AreReadBack()
        {
            var vector = new[] { 0.1f, -0.000123f, 1e-30f, -3.4e38f, 0f, 0.99999994f };
            var added = await AddAsync(Observation(PersonaId, At(16, 9)));

            await database.Memories.UpdateImportanceAndEmbeddingAsync(
                added.WithImportance(7).WithEmbedding(new MemoryEmbedding(vector, EmbeddingModel)), CancellationToken.None);

            var memory = (await ReadAsync()).Single();
            Assert.That(memory.Importance, Is.EqualTo(7));
            Assert.That(memory.Embedding.Vector, Is.EqualTo(vector));
            Assert.That(memory.Embedding.ModelName, Is.EqualTo(EmbeddingModel));
            Assert.That(memory.LastUsed, Is.EqualTo(At(16, 9)));
        }

        /// <summary>付いていない重要度と埋め込みは、書き換えない。</summary>
        [Test]
        public async Task UpdateImportanceAndEmbeddingAsync_Missing_KeepsStoredValues()
        {
            var added = await AddAsync(Observation(PersonaId, At(16, 9)));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(added.WithImportance(5), CancellationToken.None);

            await database.Memories.UpdateImportanceAndEmbeddingAsync(
                added.WithEmbedding(new MemoryEmbedding(new[] { 1f }, EmbeddingModel)), CancellationToken.None);

            var memory = (await ReadAsync()).Single();
            Assert.That(memory.Importance, Is.EqualTo(5));
            Assert.That(memory.Embedding.Vector, Is.EqualTo(new[] { 1f }));
        }

        /// <summary>重要度か埋め込みが付いていない記憶だけが、作った時刻の順に返る。</summary>
        [Test]
        public async Task ReadUnfilledAsync_ReturnsOnlyMemoriesMissingSomething()
        {
            var full = await AddAsync(Observation(PersonaId, At(16, 9), "付いている"));
            var scoredOnly = await AddAsync(Observation(PersonaId, At(16, 11), "重要度だけ"));
            await AddAsync(Observation(PersonaId, At(16, 10), "何もない"));
            await AddAsync(Observation(OtherId, At(16, 8), "ほかのキャラクター"));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(
                full.WithImportance(2).WithEmbedding(new MemoryEmbedding(new[] { 1f }, EmbeddingModel)), CancellationToken.None);
            await database.Memories.UpdateImportanceAndEmbeddingAsync(scoredOnly.WithImportance(4), CancellationToken.None);

            var unfilled = await database.Memories.ReadUnfilledAsync(PersonaId, CancellationToken.None);

            Assert.That(unfilled.Select(memory => memory.Text), Is.EqualTo(new[] { "何もない", "重要度だけ" }));
        }

        /// <summary>記憶が 1 つもなければ、空の一覧が返る。</summary>
        [Test]
        public async Task ReadAsync_NoMemory_ReturnsEmpty()
        {
            Assert.That(await ReadAsync(), Is.Empty);
        }

        /// <summary>記憶のない頼みと、発言の範囲を持つ記憶は、引数の誤りとして断る。</summary>
        [Test]
        public async Task AddAsync_NullOrConversation_IsRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () => await AddAsync(null));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await AddAsync(Conversation(PersonaId, At(16, 9), 1, 2)));

            Assert.That(await ReadAsync(), Is.Empty);
        }

        /// <summary>まだ保存していない記憶に、重要度を書く頼みは、引数の誤りとして断る。</summary>
        [Test]
        public async Task UpdateImportanceAndEmbeddingAsync_Unsaved_IsRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () =>
                await database.Memories.UpdateImportanceAndEmbeddingAsync(
                    Observation(PersonaId, At(16, 9)).WithImportance(3), CancellationToken.None));
        }

        /// <summary>メインスレッドの外からの頼みは断り、何も足さない。</summary>
        [Test]
        public async Task AddAsync_OutsideMainThread_SavesNothing()
        {
            var memory = Observation(PersonaId, At(16, 9));

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await AddAsync(memory)));

            Assert.That(await ReadAsync(), Is.Empty);
        }

        /// <summary>ほかのツールで書き換えられて読めない記憶は、ないことにせず、読めなかったと知らせる。</summary>
        /// <param name="sql">記憶を、決まりに合わない値に書き換える SQL。</param>
        [TestCase("UPDATE memories SET created = '2026-12-16T09時ごろ'")]
        [TestCase("UPDATE memories SET kind = 'memo'")]
        [TestCase("UPDATE memories SET text = ' '")]
        [TestCase("UPDATE memories SET importance = 11")]
        [TestCase("UPDATE memories SET embedding = x'0000', embedding_model = 'model'")]
        public async Task ReadAsync_RowAgainstRule_Fails(string sql)
        {
            await AddAsync(Observation(PersonaId, At(16, 9)));
            await ExecuteAsync(sql);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await ReadAsync());
        }

        UniTask<MemoryRecord> AddAsync(MemoryRecord memory)
        {
            return database.Memories.AddAsync(memory, CancellationToken.None);
        }

        UniTask<IReadOnlyList<MemoryRecord>> ReadAsync()
        {
            return database.Memories.ReadAsync(PersonaId, CancellationToken.None);
        }

        /// <summary>ほかのツールと同じように、別の接続から SQL を実行する。表の CHECK は、効かないようにしておく。</summary>
        /// <param name="sql">実行する SQL。</param>
        UniTask ExecuteAsync(string sql)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(databasePath);
                connection.Execute("PRAGMA ignore_check_constraints = ON");
                connection.Execute(sql);
            });
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
