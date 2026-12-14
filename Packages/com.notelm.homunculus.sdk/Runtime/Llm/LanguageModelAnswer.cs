namespace Hmcs.Llm
{
    /// <summary>言語モデルの、最後まで届いた答え。</summary>
    public sealed class LanguageModelAnswer
    {
        /// <summary>全文と使った量から作る。</summary>
        /// <param name="text">全文。JSON の答えを頼んだときは、JSON の文。</param>
        /// <param name="usage">使った量。接続先が知らせなかったときは null。</param>
        public LanguageModelAnswer(string text, TokenUsage usage)
        {
            Text = text;
            Usage = usage;
        }

        /// <summary>全文。JSON の答えを頼んだときは、JSON の文。</summary>
        public string Text { get; }

        /// <summary>使った量。接続先が知らせなかったときは null。</summary>
        public TokenUsage Usage { get; }
    }
}
