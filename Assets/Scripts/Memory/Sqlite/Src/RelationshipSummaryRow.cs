using System;
using System.IO;
using Hmcs.Remembering;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// relationship_summaries 表の 1 行から、ペルソナの ID を除いたもの。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class RelationshipSummaryRow
    {
        /// <summary>まとめの文。</summary>
        [Column("text")]
        public string Text { get; set; }

        /// <summary>作った時刻。</summary>
        [Column("created")]
        public string Created { get; set; }

        /// <summary>作ったときに候補にあった、会話の記憶のいちばん大きい番号。</summary>
        [Column("last_conversation_seq")]
        public long LastConversationSeq { get; set; }

        /// <summary>この行をまとめにする。</summary>
        /// <param name="personaId">どのキャラクターのまとめか。</param>
        /// <exception cref="IOException">値がまとめの決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal RelationshipSummary ToSummary(Guid personaId)
        {
            try
            {
                return new RelationshipSummary(personaId, Text, MemoryRow.ParseTime(Created), LastConversationSeq);
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new IOException($"保存されている関係のまとめを読めませんでした: {error.Message}", error);
            }
        }
    }
}
