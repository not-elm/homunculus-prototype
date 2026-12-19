using Hmcs.Llm;

namespace Hmcs.Remembering
{
    /// <summary>会話のまとめの頼みへの、AI の JSON の答えを読む。</summary>
    internal static class ConversationSummaryAnswer
    {
        /// <summary>答えから、まとめの文を読む。</summary>
        /// <param name="answer">AI から届いた答え。</param>
        /// <returns>前後の空白を除いた、まとめの文。</returns>
        /// <exception cref="LlmException">答えが求めた形に合わないか、文が空白だけか、保存できない文字を含んでいる。</exception>
        internal static string Read(LanguageModelAnswer answer)
        {
            return SummaryAnswer.Read(answer, "会話のまとめ");
        }
    }
}
