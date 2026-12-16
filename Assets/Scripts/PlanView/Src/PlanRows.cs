using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Memory;
using UnityEngine;

namespace Hmcs.PlanView
{
    /// <summary>計画、行動の並び、今の時刻から、「計画」に出すものを決める。</summary>
    internal static class PlanRows
    {
        /// <summary>最初の予定が始まる前に、「いま」に出す文。</summary>
        internal const string WaitingText = "最初の予定を待っています";

        /// <summary>行動をしていない間に、「いま」に出す文。</summary>
        internal const string ThinkingText = "次にすることを考えています…";

        const string NextDayMark = "翌 ";
        const string ClockFormat = "HH:mm";
        const float HeightPerHour = 16f;
        const float MinRowHeight = 24f;
        const float MaxRowHeight = 56f;

        /// <summary>「計画」に出すものを決める。</summary>
        /// <param name="plan">今日の計画。なければ null。</param>
        /// <param name="steps">いちばん新しく分けた予定の、行動の並び。分けていなければ空。</param>
        /// <param name="currentStep">今している行動の、並びの中の番号。していなければ -1。</param>
        /// <param name="canRemake">1 日を回していて、計画があるか。</param>
        /// <param name="now">今の時刻。</param>
        /// <returns>出すもののまとまり。計画がないか、計画の日が終わっていれば、何も出さないまとまり。</returns>
        internal static PlanTable Create(
            DailyPlan plan, IReadOnlyList<PlanStep> steps, int currentStep, bool canRemake, DateTime now)
        {
            if (plan == null || now >= plan.End) return PlanTable.Empty;

            var current = CurrentIndexOf(plan, now);
            var rows = plan.Entries.Select((_, index) => ToRow(plan, index, current)).ToArray();
            var own = canRemake && BelongsToEntry(steps, plan, current) ? steps : Array.Empty<PlanStep>();
            var acting = currentStep >= 0 && currentStep < own.Count ? currentStep : -1;
            var stepRows = own.Select((step, index) => ToStepRow(step, index, acting, now)).ToArray();
            return ToTable(rows, current, canRemake, acting < 0 ? null : stepRows[acting], stepRows);
        }

        /// <summary>今の時刻を含む予定の番号を返す。</summary>
        /// <remarks>画面が毎フレーム呼ぶので、何も確保しない。</remarks>
        /// <param name="plan">今日の計画。なければ null。</param>
        /// <param name="now">今の時刻。</param>
        /// <returns>今の予定の番号。計画がない、計画の日が終わっている、最初の予定が始まる前、のどれかなら -1。</returns>
        internal static int CurrentIndexOf(DailyPlan plan, DateTime now)
        {
            if (plan == null || now >= plan.End) return -1;

            var index = plan.Entries.Count - 1;
            while (index >= 0 && plan.Entries[index].Start > now) index--;

            return index;
        }

        /// <summary>「いま」に出すものを決めて、まとまりを作る。</summary>
        /// <param name="rows">予定の行。</param>
        /// <param name="current">今の予定の番号。なければ -1。</param>
        /// <param name="canRemake">1 日を回していて、計画があるか。</param>
        /// <param name="acting">今している行動の行。していなければ null。</param>
        /// <param name="steps">今の予定を分けた行動の行。分けていなければ空。</param>
        static PlanTable ToTable(PlanRow[] rows, int current, bool canRemake, PlanStepRow acting, PlanStepRow[] steps)
        {
            if (!canRemake) return new PlanTable(rows, current, PlanNowKind.None, null, null, steps);
            if (current < 0) return new PlanTable(rows, current, PlanNowKind.WaitingForFirstEntry, WaitingText, null, steps);
            if (acting == null) return new PlanTable(rows, current, PlanNowKind.Thinking, ThinkingText, null, steps);

            return new PlanTable(rows, current, PlanNowKind.Acting, acting.Detail, acting.SpanText, steps);
        }

        static PlanRow ToRow(DailyPlan plan, int index, int current)
        {
            var entry = plan.Entries[index];
            var phase = index < current ? PlanPhase.Past : index == current ? PlanPhase.Now : PlanPhase.Ahead;
            var minHeight = index == current ? 0f : MinHeightOf(plan, index);
            return new PlanRow(ToTimeText(entry.Start, plan.Date), entry.Activity, phase, minHeight);
        }

        /// <summary>行の縦の広さの、下の限りを決める。次の予定までの 1 時間を 16px とし、24px から 56px の間に収める。</summary>
        /// <param name="plan">予定を持つ計画。</param>
        /// <param name="index">予定の番号。</param>
        /// <returns>下の限り。最後の予定は、長さによらず 24px。</returns>
        static float MinHeightOf(DailyPlan plan, int index)
        {
            if (index + 1 >= plan.Entries.Count) return MinRowHeight;

            var hours = (float)(plan.Entries[index + 1].Start - plan.Entries[index].Start).TotalHours;
            return Mathf.Clamp(hours * HeightPerHour, MinRowHeight, MaxRowHeight);
        }

        static string ToTimeText(DateTime time, DateTime planDate)
        {
            return time.Date > planDate.Date ? NextDayMark + ToClockText(time) : ToClockText(time);
        }

        static string ToClockText(DateTime time)
        {
            return time.ToString(ClockFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>行動の並びが、今の予定を分けたものかを調べる。</summary>
        /// <remarks>予定が移ってから、次の並びが届くまでの間は、前の予定の行動の並びが残っている。</remarks>
        /// <param name="steps">いちばん新しく分けた予定の、行動の並び。</param>
        /// <param name="plan">今日の計画。</param>
        /// <param name="current">今の予定の番号。なければ -1。</param>
        /// <returns>最初の行動の始まりが、今の予定の始まりから、次の予定の始まりまでの間にあれば、真。</returns>
        static bool BelongsToEntry(IReadOnlyList<PlanStep> steps, DailyPlan plan, int current)
        {
            if (current < 0 || steps == null || steps.Count == 0) return false;

            var end = current + 1 < plan.Entries.Count ? plan.Entries[current + 1].Start : plan.End;
            return steps[0].Start >= plan.Entries[current].Start && steps[0].Start < end;
        }

        /// <summary>開いたときの、行動 1 つぶんの行を作る。</summary>
        /// <param name="step">行にする行動。</param>
        /// <param name="index">行動の、並びの中の番号。</param>
        /// <param name="acting">今している行動の番号。していなければ -1。</param>
        /// <param name="now">今の時刻。</param>
        static PlanStepRow ToStepRow(PlanStep step, int index, int acting, DateTime now)
        {
            var isPast = acting < 0 ? step.End <= now : index < acting;
            var phase = isPast ? PlanPhase.Past : index == acting ? PlanPhase.Now : PlanPhase.Ahead;
            var span = $"{ToClockText(step.Start)}～{ToClockText(step.End)}";
            return new PlanStepRow(step.Detail, phase, ToClockText(step.Start), span);
        }
    }
}
