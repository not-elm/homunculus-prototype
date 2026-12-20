using Hmcs.Remembering;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// まだ内省に数えていない観察の、重要度の合計と、いちばん大きい番号を読む行。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class UnreflectedImportanceRow
    {
        /// <summary>重要度の合計。</summary>
        [Column("total")]
        public int Total { get; set; }

        /// <summary>数えた観察の、いちばん大きい番号。</summary>
        [Column("last_seq")]
        public long LastSeq { get; set; }

        /// <summary>この行を、まだ内省に数えていない重要度にする。</summary>
        internal UnreflectedImportance ToImportance()
        {
            return new UnreflectedImportance(Total, LastSeq);
        }
    }
}
