namespace Hmcs.PlanView
{
    /// <summary>「計画」の、予定 1 つぶんの行。</summary>
    internal sealed class PlanRow
    {
        /// <summary>行に出すものから作る。</summary>
        /// <param name="timeText">始まる時刻の文。</param>
        /// <param name="activity">することの文。</param>
        /// <param name="phase">済んだ、今、これから、のどれか。</param>
        /// <param name="minHeight">行の縦の広さの、下の限り。決めないなら 0。</param>
        internal PlanRow(string timeText, string activity, PlanPhase phase, float minHeight)
        {
            TimeText = timeText;
            Activity = activity;
            Phase = phase;
            MinHeight = minHeight;
        }

        /// <summary>始まる時刻の文。次の日に始まる予定には「翌」が付く。</summary>
        internal string TimeText { get; }

        /// <summary>することの文。</summary>
        internal string Activity { get; }

        /// <summary>済んだ、今、これから、のどれか。</summary>
        internal PlanPhase Phase { get; }

        /// <summary>行の縦の広さの、下の限り。今の予定は、中身の高さにするので 0。</summary>
        internal float MinHeight { get; }
    }
}
