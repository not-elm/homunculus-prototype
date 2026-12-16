using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>記録を足して、起きた順に読み戻せることと、読めない記録を「ない」にしないことを確かめる。</summary>
    public sealed class ActivityLogStoreTests
    {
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

        /// <summary>足した記録が、起きた時刻の順に、足したときと同じ値で返る。</summary>
        [Test]
        public async Task AppendAsync_ThreeRecords_AreReadBackInTimeOrder()
        {
            var records = new[]
            {
                Record(PersonaId, At(16, 9), "星座の本を開く🌟", note: "終えた・40 分"),
                Record(PersonaId, At(16, 10), "It's \"fine\"; --", tone: ActivityTone.Failed, note: "失敗した"),
                Record(PersonaId, At(16, 11), "計画を作り直せなかった", ActivityKinds.Plan, ActivityTone.Quiet, "")
            };

            foreach (var record in records) await AppendAsync(record);

            Assert.That(ToTuples(await ReadDayAsync(16)), Is.EqualTo(ToTuples(records)));
        }

        /// <summary>遅れて足した、前の時刻の記録は、前に返る。</summary>
        [Test]
        public async Task AppendAsync_EarlierTimeAppendedLater_IsReadFirst()
        {
            await AppendAsync(Record(PersonaId, At(16, 12, 45), "計画を作り直した"));
            await AppendAsync(Record(PersonaId, At(16, 12, 25), "パスタをゆでる"));

            Assert.That(await ReadSummariesAsync(16), Is.EqualTo(new[] { "パスタをゆでる", "計画を作り直した" }));
        }

        /// <summary>起きた時刻が同じ記録は、足した順に返る。</summary>
        [Test]
        public async Task AppendAsync_SameTime_KeepsAppendOrder()
        {
            foreach (var summary in new[] { "3", "1", "2" }) await AppendAsync(Record(PersonaId, At(16, 9), summary));

            Assert.That(await ReadSummariesAsync(16), Is.EqualTo(new[] { "3", "1", "2" }));
        }

        /// <summary>範囲の外の記録は返らない。範囲の始まりの時刻は入り、終わりの時刻は入らない。</summary>
        [Test]
        public async Task ReadAsync_Range_ExcludesRecordsOutside()
        {
            await AppendAsync(Record(PersonaId, At(15, 22), "前の日の夜"));
            await AppendAsync(Record(PersonaId, At(16, 3, 59).AddSeconds(59), "午前 4 時の前"));
            await AppendAsync(Record(PersonaId, At(16, 4), "午前 4 時"));
            await AppendAsync(Record(PersonaId, At(16, 9), "朝"));
            await AppendAsync(Record(PersonaId, At(17, 3, 59).AddSeconds(59), "次の午前 4 時の前"));
            await AppendAsync(Record(PersonaId, At(17, 4), "次の午前 4 時"));

            Assert.That(await ReadSummariesAsync(16), Is.EqualTo(new[] { "午前 4 時", "朝", "次の午前 4 時の前" }));
        }

        /// <summary>ほかのキャラクターの記録は返らない。</summary>
        [Test]
        public async Task ReadAsync_OtherPersona_IsNotReturned()
        {
            await AppendAsync(Record(PersonaId, At(16, 9), "本を読む", details: ("09:00", "自分の中身")));
            await AppendAsync(Record(OtherId, At(16, 9), "絵を描く", details: ("09:00", "ほかの中身")));

            var records = await ReadDayAsync(16);

            Assert.That(records.Select(record => record.Summary), Is.EqualTo(new[] { "本を読む" }));
            Assert.That(ToText(records[0].Details), Is.EqualTo("09:00=自分の中身"));
        }

        /// <summary>詳しい中身は、同じ見出しと文で、同じ順に返る。見出しのない組も残る。</summary>
        [Test]
        public async Task AppendAsync_Details_KeepOrderAndValues()
        {
            await AppendAsync(Record(PersonaId, At(16, 9), "先の記録", details: ("09:00", "本を読む")));
            await AppendAsync(Record(
                PersonaId, At(16, 12, 45), "計画を作り直した", ActivityKinds.Plan, ActivityTone.Normal, "会話から",
                ("理由", "16 時に一緒に絵を描く約束をした"), ("", "見出しのない文"), ("16:00", "一緒に絵を描く🎨"), ("15:00", "近所を散歩する")));
            await AppendAsync(Record(PersonaId, At(16, 13), "中身のない記録"));

            var records = await ReadDayAsync(16);

            Assert.That(records.Select(record => ToText(record.Details)), Is.EqualTo(new[]
            {
                "09:00=本を読む",
                "理由=16 時に一緒に絵を描く約束をした|=見出しのない文|16:00=一緒に絵を描く🎨|15:00=近所を散歩する",
                ""
            }));
        }

        /// <summary>足した記録は、保存先を閉じて開き直しても残っている。</summary>
        [Test]
        public async Task AppendAsync_Records_SurviveReopen()
        {
            var record = Record(PersonaId, At(16, 9).AddSeconds(7), "本を読む", details: ("理由", "約束をした"));
            await AppendAsync(record);

            await database.DisposeAsync();
            database = await OpenAsync();

            Assert.That(ToTuples(await ReadDayAsync(16)), Is.EqualTo(ToTuples(new[] { record })));
        }

        /// <summary>アプリがまだ使っていない種類の記録も、同じ値で返る。</summary>
        [Test]
        public async Task AppendAsync_UnusedKind_IsKept()
        {
            var record = Record(PersonaId, At(16, 23), "今日を振り返った", "reflection");
            await AppendAsync(record);

            Assert.That(ToTuples(await ReadDayAsync(16)), Is.EqualTo(ToTuples(new[] { record })));
        }

        /// <summary>行動が書いた文の記録は、種類が <c>action-note</c> のまま、同じ値で返る。</summary>
        [Test]
        public async Task AppendAsync_ActionNoteKind_IsKept()
        {
            var record = Record(PersonaId, At(16, 9, 10), "疑問「星座の数」を調べた", ActivityKinds.ActionNote);
            await AppendAsync(record);

            var records = await ReadDayAsync(16);

            Assert.That(ToTuples(records), Is.EqualTo(ToTuples(new[] { record })));
            Assert.That(records.Single().Kind, Is.EqualTo("action-note"));
        }

        /// <summary>読むときは、種類で絞らない。</summary>
        [Test]
        public async Task ReadAsync_MixedKinds_ReturnsAll()
        {
            await AppendAsync(Record(PersonaId, At(16, 9), "本を読む", ActivityKinds.Action));
            await AppendAsync(Record(PersonaId, At(16, 10), "計画を作り直した", ActivityKinds.Plan));
            await AppendAsync(Record(PersonaId, At(16, 11), "今日を振り返った", "reflection"));

            var records = await ReadDayAsync(16);

            Assert.That(records.Select(record => record.Kind), Is.EqualTo(new[] { "action", "plan", "reflection" }));
        }

        /// <summary>3 つの調子は、どれも同じ値で返る。</summary>
        /// <param name="tone">保存する調子。</param>
        [TestCase(ActivityTone.Normal)]
        [TestCase(ActivityTone.Quiet)]
        [TestCase(ActivityTone.Failed)]
        public async Task AppendAsync_EveryTone_IsKept(ActivityTone tone)
        {
            await AppendAsync(Record(PersonaId, At(16, 9), tone: tone));

            Assert.That((await ReadDayAsync(16)).Single().Tone, Is.EqualTo(tone));
        }

        /// <summary>記録が 1 つもなければ、空の一覧が返る。</summary>
        [Test]
        public async Task ReadAsync_NoRecord_ReturnsEmpty()
        {
            Assert.That(await ReadDayAsync(16), Is.Empty);
        }

        /// <summary>記録のない頼みは断る。</summary>
        [Test]
        public async Task AppendAsync_Null_IsRejected()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(async () => await AppendAsync(null));
        }

        /// <summary>詳しい中身を足せなければ、記録そのものも足されない。</summary>
        [Test]
        public async Task AppendAsync_DetailCannotBeSaved_SavesNothing()
        {
            await ExecuteAsync(
                "CREATE TRIGGER refuse BEFORE INSERT ON activity_record_details BEGIN SELECT RAISE(ABORT, 'refused'); END");

            await AsyncAssert.ThrowsAsync<IOException>(
                async () => await AppendAsync(Record(PersonaId, At(16, 9), details: ("09:00", "本を読む"))));

            Assert.That(await ReadDayAsync(16), Is.Empty);
        }

        /// <summary>ほかのツールで書き換えられて読めない記録は、ないことにせず、読めなかったと知らせる。</summary>
        /// <param name="sql">記録を、決まりに合わない値に書き換える SQL。</param>
        [TestCase("UPDATE activity_records SET time = '2026-12-16T09時ごろ'")]
        [TestCase("UPDATE activity_records SET kind = 'Plan Made'")]
        [TestCase("UPDATE activity_records SET summary = ' '")]
        [TestCase("UPDATE activity_records SET tone = 'loud'")]
        [TestCase("UPDATE activity_record_details SET text = ' '")]
        public async Task ReadAsync_RowAgainstRule_Fails(string sql)
        {
            await AppendAsync(Record(PersonaId, At(16, 9), details: ("09:00", "本を読む")));
            await ExecuteAsync(sql);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await ReadDayAsync(16));
        }

        /// <summary>メインスレッドの外からの頼みは断り、何も足さない。</summary>
        [Test]
        public async Task AppendAsync_OutsideMainThread_SavesNothing()
        {
            var record = Record(PersonaId, At(16, 9));

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await AppendAsync(record)));

            Assert.That(await ReadDayAsync(16), Is.Empty);
        }

        UniTask AppendAsync(ActivityRecord record)
        {
            return database.ActivityLog.AppendAsync(record, CancellationToken.None);
        }

        /// <summary>12 月の、その日の午前 4 時から次の午前 4 時までの記録を読む。</summary>
        /// <param name="day">12 月の日。</param>
        UniTask<IReadOnlyList<ActivityRecord>> ReadDayAsync(int day)
        {
            return database.ActivityLog.ReadAsync(PersonaId, At(day, 4), At(day + 1, 4), CancellationToken.None);
        }

        async UniTask<string[]> ReadSummariesAsync(int day)
        {
            return (await ReadDayAsync(day)).Select(record => record.Summary).ToArray();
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
