namespace Hmcs.PlanView
{
    /// <summary>「計画」の「いま」に出すもの。</summary>
    internal enum PlanNowKind
    {
        /// <summary>出さない。1 日を回していない。</summary>
        None,

        /// <summary>最初の予定を待っていることを、並びのいちばん上に出す。</summary>
        WaitingForFirstEntry,

        /// <summary>今している行動を、今の予定の行の中に出す。</summary>
        Acting,

        /// <summary>次にすることを考えていることを、今の予定の行の中に出す。</summary>
        Thinking
    }
}
