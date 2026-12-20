using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Memory.Sqlite;
using Hmcs.Remembering;
using NUnit.Framework;
using SQLite;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>版 5 のデータベースを、保存されているものを残したまま今の版にし、関係のまとめを保存できるようにすることを確かめる。</summary>
    public sealed class MemoryDatabaseVersion5MigrationTests
    {
        /// <summary>版 5 の表。版 5 のときのコードを写したものなので、今のコードに合わせて変えない。</summary>
        const string CreateVersion5Personas = @"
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

        const string CreateVersion5PlanEntries = @"
CREATE TABLE plan_entries (
  persona_id TEXT NOT NULL,
  plan_date  TEXT NOT NULL,
  start      TEXT NOT NULL,
  activity   TEXT NOT NULL CHECK (trim(activity) <> ''),
  PRIMARY KEY (persona_id, plan_date, start)
) STRICT, WITHOUT ROWID";

        const string CreateVersion5ChatUtterances = @"
CREATE TABLE chat_utterances (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  speaker    TEXT    NOT NULL CHECK (speaker IN ('user', 'character')),
  time       TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> '')
) STRICT";

        const string CreateVersion5ChatUtterancesIndex =
            "CREATE INDEX chat_utterances_by_persona ON chat_utterances (persona_id, seq)";

        const string CreateVersion5ActivityRecords = @"
CREATE TABLE activity_records (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  time       TEXT    NOT NULL,
  kind       TEXT    NOT NULL CHECK (trim(kind) <> ''),
  tone       TEXT    NOT NULL CHECK (tone IN ('normal', 'quiet', 'failed')),
  summary    TEXT    NOT NULL CHECK (trim(summary) <> ''),
  note       TEXT    NOT NULL
) STRICT";

        const string CreateVersion5ActivityRecordsIndex =
            "CREATE INDEX activity_records_by_persona ON activity_records (persona_id, time, seq)";

        const string CreateVersion5ActivityRecordDetails = @"
CREATE TABLE activity_record_details (
  record_seq INTEGER NOT NULL REFERENCES activity_records (seq),
  position   INTEGER NOT NULL,
  label      TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> ''),
  PRIMARY KEY (record_seq, position)
) STRICT, WITHOUT ROWID";

        const string CreateVersion5Memories = @"
CREATE TABLE memories (
  seq                 INTEGER PRIMARY KEY,
  persona_id          TEXT    NOT NULL,
  kind                TEXT    NOT NULL CHECK (kind IN ('observation', 'thought', 'reflection')),
  source              TEXT    NOT NULL CHECK (source IN ('action', 'conversation')),
  text                TEXT    NOT NULL CHECK (trim(text) <> ''),
  created             TEXT    NOT NULL,
  last_used           TEXT    NOT NULL,
  importance          INTEGER CHECK (importance BETWEEN 1 AND 10),
  embedding           BLOB,
  embedding_model     TEXT,
  first_utterance_seq INTEGER,
  last_utterance_seq  INTEGER,
  CHECK ((embedding IS NULL) = (embedding_model IS NULL)),
  CHECK ((first_utterance_seq IS NULL) = (last_utterance_seq IS NULL))
) STRICT";

        const string CreateVersion5MemoriesIndex = "CREATE INDEX memories_by_persona ON memories (persona_id, created, seq)";

        const string CreateVersion5MemoryChatMarks = @"
CREATE TABLE memory_chat_marks (
  persona_id          TEXT    PRIMARY KEY,
  last_summarized_seq INTEGER NOT NULL
) STRICT, WITHOUT ROWID";

        const string CreateVersion5ConversationEnds = @"
CREATE TABLE conversation_ends (
  persona_id    TEXT    NOT NULL,
  utterance_seq INTEGER NOT NULL,
  PRIMARY KEY (persona_id, utterance_seq)
) STRICT, WITHOUT ROWID";

        const string InsertVersion5Persona = @"
INSERT INTO personas
  (id, name, age, gender, first_person, innate_traits, current_traits, lifestyle, current_goal)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)";

        const string InsertVersion5PlanEntry =
            "INSERT INTO plan_entries (persona_id, plan_date, start, activity) VALUES (?, ?, ?, ?)";

        const string InsertVersion5Utterance =
            "INSERT INTO chat_utterances (persona_id, speaker, time, text) VALUES (?, ?, ?, ?)";

        const string InsertVersion5Record =
            "INSERT INTO activity_records (persona_id, time, kind, tone, summary, note) VALUES (?, ?, ?, ?, ?, ?)";

        const string InsertVersion5Detail =
            "INSERT INTO activity_record_details (record_seq, position, label, text) VALUES (?, ?, ?, ?)";

        /// <summary>会話の記憶。重要度と、2 つの数値 1 と 2 の埋め込みが付いている。</summary>
        const string InsertVersion5ConversationMemory = @"
