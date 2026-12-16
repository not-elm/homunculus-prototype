using System;
using System.Collections.Generic;

namespace Hmcs.PlanView
{
    /// <summary>「計画」に出すもののまとまり。予定の行、今の予定、「いま」に出すもの、開いたときの行動の並び。</summary>
    internal sealed class PlanTable
    {
        /// <summary>出すものから作る。</summary>
        /// <param name="rows">予定の行。始まる時刻の早い順に並べる。</param>
        /// <param name="currentIndex">今の予定の番号。なければ -1。</param>
        /// <param name="nowKind">「いま」に出すもの。</param>
        /// <param name="nowDetail">「いま」に出す文。出さないなら null。</param>
        /// <param name="nowSpan">今している行動の、始まりから終わりまでの時刻の文。行動をしていなければ null。</param>
        /// <param name="steps">今の予定を分けた行動の行。分けていなければ空。</param>
        internal PlanTable(
            IReadOnlyList<PlanRow> rows,
            int currentIndex,
            PlanNowKind nowKind,
            string nowDetail,
            string nowSpan,
            IReadOnlyList<PlanStepRow> steps)
        {
            Rows = rows;
            CurrentIndex = currentIndex;
            NowKind = nowKind;
            NowDetail = nowDetail;
            NowSpan = nowSpan;
            Steps = steps;
        }

        /// <summary>計画がないときの、何も出さないまとまり。</summary>
        internal static PlanTable Empty => new PlanTable(
            Array.Empty<PlanRow>(), -1, PlanNowKind.None, null, null, Array.Empty<PlanStepRow>());

        /// <summary>予定の行。始まる時刻の早い順に並ぶ。計画がなければ空。</summary>
        internal IReadOnlyList<PlanRow> Rows { get; }

        /// <summary>今の予定の番号。最初の予定が始まる前と、計画がないときは -1。</summary>
        internal int CurrentIndex { get; }

        /// <summary>「いま」に出すもの。</summary>
        internal PlanNowKind NowKind { get; }

        /// <summary>「いま」に出す文。出さないなら null。</summary>
        internal string NowDetail { get; }

        /// <summary>今している行動の、始まりから終わりまでの時刻の文。行動をしていなければ null。</summary>
        internal string NowSpan { get; }

        /// <summary>今の予定を分けた行動の行。今の予定を分けていなければ空。</summary>
        internal IReadOnlyList<PlanStepRow> Steps { get; }

        /// <summary>今の予定の行を、押して開けるか。今の予定が行動に分けてあるときだけ、真。</summary>
        internal bool CanExpand => Steps.Count > 0;
    }
}
