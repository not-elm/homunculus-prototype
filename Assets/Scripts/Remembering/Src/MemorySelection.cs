using System.Collections.Generic;

namespace Hmcs.Remembering
{
    /// <summary>問いで記憶を選んだ結果。選ぶ候補と、選んだ記憶を持つ。</summary>
    internal sealed class MemorySelection
    {
        /// <summary>候補と選んだ記憶から作る。</summary>
        /// <param name="candidates">選ぶ候補にした記憶。作った時刻の古い順。</param>
        /// <param name="memories">選んだ記憶。作った時刻の古い順。</param>
        internal MemorySelection(IReadOnlyList<MemoryRecord> candidates, IReadOnlyList<MemoryRecord> memories)
        {
            Candidates = candidates;
            Memories = memories;
        }

        /// <summary>選ぶ候補にした記憶。作った時刻の古い順、同じ時刻なら足した順に並ぶ。</summary>
        internal IReadOnlyList<MemoryRecord> Candidates { get; }

        /// <summary>選んだ記憶。作った時刻の古い順、同じ時刻なら足した順に並ぶ。最後に使った時刻は、選ぶ前の値である。</summary>
        internal IReadOnlyList<MemoryRecord> Memories { get; }
    }
}
