using System;

namespace Hmcs.PlanView
{
    /// <summary>今の予定を分けた行動の 1 つ。計画の画面に出す、時刻と文だけを持つ。作ったあとは変わらない。</summary>
    public sealed class PlanStep
    {
        /// <summary>時刻と、することの文から作る。</summary>
        /// <param name="start">始まる時刻。PC の現地の時刻で渡す。</param>
        /// <param name="end">終わる時刻。PC の現地の時刻で渡す。</param>
        /// <param name="detail">この行動で、具体的にすることの文。</param>
        /// <exception cref="ArgumentException">することの文が空か、空白だけである。または、終わる時刻が、始まる時刻より前である。</exception>
        public PlanStep(DateTime start, DateTime end, string detail)
        {
            if (string.IsNullOrWhiteSpace(detail)) throw new ArgumentException("することの文が空です。", nameof(detail));
            if (end < start) throw new ArgumentException("終わる時刻が、始まる時刻より前です。", nameof(end));

            Start = start;
            End = end;
            Detail = detail;
        }

        /// <summary>始まる時刻。PC の現地の時刻である。</summary>
        public DateTime Start { get; }

        /// <summary>終わる時刻。PC の現地の時刻である。</summary>
        public DateTime End { get; }

        /// <summary>この行動で、具体的にすることの文。</summary>
        public string Detail { get; }
    }
}
