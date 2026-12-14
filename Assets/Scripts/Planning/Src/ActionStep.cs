using System;
using Hmcs.Actions;

namespace Hmcs.Planning
{
    /// <summary>予定を分けた並びの中の、1 つの行動。作ったあとは変わらない。</summary>
    public sealed class ActionStep
    {
        /// <summary>行動、時刻、することの文から作る。</summary>
        /// <param name="action">使う行動。</param>
        /// <param name="start">始まる時刻。PC の現地の時刻で渡す。</param>
        /// <param name="end">終わる時刻。PC の現地の時刻で渡す。</param>
        /// <param name="detail">この行動で、具体的にすることの文。</param>
        internal ActionStep(ActionDefinition action, DateTime start, DateTime end, string detail)
        {
            Action = action;
            Start = start;
            End = end;
            Detail = detail;
        }

        /// <summary>使う行動。</summary>
        public ActionDefinition Action { get; }

        /// <summary>始まる時刻。PC の現地の時刻である。</summary>
        public DateTime Start { get; }

        /// <summary>終わる時刻。次の行動が始まる時刻か、分けた範囲の終わりと同じである。</summary>
        public DateTime End { get; }

        /// <summary>この行動で、具体的にすることの文。</summary>
        public string Detail { get; }
    }
}
