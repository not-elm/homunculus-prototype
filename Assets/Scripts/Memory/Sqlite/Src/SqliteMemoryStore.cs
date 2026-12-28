using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Remembering;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// 記憶を、データベースの memories 表に足し、読み戻す。記憶 1 件が 1 行になる。
    /// どの発言までを記憶にしたかは、memory_chat_marks 表に、キャラクターごとの印として持つ。
    /// 内省の根拠は reflection_evidence 表に、内省の数え始めは reflection_marks 表に持つ。
    /// </summary>
    internal sealed class SqliteMemoryStore : IMemoryStore
    {
        const string InsertMemory = @"
INSERT INTO memories
  (persona_id, kind, source, text, created, last_used, importance, embedding, embedding_model,
   first_utterance_seq, last_utterance_seq)
VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?, ?, ?)";

        const string SelectInsertedSeq = "SELECT last_insert_rowid()";

        const string UpsertMark = @"
INSERT INTO memory_chat_marks (persona_id, last_summarized_seq) VALUES (?1, ?2)
ON CONFLICT (persona_id) DO UPDATE SET last_summarized_seq = excluded.last_summarized_seq";

        /// <summary>記憶の行を読むときの列。<see cref="MemoryRow"/> の列と同じである。</summary>
        internal const string MemoryColumns =
            "seq, kind, source, text, created, last_used, importance, embedding, embedding_model, first_utterance_seq, last_utterance_seq";

        const string SelectMemories =
            "SELECT " + MemoryColumns + " FROM memories WHERE persona_id = ? ORDER BY created, seq";

        const string SelectUnfilled =
            "SELECT " + MemoryColumns + " FROM memories WHERE persona_id = ? AND (importance IS NULL OR embedding IS NULL) " +
            "ORDER BY created, seq";

        const string UpdateFilling = @"
UPDATE memories SET
  importance = coalesce(?1, importance),
  embedding = coalesce(?2, embedding),
  embedding_model = coalesce(?3, embedding_model)
WHERE seq = ?4 AND persona_id = ?5";

        const string SelectUnsummarized = @"
SELECT u.seq AS seq, u.speaker AS speaker, u.time AS time, u.text AS text,
  EXISTS (SELECT 1 FROM conversation_ends e WHERE e.persona_id = ?1 AND e.utterance_seq = u.seq) AS ends_conversation
FROM chat_utterances u
WHERE u.persona_id = ?1
  AND u.seq > coalesce((SELECT last_summarized_seq FROM memory_chat_marks WHERE persona_id = ?1), 0)
ORDER BY u.seq";

        /// <summary>返事の番号。?1 がキャラクターの ID、?2 が返事の時刻である。同じ時刻のキャラクターの発言のうち、いちばん新しいもの。</summary>
        const string ReplySeq =
            "(SELECT max(seq) FROM chat_utterances WHERE persona_id = ?1 AND speaker = 'character' AND time = ?2)";

        const string InsertEndAtReply = @"
INSERT OR IGNORE INTO conversation_ends (persona_id, utterance_seq)
SELECT persona_id, seq FROM chat_utterances
WHERE persona_id = ?1 AND seq = " + ReplySeq;

        /// <summary>返事より前の、いちばん新しい利用者の発言の、1 つ前の発言に区切りを入れる。</summary>
        const string InsertEndBeforeUserUtterance = @"
INSERT OR IGNORE INTO conversation_ends (persona_id, utterance_seq)
SELECT persona_id, seq FROM chat_utterances
WHERE persona_id = ?1 AND seq = (
  SELECT max(seq) FROM chat_utterances WHERE persona_id = ?1 AND seq < (
    SELECT max(seq) FROM chat_utterances WHERE persona_id = ?1 AND speaker = 'user' AND seq < " + ReplySeq + "))";

        /// <summary>まだ記憶にしていない発言があれば、いちばん新しい発言に区切りを入れる。</summary>
        const string InsertEndAtLatest = @"
INSERT OR IGNORE INTO conversation_ends (persona_id, utterance_seq)
SELECT persona_id, seq FROM chat_utterances
WHERE persona_id = ?1
  AND seq = (SELECT max(seq) FROM chat_utterances WHERE persona_id = ?1)
  AND seq > coalesce((SELECT last_summarized_seq FROM memory_chat_marks WHERE persona_id = ?1), 0)";

        const string SelectSummarized = @"
