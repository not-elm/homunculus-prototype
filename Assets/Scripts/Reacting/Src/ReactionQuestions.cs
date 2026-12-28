using System;

namespace Hmcs.Reacting
{
    /// <summary>1 回の反応の判断で、AI に聞くこと。</summary>
    [Flags]
    internal enum ReactionQuestions
    {
        /// <summary>何も聞かない。</summary>
        None = 0,

        /// <summary>利用者に話しかけるか。</summary>
        Speech = 1,

        /// <summary>今日のこれからの計画を変えるか。</summary>
        Replan = 2
    }
}
