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
    /// 目標の書き換えの記録を、データベースの goal_revisions 表に、根拠の記憶へのつながりを goal_revision_evidence 表に保存し、読み戻す。
    /// 書き換えたときは、personas 表の current_goal も、同じ取引で書く。
    /// </summary>
    internal sealed class SqliteGoalRevisionStore : IGoalRevisionStore
    {
        const string InsertRevision = @"
INSERT INTO goal_revisions (persona_id, plan_date, revised_at, previous_goal, goal, memory_seq)
VALUES (?, ?, ?, ?, ?, ?)";

        const string SelectInsertedSeq = "SELECT last_insert_rowid()";

        const string InsertEvidence = "INSERT INTO goal_revision_evidence (revision_seq, evidence_seq) VALUES (?1, ?2)";

        const string UpdateGoal = "UPDATE personas SET current_goal = ?1 WHERE id = ?2";

        const string CountOwnMemory = "SELECT count(*) FROM memories WHERE persona_id = ?1 AND seq = ?2";

        const string SelectLatest = @"
SELECT seq, plan_date, revised_at, previous_goal, goal, memory_seq FROM goal_revisions
WHERE persona_id = ? ORDER BY seq DESC LIMIT 1";

        const string SelectEvidence =
            "SELECT " + SqliteMemoryStore.MemoryColumns + " FROM memories " +
            "WHERE persona_id = ?1 AND seq IN (SELECT evidence_seq FROM goal_revision_evidence WHERE revision_seq = ?2) " +
            "ORDER BY created, seq";

        readonly MemoryDatabase database;

        /// <summary>開いているデータベースの中の表を使う。閉じるのは、データベースの持ち主である。</summary>
        /// <param name="database">使うデータベース。</param>
        internal SqliteGoalRevisionStore(MemoryDatabase database)
        {
            this.database = database;
        }

        /// <inheritdoc />
        public async UniTask<GoalRevision> SaveAsync(
            GoalRevision revision, IReadOnlyList<long> evidence, CancellationToken cancellationToken)
        {
            if (revision == null) throw new ArgumentNullException(nameof(revision));
            if (evidence == null) throw new ArgumentNullException(nameof(evidence));
            if (revision.Changed && evidence.Count == 0)
            {
                throw new ArgumentException("書き換えた記録には、根拠の記憶の番号が要ります。", nameof(evidence));
            }

            if (!revision.Changed && evidence.Count > 0)
            {
                throw new ArgumentException("そのままにした記録には、根拠の記憶の番号を渡しません。", nameof(evidence));
            }

            var seqs = evidence.Distinct().ToArray();
            return await database.RunAsync(connection => Insert(connection, revision, seqs), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<GoalRevision> ReadLatestAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return database.RunAsync(
                connection => connection.QueryToEnd<GoalRevisionRow>(SelectLatest, PersonaRow.ToText(personaId))
                    .FirstOrDefault()?.ToRevision(personaId),
                cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(GoalRevision revision, CancellationToken cancellationToken)
        {
            if (revision == null) throw new ArgumentNullException(nameof(revision));
            if (revision.Seq == 0) throw new ArgumentException("まだ保存していない記録です。", nameof(revision));

            return database.RunAsync(connection => ReadEvidence(connection, revision), cancellationToken);
        }

        /// <summary>根拠を確かめてから、記録の行、根拠の行、書き換えたときはペルソナの目標を、1 つのトランザクションで書く。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="revision">残す記録。</param>
        /// <param name="evidence">根拠にした記憶の番号。重なりはない。</param>
        /// <exception cref="ArgumentException">根拠に、そのキャラクターの記憶にない番号があるか、ペルソナが保存されていない。何も書かない。</exception>
        static GoalRevision Insert(SQLiteConnection connection, GoalRevision revision, IReadOnlyList<long> evidence)
        {
            GoalRevision added = null;
            connection.RunInTransaction(() =>
            {
                RequireOwnMemories(connection, revision.PersonaId, evidence);
                added = InsertRow(connection, revision);
                foreach (var seq in evidence) connection.Execute(InsertEvidence, added.Seq, seq);
                if (revision.Changed) WriteGoal(connection, revision);
            });
            return added;
        }

        /// <summary>記録の行を足し、保存先が付けた番号を入れた記録を返す。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="revision">足す記録。</param>
        static GoalRevision InsertRow(SQLiteConnection connection, GoalRevision revision)
        {
            connection.Execute(
                InsertRevision,
                PersonaRow.ToText(revision.PersonaId),
                PlanEntryRow.ToDateText(revision.PlanDate),
                MemoryRow.ToTimeText(revision.RevisedAt),
                revision.PreviousGoal,
                revision.Goal,
                revision.MemorySeq);
            var seq = connection.ExecuteScalar<long>(SelectInsertedSeq);
            return new GoalRevision(
                seq, revision.PersonaId, revision.PlanDate, revision.RevisedAt, revision.PreviousGoal, revision.Goal,
                revision.MemorySeq);
        }

        /// <summary>同じ ID のペルソナの目標だけを、あとの目標にする。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="revision">書き換えた記録。</param>
        /// <exception cref="ArgumentException">そのキャラクターのペルソナが保存されていない。</exception>
        static void WriteGoal(SQLiteConnection connection, GoalRevision revision)
        {
            if (connection.Execute(UpdateGoal, revision.Goal, PersonaRow.ToText(revision.PersonaId)) == 1) return;

            throw new ArgumentException("そのキャラクターのペルソナが保存されていません。", nameof(revision));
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

        static IReadOnlyList<MemoryRecord> ReadEvidence(SQLiteConnection connection, GoalRevision revision)
        {
            var rows = connection.QueryToEnd<MemoryRow>(SelectEvidence, PersonaRow.ToText(revision.PersonaId), revision.Seq);
            return rows.Select(row => row.ToRecord(revision.PersonaId)).ToArray();
        }
    }
}
