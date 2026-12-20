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
using static Hmcs.Memory.Tests.Editor.MemorySamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>版 4 のデータベースを、ペルソナ、計画、発言、記録を残したまま今の版にし、そのときある発言を記憶にしないことを確かめる。</summary>
    public sealed class MemoryDatabaseVersion4MigrationTests
    {
        /// <summary>版 4 の表。版 4 のときのコードを写したものなので、今のコードに合わせて変えない。</summary>
        const string CreateVersion4Personas = @"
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

        const string CreateVersion4PlanEntries = @"
CREATE TABLE plan_entries (
  persona_id TEXT NOT NULL,
  plan_date  TEXT NOT NULL,
  start      TEXT NOT NULL,
  activity   TEXT NOT NULL CHECK (trim(activity) <> ''),
  PRIMARY KEY (persona_id, plan_date, start)
) STRICT, WITHOUT ROWID";

        const string CreateVersion4ChatUtterances = @"
CREATE TABLE chat_utterances (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  speaker    TEXT    NOT NULL CHECK (speaker IN ('user', 'character')),
  time       TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> '')
) STRICT";

        const string CreateVersion4ChatUtterancesIndex =
            "CREATE INDEX chat_utterances_by_persona ON chat_utterances (persona_id, seq)";

        const string CreateVersion4ActivityRecords = @"
CREATE TABLE activity_records (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  time       TEXT    NOT NULL,
  kind       TEXT    NOT NULL CHECK (trim(kind) <> ''),
  tone       TEXT    NOT NULL CHECK (tone IN ('normal', 'quiet', 'failed')),
  summary    TEXT    NOT NULL CHECK (trim(summary) <> ''),
  note       TEXT    NOT NULL
) STRICT";

        const string CreateVersion4ActivityRecordsIndex =
            "CREATE INDEX activity_records_by_persona ON activity_records (persona_id, time, seq)";

        const string CreateVersion4ActivityRecordDetails = @"
CREATE TABLE activity_record_details (
  record_seq INTEGER NOT NULL REFERENCES activity_records (seq),
  position   INTEGER NOT NULL,
  label      TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> ''),
  PRIMARY KEY (record_seq, position)
) STRICT, WITHOUT ROWID";

        const string InsertVersion4Persona = @"
