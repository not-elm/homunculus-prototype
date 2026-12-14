using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>発言を、データベースの chat_utterances 表に保存し、読み戻す。発言 1 つが 1 行になる。</summary>
    internal sealed class SqliteChatHistoryStore : IChatHistoryStore
    {
        const string InsertUtterance = "INSERT INTO chat_utterances (persona_id, speaker, time, text) VALUES (?, ?, ?, ?)";

        const string SelectLatest = @"
SELECT speaker, time, text FROM chat_utterances
WHERE persona_id = ?
ORDER BY seq DESC
LIMIT ?";

        readonly MemoryDatabase database;

        /// <summary>開いているデータベースの中の表を使う。閉じるのは、データベースの持ち主である。</summary>
        /// <param name="database">使うデータベース。</param>
        internal SqliteChatHistoryStore(MemoryDatabase database)
        {
            this.database = database;
        }

        /// <inheritdoc />
        public async UniTask AppendAsync(ChatUtterance utterance, CancellationToken cancellationToken)
        {
            if (utterance == null) throw new ArgumentNullException(nameof(utterance));

            await database.RunAsync(connection => Insert(connection, utterance), cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<ChatUtterance>> ReadLatestAsync(
            Guid personaId, int count, CancellationToken cancellationToken)
        {
            if (count < 1) throw new ArgumentOutOfRangeException(nameof(count), count, "読む数は 1 以上にします。");

            return database.RunAsync(connection => ReadLatest(connection, personaId, count), cancellationToken);
        }

        static bool Insert(SQLiteConnection connection, ChatUtterance utterance)
        {
            connection.Execute(
                InsertUtterance,
                PersonaRow.ToText(utterance.PersonaId),
                ChatUtteranceRow.ToText(utterance.Speaker),
                ChatUtteranceRow.ToTimeText(utterance.Time),
                utterance.Text);
            return true;
        }

        /// <summary>新しいほうから読んだ行を、古い順に並べ直して、発言にする。</summary>
        /// <param name="connection">読むのに使う接続。</param>
        /// <param name="personaId">発言を読むキャラクターの ID。</param>
        /// <param name="count">読む数。</param>
        static IReadOnlyList<ChatUtterance> ReadLatest(SQLiteConnection connection, Guid personaId, int count)
        {
            var rows = connection.QueryToEnd<ChatUtteranceRow>(SelectLatest, PersonaRow.ToText(personaId), count);
            rows.Reverse();
            return rows.Select(row => row.ToUtterance(personaId)).ToArray();
        }
    }
}