INSERT INTO memories
  (persona_id, kind, source, text, created, last_used, importance, embedding, embedding_model,
   first_utterance_seq, last_utterance_seq)
VALUES (?, 'observation', 'conversation', '利用者と朝のあいさつをした。🌟', '2026-12-13T10:05:00', '2026-12-13T10:05:00', 6,
  x'0000803F00000040', 'text-embedding-3-small', 1, 2)";

        const string InsertVersion5ActionMemory = @"
INSERT INTO memories (persona_id, kind, source, text, created, last_used)
VALUES (?, 'observation', 'action', '本を読み始めた', '2026-12-13T09:00:00', '2026-12-13T09:00:00')";

        const string InsertVersion5Mark = "INSERT INTO memory_chat_marks (persona_id, last_summarized_seq) VALUES (?, 2)";

        const string InsertVersion5End = "INSERT INTO conversation_ends (persona_id, utterance_seq) VALUES (?, ?)";

        const string EmbeddingModel = "text-embedding-3-small";

        static readonly Guid PersonaId = new Guid("f0000000-0000-0000-0000-000000000005");

        TemporaryFolder folder;
        string databasePath;

        /// <summary>テストごとに、ペルソナ 1 体と、その計画、発言、記録、記憶、会話の区切りが入った版 5 のファイルを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            await UniTask.RunOnThreadPool(CreateVersion5File);
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>版 5 のファイルを開くと、今の版になり、ペルソナ、計画、発言、記録が同じ値で残る。</summary>
        [Test]
        public async Task OpenAsync_Version5_KeepsPersonaPlanUtterancesAndRecords()
        {
            await using (var database = await OpenAsync())
            {
                var persona = (await database.Personas.ListAsync(CancellationToken.None)).Single();
                Assert.That(
                    (persona.Id, persona.Name, persona.Age, persona.Gender, persona.CurrentGoal),
                    Is.EqualTo((PersonaId, "ミナ", (int?)20, PersonaGender.Female, "星座を覚える🌟")));

                var plan = await database.DailyPlans.FindLatestAsync(PersonaId, new DateTime(2026, 12, 13), CancellationToken.None);
                Assert.That(DailyPlanSamples.ToPairs(plan), Is.EqualTo(new[] { (DailyPlanSamples.At(13, 9), "本を読む📚") }));

                var utterances = await database.ChatHistory.ReadLatestAsync(PersonaId, 10, CancellationToken.None);
                Assert.That(utterances.Select(utterance => utterance.Text), Is.EqualTo(new[] { "おはよう🌟", "おはよう。", "星を見たい", "いいね。" }));

                var records = await database.ActivityLog.ReadAsync(
                    PersonaId, DailyPlanSamples.At(13, 4), DailyPlanSamples.At(14, 4), CancellationToken.None);
                Assert.That(ActivitySamples.ToTuples(records), Is.EqualTo(ActivitySamples.ToTuples(new[]
                {
                    Record(PersonaId, DailyPlanSamples.At(13, 9), "開始: 本を読む", note: "", details: ("理由", "約束をした"))
                })));
            }

            Assert.That(await UniTask.RunOnThreadPool(() => ReadScalar("PRAGMA user_version")), Is.EqualTo(7));
        }

        /// <summary>版 5 のファイルを開いても、記憶と、まとめ終えた発言の印と、会話の区切りは、同じ値で残る。</summary>
        [Test]
        public async Task OpenAsync_Version5_KeepsMemoriesMarksAndConversationEnds()
        {
            await using var database = await OpenAsync();

            var memories = await database.Memories.ReadAsync(PersonaId, CancellationToken.None);
            Assert.That(
                memories.Select(memory => (memory.Source, memory.Text, memory.Created, memory.Importance)),
                Is.EqualTo(new[]
                {
                    (MemorySource.Action, "本を読み始めた", DailyPlanSamples.At(13, 9), (int?)null),
                    (MemorySource.Conversation, "利用者と朝のあいさつをした。🌟", DailyPlanSamples.At(13, 10, 5), (int?)6)
                }));
            Assert.That(memories[1].Embedding.Vector, Is.EqualTo(new[] { 1f, 2f }));
            Assert.That(memories[1].Embedding.ModelName, Is.EqualTo(EmbeddingModel));
            Assert.That((memories[1].Utterances.First, memories[1].Utterances.Last), Is.EqualTo((1L, 2L)));

            var unsummarized = await database.Memories.ReadUnsummarizedUtterancesAsync(PersonaId, CancellationToken.None);
            Assert.That(
                unsummarized.Select(item => (item.Utterance.Text, item.EndsConversation)),
                Is.EqualTo(new[] { ("星を見たい", false), ("いいね。", true) }));
        }

        /// <summary>引き継いだデータベースには、関係のまとめがなく、続けて保存したまとめを読める。</summary>
        [Test]
        public async Task OpenAsync_Version5_StartsWithoutRelationshipAndAcceptsOne()
        {
            await using var database = await OpenAsync();

            Assert.That(await database.Memories.ReadRelationshipAsync(PersonaId, CancellationToken.None), Is.Null);

            var summary = new RelationshipSummary(PersonaId, "利用者は、星の話が好きな人だ。", DailyPlanSamples.At(13, 11), 1);
            await database.Memories.SaveRelationshipAsync(summary, CancellationToken.None);
            var read = await database.Memories.ReadRelationshipAsync(PersonaId, CancellationToken.None);
            Assert.That(
                (read.PersonaId, read.Text, read.Created, read.LastConversationSeq),
                Is.EqualTo((PersonaId, "利用者は、星の話が好きな人だ。", DailyPlanSamples.At(13, 11), 1L)));
        }

        /// <summary>版 6 への引き継ぎに失敗したら、開けないと分かるエラーにし、ファイルを変えず、占有もしない。</summary>
        [Test]
        public async Task OpenAsync_MigrationToVersion6Fails_LeavesFileUnchanged()
        {
            await UniTask.RunOnThreadPool(() => Execute("CREATE TABLE relationship_summaries (memo TEXT)"));
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await OpenAsync());

            var movedPath = folder.File("moved.db");
            Assert.DoesNotThrow(() => File.Move(databasePath, movedPath), "ファイルが占有されたままです。");
            Assert.That(File.ReadAllBytes(movedPath), Is.EqualTo(before));
        }

        void CreateVersion5File()
        {
            CreateVersion5Tables();
            var personaId = PersonaId.ToString("D");
            Execute(InsertVersion5Persona, personaId, "ミナ", 20, "female", "わたし", "物静か", "星に興味がある", "8時に起きる", "星座を覚える🌟");
            Execute(InsertVersion5PlanEntry, personaId, "2026-12-13", "2026-12-13T09:00", "本を読む📚");
            Execute(InsertVersion5Utterance, personaId, "user", "2026-12-13T10:00:05", "おはよう🌟");
            Execute(InsertVersion5Utterance, personaId, "character", "2026-12-13T10:00:09", "おはよう。");
            Execute(InsertVersion5Utterance, personaId, "user", "2026-12-13T10:30:00", "星を見たい");
            Execute(InsertVersion5Utterance, personaId, "character", "2026-12-13T10:30:04", "いいね。");
            Execute(InsertVersion5Record, personaId, "2026-12-13T09:00:00", "action", "normal", "開始: 本を読む", "");
            Execute(InsertVersion5Detail, 1, 0, "理由", "約束をした");
            Execute(InsertVersion5ActionMemory, personaId);
            Execute(InsertVersion5ConversationMemory, personaId);
            Execute(InsertVersion5Mark, personaId);
            Execute(InsertVersion5End, personaId, 2);
            Execute(InsertVersion5End, personaId, 4);
            Execute("PRAGMA user_version = 5");
        }

        void CreateVersion5Tables()
        {
            Execute(CreateVersion5Personas);
            Execute(CreateVersion5PlanEntries);
            Execute(CreateVersion5ChatUtterances);
            Execute(CreateVersion5ChatUtterancesIndex);
            Execute(CreateVersion5ActivityRecords);
            Execute(CreateVersion5ActivityRecordsIndex);
            Execute(CreateVersion5ActivityRecordDetails);
            Execute(CreateVersion5Memories);
            Execute(CreateVersion5MemoriesIndex);
            Execute(CreateVersion5MemoryChatMarks);
            Execute(CreateVersion5ConversationEnds);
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
