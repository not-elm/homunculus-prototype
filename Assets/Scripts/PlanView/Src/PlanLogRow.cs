using System.Collections.Generic;
using Hmcs.Memory;

namespace Hmcs.PlanView
{
    /// <summary>「ログ」の 1 行。記録 1 つか、今している行動である。</summary>
    internal sealed class PlanLogRow
    {
        /// <summary>行に出すものから作る。</summary>
        /// <param name="timeText">起きた時刻の文。</param>
        /// <param name="summary">要約。</param>
        /// <param name="note">補足。なければ空。</param>
        /// <param name="tone">調子。</param>
        /// <param name="details">詳しい中身。なければ空。</param>
        /// <param name="record">元の記録。今している行動の行なら null。</param>
        internal PlanLogRow(
            string timeText,
            string summary,
            string note,
            ActivityTone tone,
            IReadOnlyList<ActivityDetail> details,
            ActivityRecord record)
        {
            TimeText = timeText;
            Summary = summary;
            Note = note;
            Tone = tone;
            Details = details;
            Record = record;
        }

        /// <summary>起きた時刻の文。</summary>
        internal string TimeText { get; }

        /// <summary>要約。</summary>
        internal string Summary { get; }

        /// <summary>補足。なければ空。</summary>
        internal string Note { get; }

        /// <summary>調子。</summary>
        internal ActivityTone Tone { get; }

        /// <summary>詳しい中身。なければ空。</summary>
        internal IReadOnlyList<ActivityDetail> Details { get; }

        /// <summary>元の記録。今している行動の行は、記録ではないので null。</summary>
        internal ActivityRecord Record { get; }

        /// <summary>行を、押して開けるか。詳しい中身が 1 つ以上あるときだけ、真。</summary>
        internal bool CanExpand => Details.Count > 0;
    }
}
