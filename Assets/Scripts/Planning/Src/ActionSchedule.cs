using System;
using System.Collections.Generic;
using Hmcs.Memory;

namespace Hmcs.Planning
{
    /// <summary>1 つの予定を、行動の並びに分けた結果。作ったあとは変わらない。</summary>
    public sealed class ActionSchedule
    {
        /// <summary>分けた予定、範囲、並びから作る。</summary>
        /// <param name="entry">分けた予定。</param>
        /// <param name="start">分けた範囲の始まり。</param>
        /// <param name="end">分けた範囲の終わり。</param>
        /// <param name="steps">行動の並び。始まる時刻の早い順に、範囲の始まりから終わりまで、隙間なく並べる。</param>
        internal ActionSchedule(PlanEntry entry, DateTime start, DateTime end, IReadOnlyList<ActionStep> steps)
        {
            Entry = entry;
            Start = start;
            End = end;
            Steps = steps;
        }

        /// <summary>分けた予定。</summary>
        public PlanEntry Entry { get; }

        /// <summary>分けた範囲の始まり。頼まれた時刻の、秒以下を切り捨てたものである。</summary>
        public DateTime Start { get; }

        /// <summary>分けた範囲の終わり。次の予定が始まる時刻か、計画の終わりである。</summary>
        public DateTime End { get; }

        /// <summary>1 つ以上の行動。始まる時刻の早い順に、範囲の始まりから終わりまで、隙間も重なりもなく並ぶ。</summary>
        public IReadOnlyList<ActionStep> Steps { get; }
    }
}