SELECT seq, speaker, time, text FROM chat_utterances
WHERE persona_id = ?1 AND seq BETWEEN ?2 AND ?3
ORDER BY seq";

        const string SelectRetrievable =
            "SELECT " + MemoryColumns + " FROM memories " +
            "WHERE persona_id = ?1 AND importance IS NOT NULL AND embedding_model = ?2 ORDER BY created, seq";

        const string SelectEmbeddedByOtherModels =
            "SELECT " + MemoryColumns + " FROM memories " +
            "WHERE persona_id = ?1 AND embedding IS NOT NULL AND embedding_model <> ?2 ORDER BY created, seq";

        const string UpdateLastUsed = "UPDATE memories SET last_used = ?1 WHERE seq = ?2 AND persona_id = ?3";

        /// <summary>?1 のキャラクターの、作った時刻の新しいほうから ?2 件を、作った時刻の古い順に読む。</summary>
        const string SelectLatest =
            "SELECT " + MemoryColumns + " FROM (" +
            "SELECT " + MemoryColumns + " FROM memories WHERE persona_id = ?1 ORDER BY created DESC, seq DESC LIMIT ?2" +
            ") ORDER BY created, seq";

        const string SelectLastSeq = "SELECT coalesce(max(seq), 0) FROM memories WHERE persona_id = ?";

        /// <summary>?1 のキャラクターの内省のうち、番号が ?2 より大きく ?3 以下のものの、番号の大きいほうから ?4 件を、作った時刻の古い順に読む。</summary>
        const string SelectReflectionsInRange =
            "SELECT " + MemoryColumns + " FROM (" +
            "SELECT " + MemoryColumns + " FROM memories " +
            "WHERE persona_id = ?1 AND kind = 'reflection' AND seq > ?2 AND seq <= ?3 ORDER BY seq DESC LIMIT ?4" +
            ") ORDER BY created, seq";

        /// <summary>?1 のキャラクターの観察のうち、重要度が付き、番号が数え始めより大きいものの、重要度の合計と、いちばん大きい番号。</summary>
        const string SelectUnreflected = @"
SELECT coalesce(sum(importance), 0) AS total, coalesce(max(seq), 0) AS last_seq FROM memories
WHERE persona_id = ?1 AND kind = 'observation' AND importance IS NOT NULL
  AND seq > coalesce((SELECT last_observation_seq FROM reflection_marks WHERE persona_id = ?1), 0)";

        const string CountOwnMemory = "SELECT count(*) FROM memories WHERE persona_id = ?1 AND seq = ?2";

        const string InsertEvidence = "INSERT INTO reflection_evidence (reflection_seq, evidence_seq) VALUES (?1, ?2)";

        /// <summary>数え始めを、渡した番号と今の値の大きいほうにする。</summary>
        const string UpsertReflectionMark = @"
INSERT INTO reflection_marks (persona_id, last_observation_seq) VALUES (?1, ?2)
ON CONFLICT (persona_id) DO UPDATE SET
  last_observation_seq = max(last_observation_seq, excluded.last_observation_seq)";

        const string SelectEvidence =
            "SELECT " + MemoryColumns + " FROM memories " +
            "WHERE persona_id = ?1 AND seq IN (SELECT evidence_seq FROM reflection_evidence WHERE reflection_seq = ?2) " +
            "ORDER BY created, seq";

        const string SelectRelationship =
            "SELECT text, created, last_conversation_seq FROM relationship_summaries WHERE persona_id = ?";

        const string UpsertRelationship = @"
