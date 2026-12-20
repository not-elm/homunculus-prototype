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
    /// <summary>版 6 のデータベースを、保存されているものを残したまま今の版にし、内省を保存できるようにすることを確かめる。</summary>
    public sealed class MemoryDatabaseVersion6MigrationTests
    {
        /// <summary>版 6 の表。版 6 のときのコードを写したものなので、今のコードに合わせて変えない。</summary>
        const string CreateVersion6Personas = @"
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

        const string CreateVersion6PlanEntries = @"
CREATE TABLE plan_entries (
  persona_id TEXT NOT NULL,
  plan_date  TEXT NOT NULL,
  start      TEXT NOT NULL,
  activity   TEXT NOT NULL CHECK (trim(activity) <> ''),
  PRIMARY KEY (persona_id, plan_date, start)
) STRICT, WITHOUT ROWID";

        const string CreateVersion6ChatUtterances = @"
CREATE TABLE chat_utterances (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  speaker    TEXT    NOT NULL CHECK (speaker IN ('user', 'character')),
  time       TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> '')
) STRICT";

        const string CreateVersion6ChatUtterancesIndex =
            "CREATE INDEX chat_utterances_by_persona ON chat_utterances (persona_id, seq)";

        const string CreateVersion6ActivityRecords = @"
CREATE TABLE activity_records (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  time       TEXT    NOT NULL,
  kind       TEXT    NOT NULL CHECK (trim(kind) <> ''),
  tone       TEXT    NOT NULL CHECK (tone IN ('normal', 'quiet', 'failed')),
  summary    TEXT    NOT NULL CHECK (trim(summary) <> ''),
  note       TEXT    NOT NULL
) STRICT";

        const string CreateVersion6ActivityRecordsIndex =
            "CREATE INDEX activity_records_by_persona ON activity_records (persona_id, time, seq)";

        const string CreateVersion6ActivityRecordDetails = @"
CREATE TABLE activity_record_details (
  record_seq INTEGER NOT NULL REFERENCES activity_records (seq),
  position   INTEGER NOT NULL,
  label      TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> ''),
  PRIMARY KEY (record_seq, position)
) STRICT, WITHOUT ROWID";

        const string CreateVersion6Memories = @"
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

        const string CreateVersion6MemoriesIndex = "CREATE INDEX memories_by_persona ON memories (persona_id, created, seq)";

        const string CreateVersion6MemoryChatMarks = @"
CREATE TABLE memory_chat_marks (
  persona_id          TEXT    PRIMARY KEY,
  last_summarized_seq INTEGER NOT NULL
) STRICT, WITHOUT ROWID";

        const string CreateVersion6ConversationEnds = @"
CREATE TABLE conversation_ends (
  persona_id    TEXT    NOT NULL,
  utterance_seq INTEGER NOT NULL,
  PRIMARY KEY (persona_id, utterance_seq)
) STRICT, WITHOUT ROWID";

        const string CreateVersion6RelationshipSummaries = @"
CREATE TABLE relationship_summaries (
  persona_id            TEXT    PRIMARY KEY,
  text                  TEXT    NOT NULL CHECK (trim(text) <> ''),
  created               TEXT    NOT NULL,
  last_conversation_seq INTEGER NOT NULL CHECK (last_conversation_seq >= 0)
) STRICT, WITHOUT ROWID";

        const string InsertVersion6Persona = @"
INSERT INTO personas
  (id, name, age, gender, first_person, innate_traits, current_traits, lifestyle, current_goal)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)";

        const string InsertVersion6PlanEntry =
            "INSERT INTO plan_entries (persona_id, plan_date, start, activity) VALUES (?, ?, ?, ?)";

        const string InsertVersion6Utterance =
            "INSERT INTO chat_utterances (persona_id, speaker, time, text) VALUES (?, ?, ?, ?)";

        const string InsertVersion6Record =
            "INSERT INTO activity_records (persona_id, time, kind, tone, summary, note) VALUES (?, ?, ?, ?, ?, ?)";

        const string InsertVersion6Detail =
            "INSERT INTO activity_record_details (record_seq, position, label, text) VALUES (?, ?, ?, ?)";

        /// <summary>行動の記憶。番号 3 で、重要度 5 が付き、埋め込みはない。</summary>
        const string InsertVersion6ReadingMemory = @"
INSERT INTO memories (seq, persona_id, kind, source, text, created, last_used, importance)
VALUES (3, ?, 'observation', 'action', '本を読み始めた', '2026-12-13T09:00:00', '2026-12-13T09:00:00', 5)";

        /// <summary>会話の記憶。番号 5 で、重要度 6 と、2 つの数値 1 と 2 の埋め込みと、発言の範囲が付き、最後に使った時刻が作った時刻と違う。</summary>
        const string InsertVersion6ConversationMemory = @"
INSERT INTO memories
  (seq, persona_id, kind, source, text, created, last_used, importance, embedding, embedding_model,
   first_utterance_seq, last_utterance_seq)
