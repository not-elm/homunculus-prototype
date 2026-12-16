using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// 記録を、データベースの activity_records 表と activity_record_details 表に足し、読み戻す。
    /// 記録 1 つが 1 行に、詳しい中身の 1 組が 1 行になる。
    /// </summary>
    internal sealed class SqliteActivityLogStore : IActivityLogStore
    {
        const string InsertRecord =
            "INSERT INTO activity_records (persona_id, time, kind, tone, summary, note) VALUES (?, ?, ?, ?, ?, ?)";

        const string SelectInsertedSeq = "SELECT last_insert_rowid()";

        const string InsertDetail =
            "INSERT INTO activity_record_details (record_seq, position, label, text) VALUES (?, ?, ?, ?)";

        const string SelectRecords = @"
SELECT seq, time, kind, tone, summary, note FROM activity_records
WHERE persona_id = ?1 AND time >= ?2 AND time < ?3
ORDER BY time, seq";

        const string SelectDetails = @"
SELECT d.record_seq, d.label, d.text FROM activity_record_details AS d
JOIN activity_records AS r ON r.seq = d.record_seq
WHERE r.persona_id = ?1 AND r.time >= ?2 AND r.time < ?3
ORDER BY d.record_seq, d.position";

        readonly MemoryDatabase database;

        /// <summary>開いているデータベースの中の表を使う。閉じるのは、データベースの持ち主である。</summary>
        /// <param name="database">使うデータベース。</param>
        internal SqliteActivityLogStore(MemoryDatabase database)
        {
            this.database = database;
        }

        /// <inheritdoc />
        public async UniTask AppendAsync(ActivityRecord record, CancellationToken cancellationToken)
        {
            if (record == null) throw new ArgumentNullException(nameof(record));

            await database.RunAsync(connection => Insert(connection, record), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<ActivityRecord>> ReadAsync(
            Guid personaId, DateTime from, DateTime to, CancellationToken cancellationToken)
        {
            return database.RunAsync(connection => Read(connection, personaId, from, to), cancellationToken);
        }

        static bool Insert(SQLiteConnection connection, ActivityRecord record)
        {
            connection.RunInTransaction(() => Write(connection, record));
            return true;
        }

        /// <summary>記録の行と、詳しい中身の行を足す。トランザクションの中で呼ぶ。</summary>
        /// <param name="connection">書くのに使う接続。</param>
        /// <param name="record">足す記録。</param>
        static void Write(SQLiteConnection connection, ActivityRecord record)
        {
            connection.Execute(
                InsertRecord,
                PersonaRow.ToText(record.PersonaId),
                ActivityRecordRow.ToTimeText(record.Time),
                record.Kind,
                ActivityRecordRow.ToText(record.Tone),
                record.Summary,
                record.Note);
            var seq = connection.ExecuteScalar<long>(SelectInsertedSeq);
            for (var position = 0; position < record.Details.Count; position++)
            {
                var detail = record.Details[position];
                connection.Execute(InsertDetail, seq, position, detail.Label, detail.Text);
            }
        }

        /// <summary>範囲に入る記録の行と、その詳しい中身の行を読んで、記録にする。</summary>
        /// <param name="connection">読むのに使う接続。</param>
        /// <param name="personaId">記録を読むキャラクターの ID。</param>
        /// <param name="from">範囲の始まり。</param>
        /// <param name="to">範囲の終わり。</param>
        static IReadOnlyList<ActivityRecord> Read(SQLiteConnection connection, Guid personaId, DateTime from, DateTime to)
        {
            var arguments = new object[]
            {
                PersonaRow.ToText(personaId), ActivityRecordRow.ToTimeText(from), ActivityRecordRow.ToTimeText(to)
            };
            var rows = connection.QueryToEnd<ActivityRecordRow>(SelectRecords, arguments);
            var details = connection.QueryToEnd<ActivityDetailRow>(SelectDetails, arguments).ToLookup(row => row.RecordSeq);
            return rows.Select(row => row.ToRecord(personaId, details[row.Seq])).ToArray();
        }
    }
}
