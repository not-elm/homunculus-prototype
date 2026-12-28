using System;

namespace Hmcs.Talk
{
    /// <summary>話しかけの吹き出しを、いつまで出しておくかを数える。</summary>
    /// <remarks>
    /// 時間だけで消すと、アプリが後ろに隠れている間に話しかけられた利用者が、気付けない。
    /// そこで、アプリが前にある時間の合計と、話しかけてからの長さの、早いほうで消す。
    /// </remarks>
    internal sealed class SpeechStay
    {
        /// <summary>話しかけてから、返事を待つ長さ。</summary>
        internal static readonly TimeSpan Longest = TimeSpan.FromHours(4);

        /// <summary>出しておく間に、アプリが前にある時間の合計の上限。</summary>
        static readonly TimeSpan LongestSeen = TimeSpan.FromMinutes(10);

        /// <summary>1 回に足す、前にある時間の上限。PC が眠っていた時間を、見ていた時間に入れないために置く。</summary>
        static readonly TimeSpan LongestStep = TimeSpan.FromMinutes(1);

        readonly DateTime spokenAt;
        DateTime last;
        TimeSpan seen;

        /// <summary>話しかけた時刻から作る。</summary>
        /// <param name="spokenAt">話しかけた時刻。</param>
        internal SpeechStay(DateTime spokenAt)
        {
            this.spokenAt = spokenAt;
            last = spokenAt;
        }

        /// <summary>今の時刻まで進める。くり返し呼ぶ。</summary>
        /// <param name="now">今の時刻。</param>
        /// <param name="isInFront">アプリが前にあるか。</param>
        /// <returns>もう消してよいか。</returns>
        internal bool Advance(DateTime now, bool isInFront)
        {
            if (isInFront) seen += Clamp(now - last);
            last = now;
            return seen >= LongestSeen || now - spokenAt >= Longest;
        }

        static TimeSpan Clamp(TimeSpan step)
        {
            if (step < TimeSpan.Zero) return TimeSpan.Zero;

            return step < LongestStep ? step : LongestStep;
        }
    }
}
