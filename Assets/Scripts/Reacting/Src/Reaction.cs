namespace Hmcs.Reacting
{
    /// <summary>反応の判断の答え。どちらも null なら、何もしない。</summary>
    internal sealed class Reaction
    {
        /// <summary>話しかける文と、計画を変える理由から作る。</summary>
        /// <param name="speech">話しかける文。話しかけないなら null。</param>
        /// <param name="replanReason">計画を変える理由の文。変えないなら null。</param>
        internal Reaction(string speech, string replanReason)
        {
            Speech = speech;
            ReplanReason = replanReason;
        }

        /// <summary>話しかける文。話しかけないなら null。</summary>
        internal string Speech { get; }

        /// <summary>計画を変える理由の文。変えないなら null。</summary>
        internal string ReplanReason { get; }
    }
}
