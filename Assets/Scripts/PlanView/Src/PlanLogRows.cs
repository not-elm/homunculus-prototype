using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Memory;

namespace Hmcs.PlanView
{
    /// <summary>記録と、今している行動から、「ログ」の行の並びを決める。</summary>
    internal static class PlanLogRows
    {
        /// <summary>今している行動の行の、補足。</summary>
        internal const string ActingNote = "しています";

        const string ClockFormat = "HH:mm";

        /// <summary>「ログ」の行の並びを決める。</summary>
        /// <param name="records">今日の記録。起きた順に並べる。</param>
        /// <param name="steps">いちばん新しく分けた予定の、行動の並び。分けていなければ空。</param>
        /// <param name="currentStep">今している行動の、並びの中の番号。していなければ -1。</param>
        /// <param name="canRemake">1 日を回していて、計画があるか。</param>
        /// <returns>記録をそのままの順に 1 行ずつにし、行動をしていれば、最後にその行を足した並び。</returns>
        internal static IReadOnlyList<PlanLogRow> Create(
            IReadOnlyList<ActivityRecord> records, IReadOnlyList<PlanStep> steps, int currentStep, bool canRemake)
        {
            var rows = records.Select(ToRow).ToList();
            if (canRemake && currentStep >= 0 && currentStep < steps.Count) rows.Add(ToActingRow(steps[currentStep]));

            return rows;
        }

        static PlanLogRow ToRow(ActivityRecord record)
        {
            return new PlanLogRow(
                ToClockText(record.Time), record.Summary, record.Note, record.Tone, record.Details, record);
        }

        /// <summary>今している行動の行を作る。記録ではないので、詳しい中身も、元の記録も持たない。</summary>
        /// <param name="step">今している行動。</param>
        static PlanLogRow ToActingRow(PlanStep step)
        {
            return new PlanLogRow(
                ToClockText(step.Start), step.Detail, ActingNote, ActivityTone.Normal, Array.Empty<ActivityDetail>(), null);
        }

        static string ToClockText(DateTime time)
        {
            return time.ToString(ClockFormat, CultureInfo.InvariantCulture);
        }
    }
}
