using System;
using System.IO;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>データベースの表の形と、その版を受け持つ。</summary>
    internal static class MemoryDatabaseSchema
    {
        const string CreatePersonas = @"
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

        const string CreatePlanEntries = @"
CREATE TABLE plan_entries (
  persona_id TEXT NOT NULL,
  plan_date  TEXT NOT NULL,
  start      TEXT NOT NULL,
  activity   TEXT NOT NULL CHECK (trim(activity) <> ''),
  PRIMARY KEY (persona_id, plan_date, start)
) STRICT, WITHOUT ROWID";

        const string CreateChatUtterances = @"
CREATE TABLE chat_utterances (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  speaker    TEXT    NOT NULL CHECK (speaker IN ('user', 'character')),
  time       TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> '')
) STRICT";

        const string CreateChatUtterancesIndex =
            "CREATE INDEX chat_utterances_by_persona ON chat_utterances (persona_id, seq)";

        const string CreateActivityRecords = @"
CREATE TABLE activity_records (
  seq        INTEGER PRIMARY KEY,
  persona_id TEXT    NOT NULL,
  time       TEXT    NOT NULL,
  kind       TEXT    NOT NULL CHECK (trim(kind) <> ''),
  tone       TEXT    NOT NULL CHECK (tone IN ('normal', 'quiet', 'failed')),
  summary    TEXT    NOT NULL CHECK (trim(summary) <> ''),
  note       TEXT    NOT NULL
) STRICT";

        const string CreateActivityRecordsIndex =
            "CREATE INDEX activity_records_by_persona ON activity_records (persona_id, time, seq)";

        const string CreateActivityRecordDetails = @"
CREATE TABLE activity_record_details (
  record_seq INTEGER NOT NULL REFERENCES activity_records (seq),
  position   INTEGER NOT NULL,
  label      TEXT    NOT NULL,
  text       TEXT    NOT NULL CHECK (trim(text) <> ''),
  PRIMARY KEY (record_seq, position)
) STRICT, WITHOUT ROWID";

        const string CreateMemories = @"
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

        const string CreateMemoriesIndex = "CREATE INDEX memories_by_persona ON memories (persona_id, created, seq)";

        const string CreateMemoryChatMarks = @"
CREATE TABLE memory_chat_marks (
  persona_id          TEXT    PRIMARY KEY,
  last_summarized_seq INTEGER NOT NULL
) STRICT, WITHOUT ROWID";

        /// <summary>会話の区切り。会話が終わった発言の番号を、キャラクターごとに持つ。</summary>
        const string CreateConversationEnds = @"
CREATE TABLE conversation_ends (
  persona_id    TEXT    NOT NULL,
  utterance_seq INTEGER NOT NULL,
  PRIMARY KEY (persona_id, utterance_seq)
) STRICT, WITHOUT ROWID";

        /// <summary>キャラクターから見た、利用者との関係のまとめ。キャラクターごとに 1 つ持つ。</summary>
        const string CreateRelationshipSummaries = @"
CREATE TABLE relationship_summaries (
  persona_id            TEXT    PRIMARY KEY,
  text                  TEXT    NOT NULL CHECK (trim(text) <> ''),
  created               TEXT    NOT NULL,
  last_conversation_seq INTEGER NOT NULL CHECK (last_conversation_seq >= 0)
) STRICT, WITHOUT ROWID";

        /// <summary>
        /// 版 7 の記憶の表。版 6 の表に、出どころの内省と、種類と出どころの内省を組みにする決まりを足したもの。
        /// 作ったあとで、名前を memories に変える。
        /// </summary>
        const string CreateMemoriesVersion7 = @"
CREATE TABLE memories_version7 (
  seq                 INTEGER PRIMARY KEY,
  persona_id          TEXT    NOT NULL,
  kind                TEXT    NOT NULL CHECK (kind IN ('observation', 'thought', 'reflection')),
  source              TEXT    NOT NULL CHECK (source IN ('action', 'conversation', 'reflection')),
  text                TEXT    NOT NULL CHECK (trim(text) <> ''),
  created             TEXT    NOT NULL,
  last_used           TEXT    NOT NULL,
  importance          INTEGER CHECK (importance BETWEEN 1 AND 10),
  embedding           BLOB,
  embedding_model     TEXT,
  first_utterance_seq INTEGER,
  last_utterance_seq  INTEGER,
  CHECK ((embedding IS NULL) = (embedding_model IS NULL)),
  CHECK ((first_utterance_seq IS NULL) = (last_utterance_seq IS NULL)),
  CHECK ((kind = 'reflection') = (source = 'reflection'))
) STRICT";

        const string MemoryColumns =
            "seq, persona_id, kind, source, text, created, last_used, importance, embedding, embedding_model, " +
            "first_utterance_seq, last_utterance_seq";

        /// <summary>今の記憶を、番号も含めて、すべての列をそのまま、版 7 の表に写す。</summary>
        const string CopyMemoriesToVersion7 =
            "INSERT INTO memories_version7 (" + MemoryColumns + ") SELECT " + MemoryColumns + " FROM memories";

        const string DropMemories = "DROP TABLE memories";

        const string RenameMemoriesVersion7 = "ALTER TABLE memories_version7 RENAME TO memories";

        /// <summary>内省の根拠。内省の記憶の番号と、根拠にした記憶の番号の組みを持つ。</summary>
        const string CreateReflectionEvidence = @"
