using System.Collections.Generic;

namespace Hmcs.Remembering
{
    /// <summary>まだ記憶にしていない発言を、区切りで会話に分け、まとめてよい会話を選ぶ。</summary>
    internal static class EndedConversations
    {
        /// <summary>発言を区切りで分け、区切りで終わっている会話を、古い順に返す。最後の区切りより後の発言は、続いている会話なので返さない。</summary>
        /// <param name="utterances">まだ記憶にしていない発言。話した順に並べる。</param>
        internal static IReadOnlyList<IReadOnlyList<NumberedUtterance>> Find(IReadOnlyList<NumberedUtterance> utterances)
        {
            var ended = new List<IReadOnlyList<NumberedUtterance>>();
            var current = new List<NumberedUtterance>();
            foreach (var utterance in utterances)
            {
                current.Add(utterance);
                if (!utterance.EndsConversation) continue;

                ended.Add(current);
                current = new List<NumberedUtterance>();
            }

            return ended;
        }
    }
}
