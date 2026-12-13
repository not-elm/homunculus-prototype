using System;
using System.Linq;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テストで使う、2026 年 12 月の計画を作る。</summary>
    internal static class DailyPlanSamples
    {
        /// <summary>計画を作る。日付は、最初の予定が始まる時刻から決める。</summary>
        internal static DailyPlan Create(Guid personaId, params (DateTime Start, string Activity)[] entries)
        {
            return new DailyPlan(
                personaId,
                DailyPlan.DateAt(entries[0].Start),
                entries.Select(entry => new PlanEntry(entry.Start, entry.Activity)).ToArray());
        }

        /// <summary>その日の 9 時から本を読むだけの計画を作る。</summary>
        internal static DailyPlan CreateReading(Guid personaId, int day)
        {
            return Create(personaId, (At(day, 9), "本を読む"));
        }

        /// <summary>12 月の、指定した日と時刻を返す。</summary>
        internal static DateTime At(int day, int hour, int minute = 0)
        {
            return new DateTime(2026, 12, day, hour, minute, 0);
        }

        /// <summary>比べやすいように、予定を、始まる時刻とすることの組にする。</summary>
        internal static (DateTime Start, string Activity)[] ToPairs(DailyPlan plan)
        {
            return plan.Entries.Select(entry => (entry.Start, entry.Activity)).ToArray();
        }
    }
}
