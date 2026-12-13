namespace Hmcs.Llm
{
    /// <summary>接続先が知らせた、使った量。</summary>
    public sealed class TokenUsage
    {
        /// <summary>入力と出力のトークン数から作る。</summary>
        public TokenUsage(int inputTokens, int outputTokens)
        {
            InputTokens = inputTokens;
            OutputTokens = outputTokens;
        }

        /// <summary>入力のトークン数。</summary>
        public int InputTokens { get; }

        /// <summary>出力のトークン数。モデルが考えるのに使った分も含む。</summary>
        public int OutputTokens { get; }
    }
}