INSERT INTO personas
  (id, name, age, gender, first_person, innate_traits, current_traits, lifestyle, current_goal)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)";

        const string InsertVersion4PlanEntry =
            "INSERT INTO plan_entries (persona_id, plan_date, start, activity) VALUES (?, ?, ?, ?)";

        const string InsertVersion4Utterance =
            "INSERT INTO chat_utterances (persona_id, speaker, time, text) VALUES (?, ?, ?, ?)";

        const string InsertVersion4Record =
            "INSERT INTO activity_records (persona_id, time, kind, tone, summary, note) VALUES (?, ?, ?, ?, ?, ?)";

        const string InsertVersion4Detail =
            "INSERT INTO activity_record_details (record_seq, position, label, text) VALUES (?, ?, ?, ?)";

        static readonly Guid PersonaId = new Guid("f0000000-0000-0000-0000-000000000001");
        static readonly Guid OtherId = new Guid("f0000000-0000-0000-0000-000000000002");

        TemporaryFolder folder;
        string databasePath;

        /// <summary>テストごとに、ペルソナ 1 体と、その計画、発言、記録と、ほかのキャラクターの発言が入った版 4 のファイルを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            await UniTask.RunOnThreadPool(CreateVersion4File);
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>版 4 のファイルを開くと、今の版になり、ペルソナ、計画、発言、記録が同じ値で残り、記憶も足して読める。</summary>
        [Test]
        public async Task OpenAsync_Version4_KeepsEverythingAndAcceptsMemories()
        {
            await using (var database = await OpenAsync())
            {
                var persona = (await database.Personas.ListAsync(CancellationToken.None)).Single();
                Assert.That(
                    (persona.Id, persona.Name, persona.Age, persona.Gender, persona.FirstPerson),
                    Is.EqualTo((PersonaId, "ミナ", (int?)20, PersonaGender.Female, "わたし")));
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

                var records = await database.ActivityLog.ReadAsync(
                    PersonaId, DailyPlanSamples.At(13, 4), DailyPlanSamples.At(14, 4), CancellationToken.None);
                Assert.That(ActivitySamples.ToTuples(records), Is.EqualTo(ActivitySamples.ToTuples(new[]
                {
                    Record(PersonaId, DailyPlanSamples.At(13, 9), "開始: 本を読む", note: "", details: ("理由", "約束をした"))
                })));

                var memory = Observation(PersonaId, DailyPlanSamples.At(13, 11), "星座の本を開く");
                await database.Memories.AddAsync(memory, CancellationToken.None);
                Assert.That(
                    MemorySamples.ToTuples(await database.Memories.ReadAsync(PersonaId, CancellationToken.None)),
                    Is.EqualTo(MemorySamples.ToTuples(new[] { memory })));
            }

            Assert.That(await UniTask.RunOnThreadPool(ReadVersion), Is.EqualTo(7));
        }

        /// <summary>引き継いだときにあった発言は、どのキャラクターのものも、まだ記憶にしていない発言として読まれない。そのあとの発言は読まれる。</summary>
        [Test]
        public async Task OpenAsync_Version4_TreatsExistingUtterancesAsSummarized()
        {
            await using var database = await OpenAsync();

            Assert.That(await database.Memories.ReadUnsummarizedUtterancesAsync(PersonaId, CancellationToken.None), Is.Empty);
            Assert.That(await database.Memories.ReadUnsummarizedUtterancesAsync(OtherId, CancellationToken.None), Is.Empty);

            await database.ChatHistory.AppendAsync(User(PersonaId, "ただいま", AtSecond(16, 9, 0, 0)), CancellationToken.None);
            var after = await database.Memories.ReadUnsummarizedUtterancesAsync(PersonaId, CancellationToken.None);
            Assert.That(after.Select(item => item.Utterance.Text), Is.EqualTo(new[] { "ただいま" }));
        }

        /// <summary>引き継いだデータベースには、会話の区切りの表があり、区切りは 1 つもない。起動のときの区切りも、引き継いだ発言には入らない。</summary>
        [Test]
        public async Task OpenAsync_Version4_StartsWithoutConversationEnds()
        {
            await using (var database = await OpenAsync())
            {
                await database.Memories.EndOpenConversationAsync(PersonaId, CancellationToken.None);
                await database.Memories.EndOpenConversationAsync(OtherId, CancellationToken.None);
            }

            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("SELECT count(*) FROM conversation_ends")), Is.Zero);
        }

        /// <summary>版 5 への引き継ぎに失敗したら、開けないと分かるエラーにし、ファイルを変えず、占有もしない。</summary>
        /// <param name="tableName">ほかのツールが、先に同じ名前で作っていた表。</param>
        [TestCase("memories")]
        [TestCase("memory_chat_marks")]
        [TestCase("conversation_ends")]
        public async Task OpenAsync_MigrationToVersion5Fails_LeavesFileUnchanged(string tableName)
        {
            await UniTask.RunOnThreadPool(() => Execute($"CREATE TABLE {tableName} (memo TEXT)"));
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await OpenAsync());

            var movedPath = folder.File("moved.db");
            Assert.DoesNotThrow(() => File.Move(databasePath, movedPath), "ファイルが占有されたままです。");
            Assert.That(File.ReadAllBytes(movedPath), Is.EqualTo(before));
        }

        void CreateVersion4File()
        {
            CreateVersion4Tables();
            var personaId = PersonaId.ToString("D");
            Execute(InsertVersion4Persona, personaId, "ミナ", 20, "female", "わたし", "物静か", "星に興味がある", "8時に起きる", "星座を覚える🌟");
            Execute(InsertVersion4PlanEntry, personaId, "2026-12-13", "2026-12-13T09:00", "本を読む📚");
            Execute(InsertVersion4PlanEntry, personaId, "2026-12-13", "2026-12-14T01:00", "眠る");
            Execute(InsertVersion4Utterance, personaId, "user", "2026-12-13T10:00:05", "おはよう🌟");
            Execute(InsertVersion4Utterance, OtherId.ToString("D"), "user", "2026-12-13T10:00:07", "ほかの人への発言");
            Execute(InsertVersion4Utterance, personaId, "character", "2026-12-13T10:00:09", "おはよう。");
            Execute(InsertVersion4Record, personaId, "2026-12-13T09:00:00", "action", "normal", "開始: 本を読む", "");
            Execute(InsertVersion4Detail, 1, 0, "理由", "約束をした");
            Execute("PRAGMA user_version = 4");
        }

        void CreateVersion4Tables()
        {
            Execute(CreateVersion4Personas);
            Execute(CreateVersion4PlanEntries);
            Execute(CreateVersion4ChatUtterances);
            Execute(CreateVersion4ChatUtterancesIndex);
            Execute(CreateVersion4ActivityRecords);
            Execute(CreateVersion4ActivityRecordsIndex);
            Execute(CreateVersion4ActivityRecordDetails);
        }

        int ReadVersion()
        {
            return ReadScalar("PRAGMA user_version");
        }

        /// <summary>ほかのツールと同じように、別の接続から、整数を 1 つ返す SQL を実行する。</summary>
        /// <param name="sql">実行する SQL。</param>
        int ReadScalar(string sql)
        {
            using var connection = new SQLiteConnection(databasePath);
            return connection.ExecuteScalar<int>(sql);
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
