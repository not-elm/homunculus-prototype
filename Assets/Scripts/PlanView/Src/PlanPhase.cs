namespace Hmcs.PlanView
{
    /// <summary>予定や行動が、今の時刻から見て、どの段にあるか。</summary>
    internal enum PlanPhase
    {
        /// <summary>済んだ。</summary>
        Past,

        /// <summary>今のものである。</summary>
        Now,

        /// <summary>これからである。</summary>
        Ahead
    }
}
