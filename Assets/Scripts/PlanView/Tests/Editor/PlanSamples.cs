using System;
using System.Linq;
using Hmcs.Memory;

namespace Hmcs.PlanView.Tests.Editor
{
    /// <summary>テストで使う計画、行動、記録を作る。</summary>
    internal static class PlanSamples
    {
        /// <summary>何も指定しないときの、キャラクターの ID。</summary>
        internal static readonly Guid PersonaId = new Guid("4f0c0a52-1c59-4a39-9c5e-3d5b7a3f6f11");

        /// <summary>12 月の、指定した日と時刻を返す。</summary>
        /// <param name="day">12 月の日。</param>
        /// <param name="hour">時。</param>
        /// <param name="minute">分。</param>
        internal static DateTime At(int day, int hour, int minute = 0)
        {
            return new DateTime(2026, 12, day, hour, minute, 0);
        }

        /// <summary>12 月 13 日の計画を作る。</summary>
        /// <param name="entries">始まる時刻と、することの文の組。早い順に並べる。</param>
        internal static DailyPlan Plan(params (DateTime Start, string Activity)[] entries)
        {
            return new DailyPlan(
                PersonaId, At(13, 0), entries.Select(entry => new PlanEntry(entry.Start, entry.Activity)).ToArray());
        }

        /// <summary>行動の並びを作る。行動は、次の行動が始まる時刻まで続く。</summary>
        /// <param name="end">最後の行動が終わる時刻。</param>
        /// <param name="steps">始まる時刻と、することの文の組。早い順に並べる。</param>
        internal static PlanStep[] Steps(DateTime end, params (DateTime Start, string Detail)[] steps)
        {
            return steps
                .Select((step, index) =>
                    new PlanStep(step.Start, index + 1 < steps.Length ? steps[index + 1].Start : end, step.Detail))
                .ToArray();
        }

        /// <summary>記録を作る。</summary>
        /// <param name="time">起きた時刻。</param>
        /// <param name="summary">要約。</param>
        /// <param name="note">補足。</param>
        /// <param name="tone">調子。</param>
        /// <param name="kind">種類の名前。</param>
        /// <param name="details">詳しい中身。見出しと文の組。</param>
        internal static ActivityRecord Record(
            DateTime time,
            string summary,
            string note = "",
            ActivityTone tone = ActivityTone.Normal,
            string kind = ActivityKinds.Action,
            params (string Label, string Text)[] details)
        {
            return new ActivityRecord(
                PersonaId, time, kind, tone, summary, note,
                details.Select(detail => new ActivityDetail(detail.Label, detail.Text)).ToArray());
        }
    }
}
