using System;

namespace Hmcs.Remembering
{
    /// <summary>キャラクターの観察のうち、まだ内省に数えていないものの、重要度の合計と、いちばん大きい番号。作ったあとは変わらない。</summary>
    /// <remarks>数えるのは、重要度の付いた観察だけである。内省の記憶と、重要度のまだない観察は数えない。</remarks>
    public sealed class UnreflectedImportance
    {
        /// <summary>値から作る。</summary>
        /// <param name="sum">重要度の合計。0 以上。</param>
        /// <param name="lastSeq">数えた観察の、いちばん大きい番号。数えた観察がなければ 0。</param>
        /// <exception cref="ArgumentOutOfRangeException">値が 0 より小さい。</exception>
        public UnreflectedImportance(int sum, long lastSeq)
        {
            Sum = sum >= 0 ? sum : throw new ArgumentOutOfRangeException(nameof(sum), sum, "合計は 0 以上にします。");
            LastSeq = lastSeq >= 0
                ? lastSeq
                : throw new ArgumentOutOfRangeException(nameof(lastSeq), lastSeq, "番号は 0 以上にします。");
        }

        /// <summary>重要度の合計。</summary>
        public int Sum { get; }

        /// <summary>数えた観察の、いちばん大きい番号。数えた観察がなければ 0。</summary>
        public long LastSeq { get; }
    }
}
