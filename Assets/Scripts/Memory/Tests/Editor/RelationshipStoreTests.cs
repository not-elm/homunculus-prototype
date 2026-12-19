using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using Hmcs.Remembering;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>利用者との関係のまとめを、キャラクターごとに 1 つ保存し、読み戻せることを確かめる。</summary>
    public sealed class RelationshipStoreTests
    {
        static readonly Guid PersonaId = new Guid("2b3c4d5e-0000-4000-8000-000000000001");
        static readonly Guid OtherId = new Guid("2b3c4d5e-0000-4000-8000-000000000002");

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

        /// <summary>まとめを保存していないキャラクターでは、null が返る。</summary>
        [Test]
        public async Task ReadRelationshipAsync_NoSummary_ReturnsNull()
        {
            Assert.That(await ReadAsync(PersonaId), Is.Null);
        }

        /// <summary>同じキャラクターのまとめを 2 回保存すると、2 回目のまとめだけが残る。</summary>
        [Test]
        public async Task SaveRelationshipAsync_Twice_KeepsOnlyLatest()
        {
            await SaveAsync(new RelationshipSummary(PersonaId, "1 回目のまとめ", At(16, 9), 3));
            await SaveAsync(new RelationshipSummary(PersonaId, "2 回目のまとめ", At(16, 10), 5));

            Assert.That(ToTuple(await ReadAsync(PersonaId)), Is.EqualTo((PersonaId, "2 回目のまとめ", At(16, 10), 5L)));
            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT count(*) FROM relationship_summaries")), Is.EqualTo(1));
        }

        /// <summary>保存したまとめは、日本語、絵文字、改行、引用符を含めて、閉じて開き直しても同じ値で返る。</summary>
        [Test]
        public async Task SaveRelationshipAsync_Reopen_ReturnsSameValues()
        {
            const string text = "利用者は、星の話をよくしてくれる🌟\n「オリオン座」を一緒に見る約束をした。\r\nIt's \"fine\"; --";
            await SaveAsync(new RelationshipSummary(PersonaId, text, At(16, 9, 30), 12));

            await database.DisposeAsync();
            database = await OpenAsync();

            Assert.That(ToTuple(await ReadAsync(PersonaId)), Is.EqualTo((PersonaId, text, At(16, 9, 30), 12L)));
        }

        /// <summary>2 体のまとめを保存すると、読んだキャラクターのまとめだけが返る。</summary>
        [Test]
        public async Task ReadRelationshipAsync_TwoPersonas_ReturnsOwnSummary()
        {
            await SaveAsync(new RelationshipSummary(PersonaId, "自分のまとめ", At(16, 9), 1));
            await SaveAsync(new RelationshipSummary(OtherId, "ほかのまとめ", At(16, 10), 2));

            Assert.That((await ReadAsync(PersonaId)).Text, Is.EqualTo("自分のまとめ"));
            Assert.That((await ReadAsync(OtherId)).Text, Is.EqualTo("ほかのまとめ"));
        }

        /// <summary>まとめのない頼みは、引数の誤りとして断る。</summary>
        [Test]
        public async Task SaveRelationshipAsync_Null_IsRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () => await SaveAsync(null));
        }

        /// <summary>メインスレッドの外からの頼みは断り、何も保存しない。</summary>
        [Test]
        public async Task SaveRelationshipAsync_OutsideMainThread_SavesNothing()
        {
            var summary = new RelationshipSummary(PersonaId, "まとめ", At(16, 9), 1);

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await SaveAsync(summary)));

            Assert.That(await ReadAsync(PersonaId), Is.Null);
        }

        /// <summary>ほかのツールで書き換えられて読めないまとめは、ないことにせず、読めなかったと知らせる。</summary>
        /// <param name="sql">まとめを、決まりに合わない値に書き換える SQL。</param>
        [TestCase("UPDATE relationship_summaries SET created = '2026-12-16T09時ごろ'")]
        [TestCase("UPDATE relationship_summaries SET text = ' '")]
        [TestCase("UPDATE relationship_summaries SET last_conversation_seq = -1")]
        public async Task ReadRelationshipAsync_RowAgainstRule_Fails(string sql)
        {
            await SaveAsync(new RelationshipSummary(PersonaId, "まとめ", At(16, 9), 1));
            await ExecuteAsync(sql);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await ReadAsync(PersonaId));
        }

        static (Guid PersonaId, string Text, DateTime Created, long LastConversationSeq) ToTuple(RelationshipSummary summary)
        {
            return (summary.PersonaId, summary.Text, summary.Created, summary.LastConversationSeq);
        }

        UniTask SaveAsync(RelationshipSummary summary)
        {
            return database.Memories.SaveRelationshipAsync(summary, CancellationToken.None);
        }

        UniTask<RelationshipSummary> ReadAsync(Guid personaId)
        {
            return database.Memories.ReadRelationshipAsync(personaId, CancellationToken.None);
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
