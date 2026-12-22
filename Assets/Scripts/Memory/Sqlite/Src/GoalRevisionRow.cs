using System;
using System.Globalization;
using System.IO;
using Hmcs.Remembering;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// goal_revisions 表の 1 行から、ペルソナの ID を除いたもの。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class GoalRevisionRow
    {
        /// <summary>plan_entries 表の計画の日付と同じ書き方。</summary>
        const string DateFormat = "yyyy-MM-dd";

        /// <summary>足した順の番号。</summary>
        [Column("seq")]
        public long Seq { get; set; }

        /// <summary>計画の日付。</summary>
        [Column("plan_date")]
        public string PlanDate { get; set; }

        /// <summary>見直した時刻。</summary>
        [Column("revised_at")]
        public string RevisedAt { get; set; }

        /// <summary>見直す前の目標。</summary>
        [Column("previous_goal")]
        public string PreviousGoal { get; set; }

        /// <summary>見直したあとの目標。</summary>
        [Column("goal")]
        public string Goal { get; set; }

        /// <summary>見直すときに材料を読んだ、記憶のいちばん大きい番号。</summary>
        [Column("memory_seq")]
        public long MemorySeq { get; set; }

        /// <summary>この行を記録にする。</summary>
        /// <param name="personaId">どのキャラクターの記録か。</param>
        /// <exception cref="IOException">値が記録の決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal GoalRevision ToRevision(Guid personaId)
        {
            try
            {
                return new GoalRevision(
                    Seq, personaId, DateTime.ParseExact(PlanDate, DateFormat, CultureInfo.InvariantCulture),
                    MemoryRow.ParseTime(RevisedAt), PreviousGoal, Goal, MemorySeq);
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new IOException($"保存されている目標の書き換えの記録を読めませんでした: {error.Message}", error);
            }
        }
    }
}
