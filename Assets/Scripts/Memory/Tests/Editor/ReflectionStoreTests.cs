using System;
using System.Collections.Generic;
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
    /// <summary>内省の記憶を、根拠と数え始めと一緒に残す口と、内省のために記憶を読む口を確かめる。</summary>
    public sealed class ReflectionStoreTests
    {
        const string EmbeddingModel = "text-embedding-3-small";

        static readonly Guid PersonaId = new Guid("4d5e6f70-0000-4000-8000-000000000001");
        static readonly Guid OtherId = new Guid("4d5e6f70-0000-4000-8000-000000000002");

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

        /// <summary>種類と出どころが内省の記憶は、重要度と埋め込みと一緒に保存でき、同じ値で読み戻せる。</summary>
        [Test]
        public async Task AddAsync_Reflection_IsReadBack()
        {
            var reflection = Reflection(PersonaId, At(16, 14), "利用者は、星の話になると楽しそうだ。")
                .WithImportance(7).WithEmbedding(new MemoryEmbedding(new[] { 1f, 0f }, EmbeddingModel));

            await database.Memories.AddAsync(reflection, CancellationToken.None);

            Assert.That(ToTuples(await ReadAsync(PersonaId)), Is.EqualTo(ToTuples(new[] { reflection })));
        }

        /// <summary>種類と出どころの片方だけが内省の行は、表が断る。</summary>
        /// <param name="kind">行の種類。</param>
        /// <param name="source">行の出どころ。</param>
        [TestCase("reflection", "action")]
        [TestCase("reflection", "conversation")]
        [TestCase("observation", "reflection")]
        [TestCase("thought", "reflection")]
        public async Task Table_KindAndSourceDoNotPair_IsRefused(string kind, string source)
        {
            var sql = "INSERT INTO memories (persona_id, kind, source, text, created, last_used) " +
                      $"VALUES ('{PersonaId:D}', '{kind}', '{source}', '考え', '2026-12-16T14:00:00', '2026-12-16T14:00:00')";

            await AsyncAssert.ThrowsAsync<SQLiteException>(async () => await ExecuteAsync(sql));
        }

        /// <summary>
        /// 内省を足すと、記憶と、根拠のつながりと、数え始めが書ける。根拠の番号の重なりは 1 つにする。
        /// 根拠は、作った時刻の古い順に読め、数え始めまでの観察は、もう数えない。
        /// </summary>
        [Test]
        public async Task AddReflectionAsync_WritesMemoryEvidenceAndMark()
        {
            var older = await AddFilledAsync(Observation(PersonaId, At(16, 10), "星座の本を開く"), 4);
            var newer = await AddFilledAsync(Conversation(PersonaId, At(16, 11), 1, 2, "利用者と星の話をした。"), 5);

            var added = await AddReflectionAsync(
                Reflection(PersonaId, At(16, 14), "利用者は、星が好きだ。"), new[] { newer.Seq, older.Seq, newer.Seq }, newer.Seq);

            Assert.That(added.Seq, Is.GreaterThan(newer.Seq));
            Assert.That((await ReadAsync(PersonaId)).Last().Text, Is.EqualTo("利用者は、星が好きだ。"));
            Assert.That((await ReadEvidenceAsync(added)).Select(memory => memory.Text), Is.EqualTo(new[] { "星座の本を開く", "利用者と星の話をした。" }));
            Assert.That(await ReadUnreflectedAsync(PersonaId), Is.EqualTo((0, 0L)));
            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT count(*) FROM reflection_evidence")), Is.EqualTo(2));
        }

        /// <summary>2 件の記憶を根拠にした内省の根拠は、データベースを閉じて開き直しても、作った時刻の古い順に読める。</summary>
        [Test]
        public async Task ReadEvidenceAsync_Reopen_ReturnsEvidenceOldestFirst()
        {
            var later = await AddFilledAsync(Observation(PersonaId, At(16, 12), "散歩を始めた"), 3);
            var earlier = await AddFilledAsync(Observation(PersonaId, At(16, 9), "本を読み始めた"), 3);
            await AddFilledAsync(Observation(PersonaId, At(16, 10), "根拠でない記憶"), 3);
            var added = await AddReflectionAsync(
                Reflection(PersonaId, At(16, 14), "体を動かすと、本を読みたくなる。"), new[] { later.Seq, earlier.Seq }, later.Seq);

            await database.DisposeAsync();
            database = await OpenAsync();

            Assert.That((await ReadEvidenceAsync(added)).Select(memory => memory.Text), Is.EqualTo(new[] { "本を読み始めた", "散歩を始めた" }));
        }

        /// <summary>
        /// 根拠の番号が空のとき、ほかのキャラクターの記憶の番号や、ない番号を含むとき、内省でない記憶を渡したときは、
        /// 何も書かずに、引数の誤りとして断る。
        /// </summary>
        [Test]
        public async Task AddReflectionAsync_InvalidArguments_WriteNothing()
        {
            var mine = await AddFilledAsync(Observation(PersonaId, At(16, 9), "自分の記憶"), 9);
            var others = await AddFilledAsync(Observation(OtherId, At(16, 9), "ほかのキャラクターの記憶"), 9);
            var reflection = Reflection(PersonaId, At(16, 14), "考え");

            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await AddReflectionAsync(reflection, Array.Empty<long>(), mine.Seq));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await AddReflectionAsync(reflection, new[] { mine.Seq, others.Seq }, mine.Seq));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await AddReflectionAsync(reflection, new[] { mine.Seq, 999L }, mine.Seq));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await AddReflectionAsync(Observation(PersonaId, At(16, 14)), new[] { mine.Seq }, mine.Seq));
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await AddReflectionAsync(reflection, null, mine.Seq));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await AddReflectionAsync(reflection, new[] { mine.Seq }, -1));

            Assert.That((await ReadAsync(PersonaId)).Select(memory => memory.Text), Is.EqualTo(new[] { "自分の記憶" }));
            Assert.That(await ReadUnreflectedAsync(PersonaId), Is.EqualTo((9, mine.Seq)));
            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT count(*) FROM reflection_evidence")), Is.EqualTo(0));
        }

        /// <summary>今の数え始めより小さい所まで数えた内省を足しても、数え始めは小さくならない。</summary>
        [Test]
        public async Task AddReflectionAsync_SmallerCountedUpTo_KeepsMark()
        {
            var first = await AddFilledAsync(Observation(PersonaId, At(16, 9), "1"), 3);
            await AddFilledAsync(Observation(PersonaId, At(16, 10), "2"), 3);
            var third = await AddFilledAsync(Observation(PersonaId, At(16, 11), "3"), 3);

            await AddReflectionAsync(Reflection(PersonaId, At(16, 14), "考え 1"), new[] { third.Seq }, third.Seq);
            await AddReflectionAsync(Reflection(PersonaId, At(16, 15), "考え 2"), new[] { first.Seq }, first.Seq);

            Assert.That(await ReadUnreflectedAsync(PersonaId), Is.EqualTo((0, 0L)));
        }

        /// <summary>メインスレッドの外からの頼みは断り、何も足さない。</summary>
        [Test]
        public async Task AddReflectionAsync_OutsideMainThread_SavesNothing()
        {
            var evidence = await AddFilledAsync(Observation(PersonaId, At(16, 9)), 3);
            var reflection = Reflection(PersonaId, At(16, 14), "考え");

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await AddReflectionAsync(reflection, new[] { evidence.Seq }, evidence.Seq)));

            Assert.That((await ReadAsync(PersonaId)).Count, Is.EqualTo(1));
        }

        /// <summary>根拠を読む頼みは、記憶がないとき、内省でないとき、まだ保存していないときに、引数の誤りとして断る。</summary>
        [Test]
        public async Task ReadEvidenceAsync_InvalidArguments_AreRefused()
        {
            var observation = await AddFilledAsync(Observation(PersonaId, At(16, 9)), 3);

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () => await ReadEvidenceAsync(null));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await ReadEvidenceAsync(observation));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await ReadEvidenceAsync(Reflection(PersonaId, At(16, 14), "考え")));
        }

        /// <summary>
        /// 新しいほうから件数までの記憶を、作った時刻の古い順に、同じ時刻なら足した順に読む。
        /// 重要度や埋め込みのない記憶と、内省の記憶も読み、ほかのキャラクターの記憶は読まない。
        /// </summary>
        [Test]
        public async Task ReadLatestAsync_ReturnsNewestInReadOrder()
        {
            await AddAsync(Observation(PersonaId, At(16, 8), "いちばん古い"));
            await AddAsync(Observation(PersonaId, At(16, 12), "12 時の 1"));
            await AddFilledAsync(Observation(PersonaId, At(16, 9), "9 時"), 4);
            await AddAsync(Reflection(PersonaId, At(16, 13), "考え"));
            await AddAsync(Observation(PersonaId, At(16, 12), "12 時の 2"));
            await AddAsync(Observation(OtherId, At(16, 14), "ほかのキャラクター"));

            var latest = await database.Memories.ReadLatestAsync(PersonaId, 4, CancellationToken.None);
            var all = await database.Memories.ReadLatestAsync(PersonaId, 100, CancellationToken.None);

            Assert.That(latest.Select(memory => memory.Text), Is.EqualTo(new[] { "9 時", "12 時の 1", "12 時の 2", "考え" }));
            Assert.That(ToTuples(all), Is.EqualTo(ToTuples(await ReadAsync(PersonaId))));
        }

        /// <summary>1 件より少ない件数は、引数の誤りとして断る。</summary>
        [Test]
        public async Task ReadLatestAsync_CountBelowOne_IsRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentOutOfRangeException>(
                async () => await database.Memories.ReadLatestAsync(PersonaId, 0, CancellationToken.None));
        }

        /// <summary>
        /// まだ内省に数えていない重要度は、そのキャラクターの、重要度の付いた観察だけの合計である。
        /// 内省の記憶、重要度のない観察、ほかのキャラクターの観察、数え始めまでの観察は数えない。
        /// </summary>
        [Test]
        public async Task ReadUnreflectedAsync_CountsOnlyFilledObservationsAfterMark()
        {
            var first = await AddFilledAsync(Observation(PersonaId, At(16, 9), "1"), 3);
            var second = await AddFilledAsync(Conversation(PersonaId, At(16, 8), 1, 2, "2"), 4);
            await AddAsync(Observation(PersonaId, At(16, 10), "重要度のない観察"));
            await AddAsync(Reflection(PersonaId, At(16, 11), "内省").WithImportance(9));
            await AddFilledAsync(Observation(OtherId, At(16, 9), "ほかのキャラクター"), 10);
            Assert.That(await ReadUnreflectedAsync(PersonaId), Is.EqualTo((7, second.Seq)));

            await AddReflectionAsync(Reflection(PersonaId, At(16, 14), "考え"), new[] { first.Seq }, second.Seq);
            var after = await AddFilledAsync(Observation(PersonaId, At(16, 15), "内省のあと"), 2);

            Assert.That(await ReadUnreflectedAsync(PersonaId), Is.EqualTo((2, after.Seq)));
        }

        /// <summary>記憶がまだないキャラクターでは、合計 0 と番号 0 が返る。</summary>
        [Test]
        public async Task ReadUnreflectedAsync_NoMemory_ReturnsZero()
        {
            Assert.That(await ReadUnreflectedAsync(PersonaId), Is.EqualTo((0, 0L)));
        }

        /// <summary>内省の記憶を作る。重要度と埋め込みは付けない。</summary>
        /// <param name="personaId">どのキャラクターの記憶か。</param>
        /// <param name="created">作った時刻。</param>
        /// <param name="text">記憶の文。</param>
        static MemoryRecord Reflection(Guid personaId, DateTime created, string text)
        {
            return new MemoryRecord(personaId, MemoryKind.Reflection, MemorySource.Reflection, text, created);
        }

        /// <summary>記憶を足し、重要度と埋め込みを付けて、付けたあとの記憶を返す。</summary>
        /// <param name="memory">足す記憶。</param>
        /// <param name="importance">付ける重要度。</param>
        async UniTask<MemoryRecord> AddFilledAsync(MemoryRecord memory, int importance)
        {
            var added = memory.Utterances == null
                ? await AddAsync(memory)
                : await database.Memories.AddConversationAsync(memory, CancellationToken.None);
            var filled = added.WithImportance(importance).WithEmbedding(new MemoryEmbedding(new[] { 1f, 0f }, EmbeddingModel));
            await database.Memories.UpdateImportanceAndEmbeddingAsync(filled, CancellationToken.None);
            return filled;
        }

        UniTask<MemoryRecord> AddAsync(MemoryRecord memory)
        {
            return database.Memories.AddAsync(memory, CancellationToken.None);
        }

        UniTask<MemoryRecord> AddReflectionAsync(MemoryRecord reflection, IReadOnlyList<long> evidence, long countedUpTo)
        {
            return database.Memories.AddReflectionAsync(reflection, evidence, countedUpTo, CancellationToken.None);
        }

        UniTask<IReadOnlyList<MemoryRecord>> ReadAsync(Guid personaId)
        {
            return database.Memories.ReadAsync(personaId, CancellationToken.None);
        }

        UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(MemoryRecord reflection)
        {
            return database.Memories.ReadEvidenceAsync(reflection, CancellationToken.None);
        }

        async UniTask<(int Sum, long LastSeq)> ReadUnreflectedAsync(Guid personaId)
        {
            var unreflected = await database.Memories.ReadUnreflectedAsync(personaId, CancellationToken.None);
            return (unreflected.Sum, unreflected.LastSeq);
        }

        /// <summary>ほかのツールと同じように、別の接続から SQL を実行する。表の CHECK は効いたままにする。</summary>
        /// <param name="sql">実行する SQL。</param>
        UniTask ExecuteAsync(string sql)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(databasePath);
                connection.Execute(sql);
            });
        }

        /// <summary>ほかのツールと同じように、別の接続から、整数を 1 つ返す SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。</param>
        int ReadScalar(string sql)
        {
            using var connection = new SQLiteConnection(databasePath);
            return connection.ExecuteScalar<int>(sql);
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
