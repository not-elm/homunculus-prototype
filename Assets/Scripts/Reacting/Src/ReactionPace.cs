using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Memory;

namespace Hmcs.Reacting
{
    /// <summary>自分から話しかける間隔の決まり。保存されているやり取りだけから決めるので、起動し直しても同じ答えになる。</summary>
    internal static class ReactionPace
    {
        /// <summary>間隔を決めるのに読む、新しいほうからの発言の数。</summary>
        internal const int UtteranceCount = 10;

        /// <summary>返事がなかった話しかけがないときの間隔。</summary>
        static readonly TimeSpan UsualGap = TimeSpan.FromHours(1);

        /// <summary>前の話しかけに、返事がなかったときの間隔。</summary>
        static readonly TimeSpan GapAfterOneUnanswered = TimeSpan.FromHours(2);

        /// <summary>続けて 2 回以上、返事がなかったときの間隔。</summary>
        static readonly TimeSpan LongestGap = TimeSpan.FromHours(4);

        /// <summary>話しかけてよくなる時刻を返す。</summary>
        /// <param name="recent">新しいほうから <see cref="UtteranceCount"/> 個までの発言。古い順に並べる。</param>
        /// <returns>話しかけてよくなる時刻。まだ話したことがなければ、いつでもよいので <see cref="DateTime.MinValue"/>。</returns>
        internal static DateTime NextSpeechTime(IReadOnlyList<ChatUtterance> recent)
        {
            return recent.Count == 0 ? DateTime.MinValue : recent[^1].Time + GapAfter(CountUnanswered(recent));
        }

        /// <summary>続けて返事がなかった話しかけを数える。最後の利用者の発言のすぐ後の発言は、返事とみなして数えない。</summary>
        /// <param name="recent">最近の発言。古い順に並べる。</param>
        static int CountUnanswered(IReadOnlyList<ChatUtterance> recent)
        {
            var sinceUser = recent.Reverse().TakeWhile(utterance => utterance.Speaker == ChatSpeaker.Character).Count();
            return sinceUser == recent.Count ? sinceUser : Math.Max(0, sinceUser - 1);
        }

        static TimeSpan GapAfter(int unanswered)
        {
            return unanswered switch
            {
                0 => UsualGap,
                1 => GapAfterOneUnanswered,
                _ => LongestGap
            };
        }
    }
}
