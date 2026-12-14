using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>計画を保存して読み戻せることと、読めない計画を「ない」にしないことを確かめる。</summary>
    public sealed class DailyPlanStoreTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        TemporaryFolder folder;
        string databasePath;
        MemoryDatabase database;

        static DateTime Today => new DateTime(2026, 12, 13);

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

        /// <summary>日付、夜中にかかる予定、絵文字と改行が、開き直しても同じ値で戻る。</summary>
        [Test]
        public async Task SaveAsync_Plan_SurvivesReopen()
        {
            var plan = Create(
                PersonaId, (At(13, 9), "本を読む📚\n感想を書く"), (At(13, 23, 30), "It's \"late\"; --"), (At(14, 1), "眠る"));

            await SaveAsync(plan);
            await database.DisposeAsync();
            database = await OpenAsync();
            var loaded = await FindLatestAsync();

            Assert.That(loaded.PersonaId, Is.EqualTo(PersonaId));
            Assert.That(loaded.Date, Is.EqualTo(Today));
            Assert.That(ToPairs(loaded), Is.EqualTo(ToPairs(plan)));
        }

        /// <summary>同じ日の計画を保存すると、前の予定は 1 つも残らない。</summary>
        [Test]
        public async Task SaveAsync_SameDay_ReplacesEveryEntry()
        {
            var replacement = Create(PersonaId, (At(13, 10), "絵を描く"), (At(13, 20), "眠る"));
            await SaveAsync(Create(PersonaId, (At(13, 9), "本を読む"), (At(13, 12), "昼寝する"), (At(13, 18), "歌う")));

            await SaveAsync(replacement);

            Assert.That(ToPairs(await FindLatestAsync()), Is.EqualTo(ToPairs(replacement)));
        }

        /// <summary>置き換えが途中で失敗すると、エラーになり、前の計画がすべて残る。そのあとの保存はできる。</summary>
        [Test]
        public async Task SaveAsync_FailsMidway_KeepsPreviousPlan()
        {
            var previous = Create(PersonaId, (At(13, 9), "本を読む"), (At(13, 12), "昼寝する"));
            await SaveAsync(previous);
            await ExecuteAsync(@"CREATE TRIGGER refuse BEFORE INSERT ON plan_entries WHEN NEW.activity = '失敗する'
BEGIN SELECT RAISE(ABORT, 'refused'); END");

            await AsyncAssert.ThrowsAsync<IOException>(
                () => SaveAsync(Create(PersonaId, (At(13, 10), "絵を描く"), (At(13, 20), "失敗する"))));
            Assert.That(ToPairs(await FindLatestAsync()), Is.EqualTo(ToPairs(previous)));

            await SaveAsync(CreateReading(PersonaId, 13));
            Assert.That(ToPairs(await FindLatestAsync()), Is.EqualTo(ToPairs(CreateReading(PersonaId, 13))));
        }

        /// <summary>計画が 1 つもなければ、エラーではなく null になる。</summary>
        [Test]
        public async Task FindLatestAsync_NoPlan_ReturnsNull()
        {
            Assert.That(await FindLatestAsync(), Is.Null);
        }

        /// <summary>指定した日までの計画のうち、いちばん新しいものだけを返す。先の日付の計画は返さない。</summary>
        /// <param name="day">指定する、12 月の日。</param>
        /// <param name="expectedDay">返るはずの計画の、12 月の日。</param>
        [TestCase(14, 13)]
        [TestCase(13, 13)]
        [TestCase(12, 10)]
        public async Task FindLatestAsync_SeveralDays_ReturnsLatestUpToDate(int day, int expectedDay)
        {
            foreach (var saved in new[] { 13, 8, 20, 10 }) await SaveAsync(CreateReading(PersonaId, saved));

            var found = await database.DailyPlans.FindLatestAsync(PersonaId, At(day, 0), CancellationToken.None);

            Assert.That(found.Date, Is.EqualTo(At(expectedDay, 0)));
        }

        /// <summary>ほかのペルソナの計画は返さない。同じ日の計画を保存しても、互いに変わらない。</summary>
        [Test]
        public async Task FindLatestAsync_OtherPersona_IsNotMixed()
        {
            var otherId = Guid.NewGuid();
            await SaveAsync(CreateReading(otherId, 13));
            Assert.That(await FindLatestAsync(), Is.Null);

            await SaveAsync(Create(PersonaId, (At(13, 10), "絵を描く")));
            var other = await database.DailyPlans.FindLatestAsync(otherId, Today, CancellationToken.None);

            Assert.That(ToPairs(other), Is.EqualTo(ToPairs(CreateReading(otherId, 13))));
        }

        /// <summary>始まる時刻が読めない予定や、その日の外に始まる予定があると、読めなかったと分かるエラーになる。</summary>
        /// <param name="start">計画の予定として読めない、始まる時刻。</param>
        [TestCase("昼ごろ")]
        [TestCase("2026-12-13T09:00:30")]
        [TestCase("2026-12-20T09:00")]
        public async Task FindLatestAsync_BrokenStartInRow_Fails(string start)
        {
            await SaveAsync(CreateReading(PersonaId, 13));
            await ExecuteAsync("UPDATE plan_entries SET start = ?", start);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await FindLatestAsync());
        }

        /// <summary>null の計画は断る。</summary>
        [Test]
        public async Task SaveAsync_Null_IsRejected()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(() => SaveAsync(null));
        }

        /// <summary>メインスレッドの外からの呼び出しは断り、保存もしない。</summary>
        [Test]
        public async Task AnyCall_OutsideMainThread_IsRefused()
        {
            var plan = CreateReading(PersonaId, 13);

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(() => SaveAsync(plan)));
            await UniTask.RunOnThreadPool(
                () => AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await FindLatestAsync()));

            Assert.That(await FindLatestAsync(), Is.Null);
        }

        /// <summary>取り消し済みなら、取り消しとして終わり、保存もしない。</summary>
        [Test]
        public async Task AnyCall_AlreadyCanceled_EndsAsCanceled()
        {
            var canceled = new CancellationToken(true);

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                () => database.DailyPlans.SaveAsync(CreateReading(PersonaId, 13), canceled));
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await database.DailyPlans.FindLatestAsync(PersonaId, Today, canceled));

            Assert.That(await FindLatestAsync(), Is.Null);
        }

        /// <summary>データベースを閉じたあとの呼び出しは断る。</summary>
        [Test]
        public async Task AnyCall_AfterDispose_IsRefused()
        {
            await database.DisposeAsync();

            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => SaveAsync(CreateReading(PersonaId, 13)));
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(async () => await FindLatestAsync());
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }

        UniTask SaveAsync(DailyPlan plan)
        {
            return database.DailyPlans.SaveAsync(plan, CancellationToken.None);
        }

        UniTask<DailyPlan> FindLatestAsync()
        {
            return database.DailyPlans.FindLatestAsync(PersonaId, Today, CancellationToken.None);
        }

        /// <summary>ほかのツールと同じように、別の接続から SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。値を入れる所は「?」にする。</param>
        /// <param name="arguments">「?」に入れる値。</param>
        UniTask ExecuteAsync(string sql, params object[] arguments)
        {
            return UniTask.RunOnThreadPool(() =>
            {
                using var connection = new SQLiteConnection(databasePath);
                connection.Execute(sql, arguments);
            });
        }
    }
}