VALUES (5, ?, 'observation', 'conversation', '利用者と朝のあいさつをした。🌟', '2026-12-13T10:05:00', '2026-12-14T08:30:00', 6,
  x'0000803F00000040', 'text-embedding-3-small', 1, 2)";

        /// <summary>行動の記憶。番号 8 で、重要度 7 と、2 つの数値 3 と 4 の埋め込みが付いている。</summary>
        const string InsertVersion6WalkingMemory = @"
INSERT INTO memories (seq, persona_id, kind, source, text, created, last_used, importance, embedding, embedding_model)
VALUES (8, ?, 'observation', 'action', '散歩を始めた', '2026-12-13T11:00:00', '2026-12-13T11:00:00', 7,
  x'0000404000008040', 'text-embedding-3-small')";

        /// <summary>行動の記憶。番号 9 で、重要度も埋め込みも、まだ付いていない。</summary>
        const string InsertVersion6UnfilledMemory = @"
INSERT INTO memories (seq, persona_id, kind, source, text, created, last_used)
VALUES (9, ?, 'observation', 'action', '星座の本を開く', '2026-12-13T12:00:00', '2026-12-13T12:00:00')";

        const string InsertVersion6Mark = "INSERT INTO memory_chat_marks (persona_id, last_summarized_seq) VALUES (?, 2)";

        const string InsertVersion6End = "INSERT INTO conversation_ends (persona_id, utterance_seq) VALUES (?, ?)";

        const string InsertVersion6Relationship = @"
