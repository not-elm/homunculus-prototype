using System;

namespace Hmcs.Remembering
{
    /// <summary>会話の記憶がまとめた発言の範囲。発言の保存先の番号で、始まりと終わりを含む。作ったあとは変わらない。</summary>
    public sealed class UtteranceRange
    {
        /// <summary>始まりと終わりの番号から作る。</summary>
        /// <param name="first">最初の発言の番号。1 以上にする。</param>
        /// <param name="last">最後の発言の番号。最初の番号以上にする。</param>
        /// <exception cref="ArgumentOutOfRangeException">番号が 1 より小さいか、終わりが始まりより前である。</exception>
        public UtteranceRange(long first, long last)
        {
            if (first < 1) throw new ArgumentOutOfRangeException(nameof(first), first, "番号は 1 以上にします。");
            if (last < first) throw new ArgumentOutOfRangeException(nameof(last), last, "終わりは、始まりより前にできません。");

            First = first;
            Last = last;
        }

        /// <summary>最初の発言の番号。</summary>
        public long First { get; }

        /// <summary>最後の発言の番号。</summary>
        public long Last { get; }
    }
}
