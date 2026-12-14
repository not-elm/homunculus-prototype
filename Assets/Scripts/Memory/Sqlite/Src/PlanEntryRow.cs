using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// plan_entries 表の 1 行から、ペルソナの ID を除いたもの。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class PlanEntryRow
    {
        const string DateFormat = "yyyy-MM-dd";
        const string StartFormat = "yyyy-MM-dd'T'HH:mm";

        /// <summary>計画の日付。</summary>
        [Column("plan_date")]
        public string PlanDate { get; set; }

        /// <summary>予定が始まる時刻。</summary>
        [Column("start")]
        public string Start { get; set; }

        /// <summary>することの文。</summary>
        [Column("activity")]
        public string Activity { get; set; }

        /// <summary>日付を、表に入れる文字列にする。文字の順番が、日付の順番と同じになる。</summary>
        /// <param name="date">文字列にする日付。</param>
        internal static string ToDateText(DateTime date)
        {
            return date.ToString(DateFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>始まる時刻を、表に入れる文字列にする。文字の順番が、時刻の順番と同じになる。</summary>
        /// <param name="start">文字列にする時刻。</param>
        internal static string ToStartText(DateTime start)
        {
            return start.ToString(StartFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>1 つの計画のすべての行を、計画にする。</summary>
        /// <param name="personaId">計画を立てたペルソナの ID。</param>
        /// <param name="rows">1 行以上を、始まる時刻の順に並べる。</param>
        /// <exception cref="IOException">値が計画の決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal static DailyPlan ToPlan(Guid personaId, IReadOnlyList<PlanEntryRow> rows)
        {
            try
            {
                return new DailyPlan(personaId, Parse(rows[0].PlanDate, DateFormat), rows.Select(row => row.ToEntry()).ToArray());
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new IOException($"保存されている計画 {rows[0].PlanDate} を読めませんでした: {error.Message}", error);
            }
        }

        PlanEntry ToEntry()
        {
            return new PlanEntry(Parse(Start, StartFormat), Activity);
        }

        static DateTime Parse(string text, string format)
        {
            return DateTime.ParseExact(text, format, CultureInfo.InvariantCulture);
        }
    }
}
