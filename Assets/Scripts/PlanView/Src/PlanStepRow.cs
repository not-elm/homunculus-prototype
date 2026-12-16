namespace Hmcs.PlanView
{
    /// <summary>今の予定を開いたときの、行動 1 つぶんの行。</summary>
    internal sealed class PlanStepRow
    {
        /// <summary>行に出すものから作る。</summary>
        /// <param name="detail">することの文。</param>
        /// <param name="phase">済んだ、今、これから、のどれか。</param>
        /// <param name="startText">始まる時刻の文。</param>
        /// <param name="spanText">始まりから終わりまでの時刻の文。</param>
        internal PlanStepRow(string detail, PlanPhase phase, string startText, string spanText)
        {
            Detail = detail;
            Phase = phase;
            StartText = startText;
            SpanText = spanText;
        }

        /// <summary>することの文。</summary>
        internal string Detail { get; }

        /// <summary>済んだ、今、これから、のどれか。</summary>
        internal PlanPhase Phase { get; }

        /// <summary>始まる時刻の文。これからの行動の右に出す。</summary>
        internal string StartText { get; }

        /// <summary>始まりから終わりまでの時刻の文。今している行動の下に出す。</summary>
        internal string SpanText { get; }
    }
}
