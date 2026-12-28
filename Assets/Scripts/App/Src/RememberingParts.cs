using System;
using Hmcs.Remembering;

namespace Hmcs.App
{
    /// <summary>記憶を足し始めたときに作る、記憶を使うほかの部品に渡すもの。</summary>
    internal sealed class RememberingParts
    {
        /// <summary>作った部品をまとめる。</summary>
        /// <param name="keeper">記憶を足す部品。</param>
        /// <param name="replyRecall">返事のために記憶を選ぶ部品。</param>
        /// <param name="observationRecall">反応の判断のために記憶を選ぶ部品。</param>
        /// <param name="reviser">目標を書き換える部品。</param>
        /// <param name="thinker">行動の間に考える部品。</param>
        internal RememberingParts(
            MemoryKeeper keeper, IReplyRecall replyRecall, IObservationRecall observationRecall, GoalReviser reviser,
            Thinker thinker)
        {
            Keeper = keeper ?? throw new ArgumentNullException(nameof(keeper));
            ReplyRecall = replyRecall ?? throw new ArgumentNullException(nameof(replyRecall));
            ObservationRecall = observationRecall ?? throw new ArgumentNullException(nameof(observationRecall));
            Reviser = reviser ?? throw new ArgumentNullException(nameof(reviser));
            Thinker = thinker ?? throw new ArgumentNullException(nameof(thinker));
        }

        /// <summary>記憶を足す部品。行動の観察を頼むのと、反応のきっかけを受けるのに使う。</summary>
        internal MemoryKeeper Keeper { get; }

        /// <summary>返事のために記憶を選ぶ部品。会話の部品に渡す。</summary>
        internal IReplyRecall ReplyRecall { get; }

        /// <summary>反応の判断のために記憶を選ぶ部品。反応する部品に渡す。</summary>
        internal IObservationRecall ObservationRecall { get; }

        /// <summary>目標を書き換える部品。1 日を回す部品に渡す。</summary>
        internal GoalReviser Reviser { get; }

        /// <summary>行動の間に考える部品。行動を実行する部品に、考えさせる口として渡す。</summary>
        internal Thinker Thinker { get; }
    }
}
