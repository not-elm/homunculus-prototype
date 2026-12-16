using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Memory;

namespace Hmcs.PlanView
{
    /// <summary>記録と、今している行動を始めたことの記録から、「ログ」の行の並びを決める。</summary>
    internal static class PlanLogRows
    {
        /// <summary>今している行動を始めたことの行に付ける、補足。</summary>
        internal const string ActingNote = "しています";

        const string ClockFormat = "HH:mm";

        /// <summary>「ログ」の行の並びを決める。</summary>
        /// <param name="records">今日の記録。起きた順に並べる。</param>
        /// <param name="runningStart">今している行動を始めたことの記録。していなければ null。</param>
        /// <returns>
        /// 記録をそのままの順に 1 行ずつにした並び。<paramref name="runningStart"/> と同じオブジェクトの記録の行にだけ、補足「しています」を付ける。
        /// </returns>
        internal static IReadOnlyList<PlanLogRow> Create(IReadOnlyList<ActivityRecord> records, ActivityRecord runningStart)
        {
            return records.Select(record => ToRow(record, ReferenceEquals(record, runningStart))).ToList();
        }

        /// <summary>記録を 1 行にする。</summary>
        /// <param name="record">行にする記録。</param>
        /// <param name="isRunning">今している行動を始めたことの記録か。真なら、記録の補足の代わりに「しています」を出す。</param>
        static PlanLogRow ToRow(ActivityRecord record, bool isRunning)
        {
            return new PlanLogRow(
                ToClockText(record.Time), record.Summary, isRunning ? ActingNote : record.Note, record.Tone, record.Details, record);
        }

        static string ToClockText(DateTime time)
        {
            return time.ToString(ClockFormat, CultureInfo.InvariantCulture);
        }
    }
}
