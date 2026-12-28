namespace Hmcs.Living
{
    /// <summary>計画を作り直すことになった、きっかけ。</summary>
    public enum ReplanTrigger
    {
        /// <summary>会話の中で、計画を変える必要が出た。</summary>
        Conversation,

        /// <summary>利用者が、計画の画面の「作り直す」で頼んだ。</summary>
        UserRequest,

        /// <summary>始めた行動や考えたことを受けて、キャラクターが自分から変えることにした。</summary>
        Reaction
    }
}
