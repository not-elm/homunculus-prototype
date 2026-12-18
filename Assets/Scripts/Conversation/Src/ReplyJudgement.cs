namespace Hmcs.Conversation
{
    /// <summary>返事のあとの判断の答え。会話の区切りと、計画を作り直す理由を持つ。作ったあとは変わらない。</summary>
    public sealed class ReplyJudgement
    {
        /// <summary>答えの値から作る。</summary>
        /// <param name="newConversationStarted">いちばん新しい利用者の発言から、新しい会話が始まったか。</param>
        /// <param name="conversationEnded">判断した返事で、会話が終わったか。</param>
        /// <param name="replanReason">計画を作り直す理由の文。変える必要がないか、聞かなかったときは null。</param>
        public ReplyJudgement(bool newConversationStarted, bool conversationEnded, string replanReason)
        {
            NewConversationStarted = newConversationStarted;
            ConversationEnded = conversationEnded;
            ReplanReason = replanReason;
        }

        /// <summary>いちばん新しい利用者の発言から、新しい会話が始まったか。</summary>
        public bool NewConversationStarted { get; }

        /// <summary>判断した返事で、会話が終わったか。</summary>
        public bool ConversationEnded { get; }

        /// <summary>計画を作り直す理由の文。前後に空白はない。変える必要がないか、計画を渡さずに聞かなかったときは null。</summary>
        public string ReplanReason { get; }
    }
}