INSERT INTO relationship_summaries (persona_id, text, created, last_conversation_seq) VALUES (?1, ?2, ?3, ?4)
ON CONFLICT (persona_id) DO UPDATE SET
  text = excluded.text,
  created = excluded.created,
  last_conversation_seq = excluded.last_conversation_seq";

        readonly MemoryDatabase database;

        /// <summary>開いているデータベースの中の表を使う。閉じるのは、データベースの持ち主である。</summary>
        /// <param name="database">使うデータベース。</param>
        internal SqliteMemoryStore(MemoryDatabase database)
        {
            this.database = database;
        }

        /// <inheritdoc />
        public async UniTask<MemoryRecord> AddAsync(MemoryRecord memory, CancellationToken cancellationToken)
        {
            if (memory == null) throw new ArgumentNullException(nameof(memory));
            if (memory.Utterances != null)
            {
                throw new ArgumentException("発言の範囲を持つ記憶は、会話の記憶として足してください。", nameof(memory));
            }

            return await database.RunAsync(connection => Insert(connection, memory), cancellationToken);
        }

        /// <inheritdoc />
        public async UniTask<MemoryRecord> AddConversationAsync(MemoryRecord memory, CancellationToken cancellationToken)
        {
            if (memory == null) throw new ArgumentNullException(nameof(memory));
            if (memory.Utterances == null) throw new ArgumentException("会話の記憶は、発言の範囲を持ちます。", nameof(memory));

            return await database.RunAsync(connection => InsertConversation(connection, memory), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return database.RunAsync(connection => Read(connection, SelectMemories, personaId), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadUnfilledAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return database.RunAsync(connection => Read(connection, SelectUnfilled, personaId), cancellationToken);
        }

        /// <inheritdoc />
        public async UniTask UpdateImportanceAndEmbeddingAsync(MemoryRecord memory, CancellationToken cancellationToken)
        {
            if (memory == null) throw new ArgumentNullException(nameof(memory));
            if (memory.Seq == 0) throw new ArgumentException("まだ保存していない記憶です。", nameof(memory));

            await database.RunAsync(connection => UpdateFillingOf(connection, memory), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<NumberedUtterance>> ReadUnsummarizedUtterancesAsync(
            Guid personaId, CancellationToken cancellationToken)
        {
            return database.RunAsync(connection => ReadUnsummarized(connection, personaId), cancellationToken);
        }

        /// <inheritdoc />
        public async UniTask AddConversationEndsAsync(
            ChatUtterance reply, bool newConversationStarted, bool conversationEnded, CancellationToken cancellationToken)
        {
            if (reply == null) throw new ArgumentNullException(nameof(reply));
            if (reply.Speaker != ChatSpeaker.Character)
            {
                throw new ArgumentException("返事には、キャラクターの発言を渡してください。", nameof(reply));
            }

            if (!newConversationStarted && !conversationEnded) return;

            await database.RunAsync(
                connection => InsertEnds(connection, reply, newConversationStarted, conversationEnded), cancellationToken);
        }

        /// <inheritdoc />
        public async UniTask EndOpenConversationAsync(Guid personaId, CancellationToken cancellationToken)
        {
            await database.RunAsync(
                connection => connection.Execute(InsertEndAtLatest, PersonaRow.ToText(personaId)), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<ChatUtterance>> ReadSummarizedUtterancesAsync(
            MemoryRecord memory, CancellationToken cancellationToken)
        {
            if (memory == null) throw new ArgumentNullException(nameof(memory));
            if (memory.Utterances == null) throw new ArgumentException("会話の記憶ではありません。", nameof(memory));

            return database.RunAsync(connection => ReadSummarized(connection, memory), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadRetrievableAsync(
            Guid personaId, string embeddingModelName, CancellationToken cancellationToken)
        {
            return database.RunAsync(
                connection => Read(connection, SelectRetrievable, personaId, embeddingModelName), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadEmbeddedByOtherModelsAsync(
            Guid personaId, string embeddingModelName, CancellationToken cancellationToken)
        {
            return database.RunAsync(
                connection => Read(connection, SelectEmbeddedByOtherModels, personaId, embeddingModelName), cancellationToken);
        }

        /// <inheritdoc />
        public async UniTask UpdateLastUsedAsync(
            IReadOnlyList<MemoryRecord> memories, DateTime lastUsed, CancellationToken cancellationToken)
        {
            if (memories == null) throw new ArgumentNullException(nameof(memories));
            if (memories.Any(memory => memory == null || memory.Seq == 0))
            {
                throw new ArgumentException("まだ保存していない記憶を含んでいます。", nameof(memories));
            }

            if (lastUsed.Kind == DateTimeKind.Utc) throw new ArgumentException("現地の時刻で渡してください。", nameof(lastUsed));
            if (memories.Count == 0) return;

            var rows = memories.ToArray();
            await database.RunAsync(connection => WriteLastUsed(connection, rows, lastUsed), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadLatestAsync(Guid personaId, int count, CancellationToken cancellationToken)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "1 件以上にします。");

            return database.RunAsync(connection => ReadLatest(connection, personaId, count), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<long> ReadLastSeqAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return database.RunAsync(
                connection => connection.ExecuteScalar<long>(SelectLastSeq, PersonaRow.ToText(personaId)), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadReflectionsAsync(
            Guid personaId, long afterSeq, long upToSeq, int count, CancellationToken cancellationToken)
        {
            if (afterSeq < 0) throw new ArgumentOutOfRangeException(nameof(afterSeq), afterSeq, "番号は 0 以上にします。");
            if (upToSeq < afterSeq)
            {
                throw new ArgumentOutOfRangeException(nameof(upToSeq), upToSeq, "上の端は、下の端より小さくできません。");
            }

            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "1 件以上にします。");

            return database.RunAsync(
                connection => ReadReflections(connection, personaId, afterSeq, upToSeq, count), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<UnreflectedImportance> ReadUnreflectedAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return database.RunAsync(
                connection => connection.QueryToEnd<UnreflectedImportanceRow>(SelectUnreflected, PersonaRow.ToText(personaId))
                    .Single().ToImportance(),
                cancellationToken);
        }

        /// <inheritdoc />
        public async UniTask<MemoryRecord> AddReflectionAsync(
            MemoryRecord reflection, IReadOnlyList<long> evidence, long countedUpTo, CancellationToken cancellationToken)
        {
            if (reflection == null) throw new ArgumentNullException(nameof(reflection));
            if (reflection.Kind != MemoryKind.Reflection) throw new ArgumentException("内省の記憶ではありません。", nameof(reflection));
            if (evidence == null) throw new ArgumentNullException(nameof(evidence));
            if (evidence.Count == 0) throw new ArgumentException("根拠の記憶の番号がありません。", nameof(evidence));
            if (countedUpTo < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(countedUpTo), countedUpTo, "番号は 0 以上にします。");
            }

            var seqs = evidence.Distinct().ToArray();
            return await database.RunAsync(
                connection => InsertReflection(connection, reflection, seqs, countedUpTo), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(MemoryRecord reflection, CancellationToken cancellationToken)
        {
            if (reflection == null) throw new ArgumentNullException(nameof(reflection));
            if (reflection.Kind != MemoryKind.Reflection) throw new ArgumentException("内省の記憶ではありません。", nameof(reflection));
            if (reflection.Seq == 0) throw new ArgumentException("まだ保存していない記憶です。", nameof(reflection));

            return database.RunAsync(connection => ReadEvidence(connection, reflection), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<RelationshipSummary> ReadRelationshipAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return database.RunAsync(connection => ReadRelationship(connection, personaId), cancellationToken);
        }

        /// <inheritdoc />
        public async UniTask SaveRelationshipAsync(RelationshipSummary summary, CancellationToken cancellationToken)
        {
            if (summary == null) throw new ArgumentNullException(nameof(summary));

            await database.RunAsync(
                connection => connection.Execute(
                    UpsertRelationship,
                    PersonaRow.ToText(summary.PersonaId),
                    summary.Text,
                    MemoryRow.ToTimeText(summary.Created),
                    summary.LastConversationSeq),
                cancellationToken);
        }

        /// <summary>記憶の行を足し、保存先が付けた番号を入れた記憶を返す。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="memory">足す記憶。</param>
        static MemoryRecord Insert(SQLiteConnection connection, MemoryRecord memory)
        {
            connection.Execute(
                InsertMemory,
                PersonaRow.ToText(memory.PersonaId),
                MemoryRow.ToText(memory.Kind),
                MemoryRow.ToText(memory.Source),
                memory.Text,
                MemoryRow.ToTimeText(memory.Created),
                MemoryRow.ToTimeText(memory.LastUsed),
                memory.Importance,
                MemoryRow.ToBlob(memory.Embedding),
                memory.Embedding?.ModelName,
                memory.Utterances?.First,
                memory.Utterances?.Last);
            var seq = connection.ExecuteScalar<long>(SelectInsertedSeq);
            return new MemoryRecord(
                seq, memory.PersonaId, memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed,
                memory.Importance, memory.Embedding, memory.Utterances);
        }

        /// <summary>会話の記憶の行を足し、印を、その記憶がまとめた最後の発言に進める。1 つのトランザクションで書く。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="memory">足す会話の記憶。</param>
        static MemoryRecord InsertConversation(SQLiteConnection connection, MemoryRecord memory)
        {
            MemoryRecord added = null;
            connection.RunInTransaction(() =>
            {
                added = Insert(connection, memory);
                connection.Execute(UpsertMark, PersonaRow.ToText(memory.PersonaId), memory.Utterances.Last);
            });
            return added;
        }

        /// <summary>返事のあとの判断で分かった区切りを、1 つのトランザクションで足す。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="reply">判断した返事。</param>
        /// <param name="newConversationStarted">返事より前のいちばん新しい利用者の発言から、新しい会話が始まったか。</param>
        /// <param name="conversationEnded">返事で会話が終わったか。</param>
        static bool InsertEnds(
            SQLiteConnection connection, ChatUtterance reply, bool newConversationStarted, bool conversationEnded)
        {
            var personaId = PersonaRow.ToText(reply.PersonaId);
            var time = ChatUtteranceRow.ToTimeText(reply.Time);
            connection.RunInTransaction(() =>
            {
                if (newConversationStarted) connection.Execute(InsertEndBeforeUserUtterance, personaId, time);
                if (conversationEnded) connection.Execute(InsertEndAtReply, personaId, time);
            });
            return true;
        }

        static IReadOnlyList<MemoryRecord> Read(SQLiteConnection connection, string sql, Guid personaId)
        {
            var rows = connection.QueryToEnd<MemoryRow>(sql, PersonaRow.ToText(personaId));
            return rows.Select(row => row.ToRecord(personaId)).ToArray();
        }

        static bool UpdateFillingOf(SQLiteConnection connection, MemoryRecord memory)
        {
            connection.Execute(
                UpdateFilling,
                memory.Importance,
                MemoryRow.ToBlob(memory.Embedding),
                memory.Embedding?.ModelName,
                memory.Seq,
                PersonaRow.ToText(memory.PersonaId));
            return true;
        }

        static IReadOnlyList<NumberedUtterance> ReadUnsummarized(SQLiteConnection connection, Guid personaId)
        {
            var rows = connection.QueryToEnd<ChatUtteranceRow>(SelectUnsummarized, PersonaRow.ToText(personaId));
            return rows.Select(row => row.ToNumberedUtterance(personaId)).ToArray();
        }

        static IReadOnlyList<ChatUtterance> ReadSummarized(SQLiteConnection connection, MemoryRecord memory)
        {
            var rows = connection.QueryToEnd<ChatUtteranceRow>(
                SelectSummarized, PersonaRow.ToText(memory.PersonaId), memory.Utterances.First, memory.Utterances.Last);
            return rows.Select(row => row.ToUtterance(memory.PersonaId)).ToArray();
        }

        /// <summary>キャラクターの記憶のうち、渡したモデルの埋め込みが付いたものを、SQL で絞って読む。</summary>
        /// <param name="connection">読むのに使う接続。</param>
        /// <param name="sql">?1 にキャラクターの ID、?2 にモデルの名前を入れて読む SQL。</param>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="embeddingModelName">埋め込みを作ったモデルの名前。</param>
        static IReadOnlyList<MemoryRecord> Read(
            SQLiteConnection connection, string sql, Guid personaId, string embeddingModelName)
        {
            var rows = connection.QueryToEnd<MemoryRow>(sql, PersonaRow.ToText(personaId), embeddingModelName);
            return rows.Select(row => row.ToRecord(personaId)).ToArray();
        }

        /// <summary>記憶の最後に使った時刻を、1 つのトランザクションで書く。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="memories">最後に使った時刻を書く記憶。</param>
        /// <param name="lastUsed">書く時刻。</param>
        static bool WriteLastUsed(SQLiteConnection connection, IReadOnlyList<MemoryRecord> memories, DateTime lastUsed)
        {
            var time = MemoryRow.ToTimeText(lastUsed);
            connection.RunInTransaction(() =>
            {
                foreach (var memory in memories)
                {
                    connection.Execute(UpdateLastUsed, time, memory.Seq, PersonaRow.ToText(memory.PersonaId));
                }
            });
            return true;
        }

        static IReadOnlyList<MemoryRecord> ReadLatest(SQLiteConnection connection, Guid personaId, int count)
        {
            var rows = connection.QueryToEnd<MemoryRow>(SelectLatest, PersonaRow.ToText(personaId), count);
            return rows.Select(row => row.ToRecord(personaId)).ToArray();
        }

        /// <summary>キャラクターの内省のうち、番号が範囲の中にあるものを、番号の大きいほうから件数まで読む。</summary>
        /// <param name="connection">読むのに使う接続。</param>
        /// <param name="personaId">記憶を読むキャラクターの ID。</param>
        /// <param name="afterSeq">範囲の下の端。この番号は含まない。</param>
        /// <param name="upToSeq">範囲の上の端。この番号は含む。</param>
        /// <param name="count">読む件数の上限。</param>
        static IReadOnlyList<MemoryRecord> ReadReflections(
            SQLiteConnection connection, Guid personaId, long afterSeq, long upToSeq, int count)
        {
            var rows = connection.QueryToEnd<MemoryRow>(
                SelectReflectionsInRange, PersonaRow.ToText(personaId), afterSeq, upToSeq, count);
            return rows.Select(row => row.ToRecord(personaId)).ToArray();
        }

        /// <summary>根拠を確かめてから、内省の記憶の行、根拠の行、数え始めを、1 つのトランザクションで書く。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="reflection">足す内省の記憶。</param>
        /// <param name="evidence">根拠にした記憶の番号。重なりはない。</param>
        /// <param name="countedUpTo">この内省で数えた観察の、いちばん大きい番号。</param>
        /// <exception cref="ArgumentException">根拠に、そのキャラクターの記憶にない番号がある。何も書かない。</exception>
        static MemoryRecord InsertReflection(
            SQLiteConnection connection, MemoryRecord reflection, IReadOnlyList<long> evidence, long countedUpTo)
        {
            MemoryRecord added = null;
            connection.RunInTransaction(() =>
            {
                RequireOwnMemories(connection, reflection.PersonaId, evidence);
                added = Insert(connection, reflection);
                foreach (var seq in evidence) connection.Execute(InsertEvidence, added.Seq, seq);
                connection.Execute(UpsertReflectionMark, PersonaRow.ToText(reflection.PersonaId), countedUpTo);
            });
            return added;
        }

        /// <summary>番号が、どれもそのキャラクターの記憶のものかを確かめる。</summary>
        /// <param name="connection">読むのに使う接続。</param>
        /// <param name="personaId">キャラクターの ID。</param>
        /// <param name="seqs">確かめる番号。</param>
        /// <exception cref="ArgumentException">そのキャラクターの記憶にない番号がある。</exception>
        static void RequireOwnMemories(SQLiteConnection connection, Guid personaId, IEnumerable<long> seqs)
        {
            var id = PersonaRow.ToText(personaId);
            if (seqs.All(seq => connection.ExecuteScalar<int>(CountOwnMemory, id, seq) == 1)) return;

            throw new ArgumentException("根拠に、そのキャラクターの記憶にない番号があります。", "evidence");
        }

        static IReadOnlyList<MemoryRecord> ReadEvidence(SQLiteConnection connection, MemoryRecord reflection)
        {
            var rows = connection.QueryToEnd<MemoryRow>(SelectEvidence, PersonaRow.ToText(reflection.PersonaId), reflection.Seq);
            return rows.Select(row => row.ToRecord(reflection.PersonaId)).ToArray();
        }

        static RelationshipSummary ReadRelationship(SQLiteConnection connection, Guid personaId)
        {
            var rows = connection.QueryToEnd<RelationshipSummaryRow>(SelectRelationship, PersonaRow.ToText(personaId));
            return rows.FirstOrDefault()?.ToSummary(personaId);
        }
    }
}