INSERT INTO relationship_summaries (persona_id, text, created, last_conversation_seq)
VALUES (?, '利用者は、朝にあいさつをしてくれる人だ。', '2026-12-13T10:06:00', 5)";

        const string EmbeddingModel = "text-embedding-3-small";

        static readonly Guid PersonaId = new Guid("f0000000-0000-0000-0000-000000000006");

        TemporaryFolder folder;
        string databasePath;

        /// <summary>
        /// テストごとに、ペルソナ 1 体と、その計画、発言、記録、記憶、会話の区切り、関係のまとめが入った版 6 のファイルを用意する。
        /// </summary>
        [SetUp]
        public async Task SetUp()
        {
            folder = new TemporaryFolder();
            databasePath = folder.File("memory.db");
            await UniTask.RunOnThreadPool(CreateVersion6File);
        }

        /// <summary>フォルダを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            folder.Dispose();
        }

        /// <summary>版 6 のファイルを開くと、今の版になり、ペルソナ、計画、発言、記録が同じ値で残る。</summary>
        [Test]
        public async Task OpenAsync_Version6_KeepsPersonaPlanUtterancesAndRecords()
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

        /// <summary>
        /// 版 6 のファイルを開いても、記憶の番号、最後に使った時刻、重要度、埋め込み、発言の範囲は変わらない。
        /// まとめ終えた発言の印、会話の区切り、関係のまとめも、同じ値で残る。
        /// </summary>
        [Test]
        public async Task OpenAsync_Version6_KeepsMemoriesMarksEndsAndRelationship()
        {
            await using var database = await OpenAsync();

            var memories = await database.Memories.ReadAsync(PersonaId, CancellationToken.None);
            Assert.That(
                memories.Select(memory => (memory.Seq, memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed, memory.Importance)),
                Is.EqualTo(new[]
                {
                    (3L, MemoryKind.Observation, MemorySource.Action, "本を読み始めた", DailyPlanSamples.At(13, 9), DailyPlanSamples.At(13, 9), (int?)5),
                    (5L, MemoryKind.Observation, MemorySource.Conversation, "利用者と朝のあいさつをした。🌟", DailyPlanSamples.At(13, 10, 5),
                        DailyPlanSamples.At(14, 8, 30), (int?)6),
                    (8L, MemoryKind.Observation, MemorySource.Action, "散歩を始めた", DailyPlanSamples.At(13, 11), DailyPlanSamples.At(13, 11), (int?)7),
                    (9L, MemoryKind.Observation, MemorySource.Action, "星座の本を開く", DailyPlanSamples.At(13, 12), DailyPlanSamples.At(13, 12), (int?)null)
                }));
            Assert.That(memories.Select(memory => memory.Embedding?.Vector), Is.EqualTo(new[] { null, new[] { 1f, 2f }, new[] { 3f, 4f }, null }));
            Assert.That(memories[1].Embedding.ModelName, Is.EqualTo(EmbeddingModel));
            Assert.That((memories[1].Utterances.First, memories[1].Utterances.Last), Is.EqualTo((1L, 2L)));
            Assert.That(memories.Where(memory => memory.Seq != 5).Select(memory => memory.Utterances), Is.All.Null);

            var unsummarized = await database.Memories.ReadUnsummarizedUtterancesAsync(PersonaId, CancellationToken.None);
            Assert.That(
                unsummarized.Select(item => (item.Utterance.Text, item.EndsConversation)),
                Is.EqualTo(new[] { ("星を見たい", false), ("いいね。", true) }));

            var relationship = await database.Memories.ReadRelationshipAsync(PersonaId, CancellationToken.None);
            Assert.That(
                (relationship.Text, relationship.Created, relationship.LastConversationSeq),
                Is.EqualTo(("利用者は、朝にあいさつをしてくれる人だ。", DailyPlanSamples.At(13, 10, 6), 5L)));
        }

        /// <summary>引き継いだデータベースに、続けて、引き継いだ記憶を根拠にした内省を保存し、その根拠を読める。</summary>
        [Test]
        public async Task OpenAsync_Version6_AcceptsReflectionWithEvidence()
        {
            await using var database = await OpenAsync();
            var reflection = new MemoryRecord(
                PersonaId, MemoryKind.Reflection, MemorySource.Reflection, "利用者は、朝に話しかけてくれる。", DailyPlanSamples.At(13, 13));

            var added = await database.Memories.AddReflectionAsync(reflection, new[] { 8L, 5L }, 8, CancellationToken.None);

            var evidence = await database.Memories.ReadEvidenceAsync(added, CancellationToken.None);
            Assert.That(evidence.Select(memory => memory.Seq), Is.EqualTo(new[] { 5L, 8L }));
            var stored = (await database.Memories.ReadAsync(PersonaId, CancellationToken.None)).Last();
            Assert.That((stored.Seq, stored.Kind, stored.Source), Is.EqualTo((added.Seq, MemoryKind.Reflection, MemorySource.Reflection)));
            Assert.That(added.Seq, Is.GreaterThan(9));
        }

        /// <summary>引き継いだデータベースでは、どのキャラクターも内省をしたことがないものとし、重要度の付いた観察の合計 18 を数える。</summary>
        [Test]
        public async Task OpenAsync_Version6_CountsAllFilledObservations()
        {
            await using var database = await OpenAsync();

            var unreflected = await database.Memories.ReadUnreflectedAsync(PersonaId, CancellationToken.None);

            Assert.That((unreflected.Sum, unreflected.LastSeq), Is.EqualTo((18, 8L)));
        }

        /// <summary>版 7 への引き継ぎに失敗したら、開けないと分かるエラーにし、ファイルを変えず、占有もしない。</summary>
        [Test]
        public async Task OpenAsync_MigrationToVersion7Fails_LeavesFileUnchanged()
        {
            await UniTask.RunOnThreadPool(() => Execute("CREATE TABLE reflection_evidence (memo TEXT)"));
            var before = File.ReadAllBytes(databasePath);

            await AsyncAssert.ThrowsAsync<IOException>(async () => await OpenAsync());

            var movedPath = folder.File("moved.db");
            Assert.DoesNotThrow(() => File.Move(databasePath, movedPath), "ファイルが占有されたままです。");
            Assert.That(File.ReadAllBytes(movedPath), Is.EqualTo(before));
        }

        void CreateVersion6File()
        {
            CreateVersion6Tables();
            var personaId = PersonaId.ToString("D");
            Execute(InsertVersion6Persona, personaId, "ミナ", 20, "female", "わたし", "物静か", "星に興味がある", "8時に起きる", "星座を覚える🌟");
            Execute(InsertVersion6PlanEntry, personaId, "2026-12-13", "2026-12-13T09:00", "本を読む📚");
            Execute(InsertVersion6Utterance, personaId, "user", "2026-12-13T10:00:05", "おはよう🌟");
            Execute(InsertVersion6Utterance, personaId, "character", "2026-12-13T10:00:09", "おはよう。");
            Execute(InsertVersion6Utterance, personaId, "user", "2026-12-13T10:30:00", "星を見たい");
            Execute(InsertVersion6Utterance, personaId, "character", "2026-12-13T10:30:04", "いいね。");
            Execute(InsertVersion6Record, personaId, "2026-12-13T09:00:00", "action", "normal", "開始: 本を読む", "");
            Execute(InsertVersion6Detail, 1, 0, "理由", "約束をした");
            Execute(InsertVersion6ReadingMemory, personaId);
            Execute(InsertVersion6ConversationMemory, personaId);
            Execute(InsertVersion6WalkingMemory, personaId);
            Execute(InsertVersion6UnfilledMemory, personaId);
            Execute(InsertVersion6Mark, personaId);
            Execute(InsertVersion6End, personaId, 2);
            Execute(InsertVersion6End, personaId, 4);
            Execute(InsertVersion6Relationship, personaId);
            Execute("PRAGMA user_version = 6");
        }

        void CreateVersion6Tables()
        {
            Execute(CreateVersion6Personas);
            Execute(CreateVersion6PlanEntries);
            Execute(CreateVersion6ChatUtterances);
            Execute(CreateVersion6ChatUtterancesIndex);
            Execute(CreateVersion6ActivityRecords);
            Execute(CreateVersion6ActivityRecordsIndex);
            Execute(CreateVersion6ActivityRecordDetails);
            Execute(CreateVersion6Memories);
            Execute(CreateVersion6MemoriesIndex);
            Execute(CreateVersion6MemoryChatMarks);
            Execute(CreateVersion6ConversationEnds);
            Execute(CreateVersion6RelationshipSummaries);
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
