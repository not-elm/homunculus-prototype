using System;
using System.Linq;
using Hmcs.Memory;

namespace Hmcs.Planning
{
    /// <summary>行動の並びに分ける予定と、分ける時刻の範囲。</summary>
    internal sealed class DecompositionRange
    {
        DecompositionRange(PlanEntry entry, DateTime start, DateTime end)
        {
            Entry = entry;
            Start = start;
            End = end;
        }

        /// <summary>分ける予定。</summary>
        internal PlanEntry Entry { get; }

        /// <summary>範囲の始まり。分までである。</summary>
        internal DateTime Start { get; }

        /// <summary>範囲の終わり。次の予定が始まる時刻か、計画の終わりである。</summary>
        internal DateTime End { get; }

        /// <summary>今の時刻を含む予定を探し、今の時刻から、その予定が終わるまでを範囲にする。</summary>
        /// <param name="plan">予定を探す計画。</param>
        /// <param name="now">今の時刻。秒以下は切り捨てる。</param>
        /// <returns>今の時刻が、計画の最初の予定より前か、計画の終わり以後なら null。</returns>
        internal static DecompositionRange Find(DailyPlan plan, DateTime now)
        {
            var start = ToWholeMinute(now);
            var entry = plan.Entries.LastOrDefault(candidate => candidate.Start <= start);
            if (entry == null || start >= plan.End) return null;

            var next = plan.Entries.FirstOrDefault(candidate => candidate.Start > start);
            return new DecompositionRange(entry, start, next?.Start ?? plan.End);
        }

        static DateTime ToWholeMinute(DateTime time)
        {
            return new DateTime(time.Year, time.Month, time.Day, time.Hour, time.Minute, 0);
        }
    }
}