CREATE TABLE reflection_evidence (
  reflection_seq INTEGER NOT NULL,
  evidence_seq   INTEGER NOT NULL,
  PRIMARY KEY (reflection_seq, evidence_seq)
) STRICT, WITHOUT ROWID";

        /// <summary>内省の数え始め。最後の内省で数えた観察の、いちばん大きい番号を、キャラクターごとに持つ。</summary>
        const string CreateReflectionMarks = @"
CREATE TABLE reflection_marks (
  persona_id           TEXT    PRIMARY KEY,
  last_observation_seq INTEGER NOT NULL CHECK (last_observation_seq >= 0)
) STRICT, WITHOUT ROWID";

        /// <summary>
        /// 目標の書き換えの記録。キャラクターと計画の日付ごとに 1 行持つ。memory_seq は、材料を読んだときの、記憶のいちばん大きい番号である。
        /// </summary>
        const string CreateGoalRevisions = @"
CREATE TABLE goal_revisions (
  seq           INTEGER PRIMARY KEY,
  persona_id    TEXT    NOT NULL,
  plan_date     TEXT    NOT NULL,
  revised_at    TEXT    NOT NULL,
  previous_goal TEXT    NOT NULL,
  goal          TEXT    NOT NULL,
  memory_seq    INTEGER NOT NULL CHECK (memory_seq >= 0),
  UNIQUE (persona_id, plan_date)
) STRICT";

        /// <summary>目標の書き換えの根拠。書き換えの記録の番号と、根拠にした記憶の番号の組みを持つ。</summary>
        const string CreateGoalRevisionEvidence = @"
CREATE TABLE goal_revision_evidence (
  revision_seq INTEGER NOT NULL,
  evidence_seq INTEGER NOT NULL,
  PRIMARY KEY (revision_seq, evidence_seq)
) STRICT, WITHOUT ROWID";

        /// <summary>引き継ぐときにある発言を、まとめ終えたものとする。開発の中で試した会話を、記憶にしないためである。</summary>
        const string MarkExistingUtterances = @"
INSERT INTO memory_chat_marks (persona_id, last_summarized_seq)
SELECT persona_id, max(seq) FROM chat_utterances GROUP BY persona_id";

        /// <summary>版ごとの移行。n 番目の要素は、版 n を n + 1 にする SQL である。</summary>
        /// <remarks>
        /// 配布したあとの要素は変えず、末尾に足す。
        /// Execute は 1 回に 1 つの文しか実行しないので、1 文ずつに分ける。
        /// </remarks>
        static readonly string[][] Migrations =
        {
            new[] { CreatePersonas },
            new[] { CreatePlanEntries },
            new[] { CreateChatUtterances, CreateChatUtterancesIndex },
            new[] { CreateActivityRecords, CreateActivityRecordsIndex, CreateActivityRecordDetails },
            new[] { CreateMemories, CreateMemoriesIndex, CreateMemoryChatMarks, CreateConversationEnds, MarkExistingUtterances },
            new[] { CreateRelationshipSummaries },
            new[]
            {
                CreateMemoriesVersion7, CopyMemoriesToVersion7, DropMemories, RenameMemoriesVersion7, CreateMemoriesIndex,
                CreateReflectionEvidence, CreateReflectionMarks
            },
            new[] { CreateGoalRevisions, CreateGoalRevisionEvidence }
        };

        /// <summary>今の版になるまで、足りない移行を行う。</summary>
        /// <remarks>途中で失敗したときは、呼ぶ側が接続を閉じる。閉じると、SQLite が移行の前の状態に戻す。</remarks>
        /// <param name="connection">移行するデータベースへの接続。</param>
        /// <exception cref="NotSupportedException">データベースの版が、このアプリの知っている版より新しい。</exception>
        /// <exception cref="IOException">データベースの版の番号が正しくない。</exception>
        internal static void Apply(SQLiteConnection connection)
        {
            if (ReadVersion(connection) == Migrations.Length) return;

            connection.Execute("BEGIN IMMEDIATE");
            Migrate(connection);
            connection.Execute("COMMIT");
        }

        /// <summary>足りない移行を順に行う。書き込みを占有してから呼ぶ。</summary>
        /// <remarks>占有を待つ間に、ほかの接続が移行を終えていることがあるので、版を読み直す。</remarks>
        /// <param name="connection">移行するデータベースへの接続。</param>
        static void Migrate(SQLiteConnection connection)
        {
            for (var version = ReadVersion(connection); version < Migrations.Length; version++)
            {
                foreach (var statement in Migrations[version]) connection.Execute(statement);
                connection.Execute($"PRAGMA user_version = {version + 1}");
            }
        }

        static int ReadVersion(SQLiteConnection connection)
        {
            var version = connection.ExecuteScalar<int>("PRAGMA user_version");
            if (version < 0) throw new IOException($"データベースの版の番号 {version} が正しくありません。");
            if (version > Migrations.Length) throw NewerVersion(version);

            return version;
        }

        static NotSupportedException NewerVersion(int version)
        {
            return new NotSupportedException(
                $"データベースの版 {version} は、このアプリが扱える版 {Migrations.Length} より新しいため、開けません。");
        }
    }
}
