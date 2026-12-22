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
    /// <summary>目標の書き換えの記録を、根拠とペルソナの目標と一緒に残す口と、読み戻す口を確かめる。</summary>
    public sealed class GoalRevisionStoreTests
    {
        const string OldGoal = "星座を覚える";
        const string NewGoal = "月の満ち欠けを調べる";

        static readonly Guid PersonaId = new Guid("6a7b8c90-0000-4000-8000-000000000011");
        static readonly Guid OtherId = new Guid("6a7b8c90-0000-4000-8000-000000000012");

        TemporaryFolder folder;
        string databasePath;
        MemoryDatabase database;

        /// <summary>テストごとに、空のデータベースを開き、目標が「星座を覚える」のペルソナを保存する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            database = await OpenAsync();
            await database.Personas.SaveAsync(PersonaSamples.Create(PersonaId, currentGoal: OldGoal), CancellationToken.None);
        }

        /// <summary>データベースを閉じて、フォルダを消す。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await database.DisposeAsync();
            folder.Dispose();
        }

        /// <summary>
        /// 12 月 14 日の午前 4 時に、目標を、根拠の記憶 2 件で書き換えると、記録と、2 件の根拠のつながりが残り、
        /// ペルソナの目標が新しい目標になり、記憶は増えない。根拠の番号の重なりは 1 つにする。
        /// </summary>
        [Test]
        public async Task SaveAsync_Changed_WritesRevisionEvidenceAndGoal()
        {
            var later = await AddAsync(Observation(PersonaId, At(13, 20), "月を見た"));
            var earlier = await AddAsync(Observation(PersonaId, At(13, 9), "本を読み始めた"));

            var saved = await SaveAsync(Changed(At(14, 0), later.Seq), later.Seq, earlier.Seq, later.Seq);

            Assert.That(saved.Seq, Is.GreaterThan(0));
            Assert.That(Describe(await ReadLatestAsync(PersonaId)), Is.EqualTo(Describe(saved)));
            Assert.That((saved.PlanDate, saved.RevisedAt, saved.PreviousGoal, saved.Goal), Is.EqualTo((At(14, 0), At(14, 4), OldGoal, NewGoal)));
            Assert.That((await ReadEvidenceAsync(saved)).Select(memory => memory.Text), Is.EqualTo(new[] { "本を読み始めた", "月を見た" }));
            Assert.That((await FindPersonaAsync()).CurrentGoal, Is.EqualTo(NewGoal));
            Assert.That((await database.Memories.ReadAsync(PersonaId, CancellationToken.None)).Count, Is.EqualTo(2));
        }

        /// <summary>目標だけが変わり、ペルソナのほかの項目と、一覧の順番は変わらない。</summary>
        [Test]
        public async Task SaveAsync_Changed_KeepsOtherPersonaFields()
        {
            var before = await FindPersonaAsync();
            var evidence = await AddAsync(Observation(PersonaId, At(13, 20)));

            await SaveAsync(Changed(At(14, 0), evidence.Seq), evidence.Seq);

            var after = await FindPersonaAsync();
            Assert.That(
                (after.Name, after.Age, after.Gender, after.FirstPerson, after.InnateTraits, after.CurrentTraits, after.Lifestyle),
                Is.EqualTo((before.Name, before.Age, before.Gender, before.FirstPerson, before.InnateTraits, before.CurrentTraits, before.Lifestyle)));
            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT seq FROM personas")), Is.EqualTo(1));
        }

        /// <summary>書き換えたあと、データベースを閉じて開き直しても、ペルソナの目標は新しい目標で、記録と根拠のつながりが読める。</summary>
        [Test]
        public async Task SaveAsync_Reopen_ReadsRevisionEvidenceAndGoal()
        {
            var evidence = await AddAsync(Observation(PersonaId, At(13, 20), "月を見た"));
            var saved = await SaveAsync(Changed(At(14, 0), evidence.Seq), evidence.Seq);

            await database.DisposeAsync();
            database = await OpenAsync();

            Assert.That((await FindPersonaAsync()).CurrentGoal, Is.EqualTo(NewGoal));
            Assert.That(Describe(await ReadLatestAsync(PersonaId)), Is.EqualTo(Describe(saved)));
            Assert.That((await ReadEvidenceAsync(saved)).Select(memory => memory.Text), Is.EqualTo(new[] { "月を見た" }));
        }

        /// <summary>そのままにした記録は、根拠なしで残り、ペルソナは変わらない。</summary>
        [Test]
        public async Task SaveAsync_Kept_WritesRevisionOnly()
        {
            var kept = new GoalRevision(PersonaId, At(14, 0), At(14, 4), OldGoal, OldGoal, 5);

            var saved = await SaveAsync(kept);

            Assert.That(Describe(await ReadLatestAsync(PersonaId)), Is.EqualTo(Describe(saved)));
            Assert.That(await ReadEvidenceAsync(saved), Is.Empty);
            Assert.That((await FindPersonaAsync()).CurrentGoal, Is.EqualTo(OldGoal));
        }

        /// <summary>根拠のつながりを書けないと、記録もペルソナの目標も、書かれないまま残る。</summary>
        [Test]
        public async Task SaveAsync_EvidenceCannotBeWritten_WritesNothing()
        {
            var evidence = await AddAsync(Observation(PersonaId, At(13, 20)));
            await RefuseAsync("INSERT ON goal_revision_evidence");

            await AsyncAssert.ThrowsAsync<IOException>(async () => await SaveAsync(Changed(At(14, 0), evidence.Seq), evidence.Seq));

            await AssertNothingWrittenAsync();
        }

        /// <summary>ペルソナの目標を書けないと、記録も根拠も、書かれないまま残る。</summary>
        [Test]
        public async Task SaveAsync_GoalCannotBeWritten_WritesNothing()
        {
            var evidence = await AddAsync(Observation(PersonaId, At(13, 20)));
            await RefuseAsync("UPDATE ON personas");

            await AsyncAssert.ThrowsAsync<IOException>(async () => await SaveAsync(Changed(At(14, 0), evidence.Seq), evidence.Seq));

            await AssertNothingWrittenAsync();
        }

        /// <summary>ペルソナが保存されていないキャラクターの、書き換えた記録は、何も書かずに断る。</summary>
        [Test]
        public async Task SaveAsync_NoPersonaRow_WritesNothing()
        {
            var evidence = await AddAsync(Observation(OtherId, At(13, 20)));
            var revision = new GoalRevision(OtherId, At(14, 0), At(14, 4), OldGoal, NewGoal, evidence.Seq);

            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await SaveAsync(revision, evidence.Seq));

            Assert.That(await ReadLatestAsync(OtherId), Is.Null);
            await AssertNothingWrittenAsync();
        }

        /// <summary>同じ日の 2 つ目の記録は、何も書かずに失敗し、1 つ目の記録とペルソナの目標は残る。</summary>
        [Test]
        public async Task SaveAsync_SamePlanDateTwice_WritesNothing()
        {
            var evidence = await AddAsync(Observation(PersonaId, At(13, 20)));
            var first = await SaveAsync(Changed(At(14, 0), evidence.Seq), evidence.Seq);
            var second = new GoalRevision(PersonaId, At(14, 0), At(14, 5), NewGoal, "別の目標", evidence.Seq);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await SaveAsync(second, evidence.Seq));

            Assert.That(Describe(await ReadLatestAsync(PersonaId)), Is.EqualTo(Describe(first)));
            Assert.That((await FindPersonaAsync()).CurrentGoal, Is.EqualTo(NewGoal));
            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT count(*) FROM goal_revision_evidence")), Is.EqualTo(1));
        }

        /// <summary>
        /// 根拠のない書き換え、根拠のあるそのまま、ほかのキャラクターの記憶やない番号の根拠、ない記録と根拠は、何も書かずに、引数の誤りとして断る。
        /// </summary>
        [Test]
        public async Task SaveAsync_InvalidArguments_WriteNothing()
        {
            var mine = await AddAsync(Observation(PersonaId, At(13, 20)));
            var others = await AddAsync(Observation(OtherId, At(13, 20)));
            var changed = Changed(At(14, 0), mine.Seq);
            var kept = new GoalRevision(PersonaId, At(14, 0), At(14, 4), OldGoal, OldGoal, mine.Seq);

            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await SaveAsync(changed));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await SaveAsync(kept, mine.Seq));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await SaveAsync(changed, mine.Seq, others.Seq));
            await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await SaveAsync(changed, 999L));
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await database.GoalRevisions.SaveAsync(null, new[] { mine.Seq }, CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await database.GoalRevisions.SaveAsync(changed, null, CancellationToken.None));

            await AssertNothingWrittenAsync();
        }

        /// <summary>いちばん新しい記録は、番号のいちばん大きい記録である。ほかのキャラクターの記録は返さず、記録がなければ null を返す。</summary>
        [Test]
        public async Task ReadLatestAsync_ReturnsLargestSeqOfThatCharacter()
        {
            Assert.That(await ReadLatestAsync(PersonaId), Is.Null);

            await SaveAsync(new GoalRevision(PersonaId, At(15, 0), At(15, 4), OldGoal, OldGoal, 0));
            var latest = await SaveAsync(new GoalRevision(PersonaId, At(14, 0), At(16, 4), OldGoal, OldGoal, 3));
            await SaveAsync(new GoalRevision(OtherId, At(17, 0), At(17, 4), OldGoal, OldGoal, 9));

            Assert.That(Describe(await ReadLatestAsync(PersonaId)), Is.EqualTo(Describe(latest)));
        }

        /// <summary>根拠を読む頼みは、記録がないときと、まだ保存していないときに、引数の誤りとして断る。</summary>
        [Test]
        public async Task ReadEvidenceAsync_InvalidArguments_AreRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () => await ReadEvidenceAsync(null));
            await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await ReadEvidenceAsync(new GoalRevision(PersonaId, At(14, 0), At(14, 4), OldGoal, OldGoal, 0)));
        }

        /// <summary>メインスレッドの外からの頼みは断り、何も書かない。</summary>
        [Test]
        public async Task SaveAsync_OutsideMainThread_WritesNothing()
        {
            var evidence = await AddAsync(Observation(PersonaId, At(13, 20)));

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await SaveAsync(Changed(At(14, 0), evidence.Seq), evidence.Seq)));

            await AssertNothingWrittenAsync();
        }

        /// <summary>12 月 14 日の午前 4 時に、目標を新しい目標に書き換えた、まだ保存していない記録を作る。</summary>
        /// <param name="planDate">計画の日付。</param>
        /// <param name="memorySeq">材料を読んだ、記憶のいちばん大きい番号。</param>
        static GoalRevision Changed(DateTime planDate, long memorySeq)
        {
            return new GoalRevision(PersonaId, planDate, At(14, 4), OldGoal, NewGoal, memorySeq);
        }

        static (long, Guid, DateTime, DateTime, string, string, long) Describe(GoalRevision revision)
        {
            return (revision.Seq, revision.PersonaId, revision.PlanDate, revision.RevisedAt, revision.PreviousGoal, revision.Goal,
                revision.MemorySeq);
        }

        /// <summary>書き換えの記録も根拠もなく、ペルソナの目標が前のままであることを確かめる。</summary>
        async UniTask AssertNothingWrittenAsync()
        {
            Assert.That(await ReadLatestAsync(PersonaId), Is.Null);
            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT count(*) FROM goal_revisions")), Is.EqualTo(0));
            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT count(*) FROM goal_revision_evidence")), Is.EqualTo(0));
            Assert.That((await FindPersonaAsync()).CurrentGoal, Is.EqualTo(OldGoal));
        }

        UniTask<MemoryRecord> AddAsync(MemoryRecord memory)
        {
            return database.Memories.AddAsync(memory, CancellationToken.None);
        }

        UniTask<GoalRevision> SaveAsync(GoalRevision revision, params long[] evidence)
        {
            return database.GoalRevisions.SaveAsync(revision, evidence, CancellationToken.None);
        }

        UniTask<GoalRevision> ReadLatestAsync(Guid personaId)
        {
            return database.GoalRevisions.ReadLatestAsync(personaId, CancellationToken.None);
        }

        UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(GoalRevision revision)
        {
            return database.GoalRevisions.ReadEvidenceAsync(revision, CancellationToken.None);
        }

        UniTask<Persona> FindPersonaAsync()
        {
            return database.Personas.FindAsync(PersonaId, CancellationToken.None);
        }

        /// <summary>ほかのツールと同じように、別の接続から、渡した書き込みを断る仕掛けを作る。</summary>
        /// <param name="target">断る書き込み。「INSERT ON 表」か「UPDATE ON 表」の形にする。</param>
        UniTask RefuseAsync(string target)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(databasePath);
                connection.Execute($"CREATE TRIGGER refuse BEFORE {target} BEGIN SELECT RAISE(ABORT, 'refused'); END");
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
