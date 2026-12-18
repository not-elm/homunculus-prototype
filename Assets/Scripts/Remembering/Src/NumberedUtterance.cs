using System;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>発言と、発言の保存先がその発言に付けた番号と、その発言で会話が区切られているかの組。作ったあとは変わらない。</summary>
    public sealed class NumberedUtterance
    {
        /// <summary>番号と発言と、区切られているかから作る。</summary>
        /// <param name="seq">発言の保存先が付けた番号。話した順に大きくなる。1 以上にする。</param>
        /// <param name="utterance">発言。</param>
        /// <param name="endsConversation">この発言で会話が終わったと、区切られているか。</param>
        /// <exception cref="ArgumentException">番号が 1 より小さいか、発言がない。</exception>
        public NumberedUtterance(long seq, ChatUtterance utterance, bool endsConversation = false)
        {
            Seq = seq >= 1 ? seq : throw new ArgumentOutOfRangeException(nameof(seq), seq, "番号は 1 以上にします。");
            Utterance = utterance ?? throw new ArgumentNullException(nameof(utterance));
            EndsConversation = endsConversation;
        }

        /// <summary>発言の保存先が付けた番号。話した順に大きくなる。</summary>
        public long Seq { get; }

        /// <summary>発言。</summary>
        public ChatUtterance Utterance { get; }

        /// <summary>この発言で会話が終わったと、区切られているか。</summary>
        public bool EndsConversation { get; }
    }
}
