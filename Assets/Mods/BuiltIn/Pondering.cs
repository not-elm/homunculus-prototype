using System;
using System.Text.RegularExpressions;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;

namespace Hmcs.Mods.BuiltIn
{
    /// <summary>1 回の考えごと。することについて考えさせ、間をあけて、前の考えの先を考えさせ、考えたことをログに書く。</summary>
    internal sealed class Pondering
    {
        const int MaxRounds = 3;
        const int MaxTextLength = 1000;
        const string AnyConcern = "今、いちばん気になっていること。";
        const string GoFurther = "さっき、次のように思った。その先を考える。";
        const string NoteHeading = "思ったこと: ";

        static readonly TimeSpan Interval = TimeSpan.FromMinutes(20);

        readonly IActionContext context;
        readonly Func<TimeSpan, CancellationToken, UniTask> delay;

        /// <summary>渡された口と待ち方で、考えごとを用意する。</summary>
        /// <param name="context">行動の実行に、アプリが渡したもの。</param>
        /// <param name="delay">渡した長さだけ待つ待ち方。</param>
        internal Pondering(IActionContext context, Func<TimeSpan, CancellationToken, UniTask> delay)
        {
            this.context = context;
            this.delay = delay;
        }

        /// <summary>考えごとをする。決めた回数だけ考えさせたら終わる。</summary>
        /// <remarks>考えられなかった回も、数に入れる。利用の上限の間に、頼み続けないためである。</remarks>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal async UniTask RunAsync(CancellationToken cancellationToken)
        {
            string previous = null;
            for (var round = 1; round <= MaxRounds; round++)
            {
                if (round > 1) await delay(Interval, cancellationToken);
                previous = await ThinkAndNoteAsync(previous, cancellationToken) ?? previous;
            }
        }

        async UniTask<string> ThinkAndNoteAsync(string previous, CancellationToken cancellationToken)
        {
            var thought = await context.ThinkAsync(TopicAfter(previous), cancellationToken);
            if (thought != null) context.LogActivity(NoteHeading + ToOneParagraph(thought));
            return thought;
        }

        string TopicAfter(string previous)
        {
            var subject = string.IsNullOrWhiteSpace(context.Detail) ? AnyConcern : Shorten(context.Detail);
            return previous == null ? subject : $"{subject}\n{GoFurther}\n{Shorten(previous)}";
        }

        /// <summary>考えさせる口の上限を超えないよう、先頭の部分だけにする。2 つで 1 文字になる文字は、途中で切らない。</summary>
        /// <param name="text">縮める文。</param>
        static string Shorten(string text)
        {
            if (text.Length <= MaxTextLength) return text;

            var length = char.IsHighSurrogate(text[MaxTextLength - 1]) ? MaxTextLength - 1 : MaxTextLength;
            return text.Substring(0, length);
        }

        static string ToOneParagraph(string thought)
        {
            return Regex.Replace(thought.Trim(), @"\s*[\r\n]+\s*", " ");
        }
    }
}
