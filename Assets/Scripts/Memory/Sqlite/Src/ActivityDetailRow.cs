using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// activity_record_details 表の 1 行から、並びの番号を除いたもの。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class ActivityDetailRow
    {
        /// <summary>この中身を持つ記録の、足した順の番号。</summary>
        [Column("record_seq")]
        public long RecordSeq { get; set; }

        /// <summary>見出し。</summary>
        [Column("label")]
        public string Label { get; set; }

        /// <summary>文。</summary>
        [Column("text")]
        public string Text { get; set; }
    }
}
