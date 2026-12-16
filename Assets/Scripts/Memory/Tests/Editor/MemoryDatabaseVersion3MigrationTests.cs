using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;
using static Hmcs.Memory.Tests.Editor.ChatSamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>版 3 のデータベースを、ペルソナと計画と発言を残したまま今の版にすることを確かめる。</summary>
    public sealed class MemoryDatabaseVersion3MigrationTests
    {
        /// <summary>版 3 の表。版 3 のときのコードを写したものなので、今のコードに合わせて変えない。</summary>
        const string CreateVersion3Personas = @"
CREATE TABLE personas (
  seq            INTEGER PRIMARY KEY,
  id             TEXT    NOT NULL UNIQUE,
  name           TEXT    NOT NULL CHECK (trim(name) <> ''),
  age            INTEGER CHECK (age >= 0),
  gender         TEXT    NOT NULL CHECK (gender IN ('male', 'female', 'neither', 'unknown')),
  first_person   TEXT    NOT NULL CHECK (trim(first_person) <> ''),
  innate_traits  TEXT    NOT NULL,
  current_traits TEXT    NOT NULL,
  lifestyle      TEXT    NOT NULL,
  current_goal   TEXT    NOT NULL
) STRICT";

        const string CreateVersion3PlanEntries = @"
CREATE TABLE plan_entries (
  persona_id TEXT NOT NULL,
  plan_date  TEXT NOT NULL,
  start      TEXT NOT NULL,
  activity   TEXT NOT NULL CHECK (trim(activity) <> ''),
  PRIMARY KEY (persona_id, plan_date, start)
) STRICT, WITHOUT ROWID";

        const string CreateVersion3ChatUtterances = @"
CREATE TABLE chat_utterances (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  speaker    TEXT    NOT NULL CHECK (speaker IN ('user', 'character')),
  time       TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> '')
) STRICT";

        const string CreateVersion3ChatUtterancesIndex =
            "CREATE INDEX chat_utterances_by_persona ON chat_utterances (persona_id, seq)";

        const string InsertVersion3Persona = @"
INSERT INTO personas
  (id, name, age, gender, first_person, innate_traits, current_traits, lifestyle, current_goal)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)";

        const string InsertVersion3PlanEntry =
            "INSERT INTO plan_entries (persona_id, plan_date, start, activity) VALUES (?, ?, ?, ?)";

        const string InsertVersion3Utterance =
            "INSERT INTO chat_utterances (persona_id, speaker, time, text) VALUES (?, ?, ?, ?)";

        static readonly Guid PersonaId = new Guid("f0000000-0000-0000-0000-000000000001");

        TemporaryFolder folder;
        string databasePath;

        /// <summary>テストごとに、ペルソナ 1 体と、その計画と発言が入った版 3 のファイルを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            await UniTask.RunOnThreadPool(CreateVersion3File);
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>版 3 のファイルを開くと、版 4 になり、ペルソナ、計画、発言が同じ値で残り、記録も足して読める。</summary>
        [Test]
        public async Task OpenAsync_Version3_KeepsEverythingAndAcceptsRecords()
        {
            var record = Record(PersonaId, DailyPlanSamples.At(13, 9), "本を読む", details: ("理由", "約束をした"));
            await using (var database = await OpenAsync())
            {
                var persona = (await database.Personas.ListAsync(CancellationToken.None)).Single();
                Assert.That(persona.Id, Is.EqualTo(PersonaId));
                Assert.That(
                    (persona.Name, persona.Age, persona.Gender, persona.FirstPerson),
                    Is.EqualTo(("ミナ", (int?)20, PersonaGender.Female, "わたし")));
                Assert.That(
                    (persona.InnateTraits, persona.CurrentTraits, persona.Lifestyle, persona.CurrentGoal),
                    Is.EqualTo(("物静か", "星に興味がある", "8時に起きる", "星座を覚える🌟")));

                var plan = await database.DailyPlans.FindLatestAsync(PersonaId, new DateTime(2026, 12, 13), CancellationToken.None);
                Assert.That(DailyPlanSamples.ToPairs(plan), Is.EqualTo(new[]
                {
                    (DailyPlanSamples.At(13, 9), "本を読む📚"), (DailyPlanSamples.At(14, 1), "眠る")
                }));

                var utterances = await database.ChatHistory.ReadLatestAsync(PersonaId, 10, CancellationToken.None);
                Assert.That(ToTuples(utterances), Is.EqualTo(ToTuples(new[]
                {
                    User(PersonaId, "おはよう🌟", AtSecond(13, 10, 0, 5)), Character(PersonaId, "おはよう。", AtSecond(13, 10, 0, 9))
                })));

                await database.ActivityLog.AppendAsync(record, CancellationToken.None);
                var records = await database.ActivityLog.ReadAsync(
                    PersonaId, DailyPlanSamples.At(13, 4), DailyPlanSamples.At(14, 4), CancellationToken.None);
                Assert.That(ToTuples(records), Is.EqualTo(ToTuples(new[] { record })));
            }

            Assert.That(await UniTask.RunOnThreadPool(ReadVersion), Is.EqualTo(4));
        }

        /// <summary>版 4 への引き継ぎに失敗したら、開けないと分かるエラーにし、ファイルを変えず、占有もしない。</summary>
        /// <param name="tableName">ほかのツールが、先に同じ名前で作っていた表。</param>
        [TestCase("activity_records")]
        [TestCase("activity_record_details")]
        public async Task OpenAsync_MigrationToVersion4Fails_LeavesFileUnchanged(string tableName)
        {
            await UniTask.RunOnThreadPool(() => Execute($"CREATE TABLE {tableName} (memo TEXT)"));
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await OpenAsync());

            var movedPath = folder.File("moved.db");
            Assert.DoesNotThrow(() => File.Move(databasePath, movedPath), "ファイルが占有されたままです。");
            Assert.That(File.ReadAllBytes(movedPath), Is.EqualTo(before));
        }

        void CreateVersion3File()
        {
            Execute(CreateVersion3Personas);
            Execute(CreateVersion3PlanEntries);
            Execute(CreateVersion3ChatUtterances);
            Execute(CreateVersion3ChatUtterancesIndex);
            Execute(
                InsertVersion3Persona,
                PersonaId.ToString("D"), "ミナ", 20, "female", "わたし", "物静か", "星に興味がある", "8時に起きる", "星座を覚える🌟");
            Execute(InsertVersion3PlanEntry, PersonaId.ToString("D"), "2026-12-13", "2026-12-13T09:00", "本を読む📚");
            Execute(InsertVersion3PlanEntry, PersonaId.ToString("D"), "2026-12-13", "2026-12-14T01:00", "眠る");
            Execute(InsertVersion3Utterance, PersonaId.ToString("D"), "user", "2026-12-13T10:00:05", "おはよう🌟");
            Execute(InsertVersion3Utterance, PersonaId.ToString("D"), "character", "2026-12-13T10:00:09", "おはよう。");
            Execute("PRAGMA user_version = 3");
        }

        int ReadVersion()
        {
            using var connection = new SQLiteConnection(databasePath);
            return connection.ExecuteScalar<int>("PRAGMA user_version");
        }

        void Execute(string sql, params object[] arguments)
        {
            using var connection = new SQLiteConnection(databasePath);
            connection.Execute(sql, arguments);
        }

        async UniTask<MemoryDatabase> OpenAsync()
        {
            return await MemoryDatabase.OpenAsync(databasePath, CancellationToken.None);
        }
    }
}
