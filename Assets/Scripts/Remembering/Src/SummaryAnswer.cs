using System;
using Hmcs.Llm;
using Newtonsoft.Json.Linq;

namespace Hmcs.Remembering
{
    /// <summary>まとめの頼みへの、AI の JSON の答え <c>{"summary": 文}</c> を読む。</summary>
    internal static class SummaryAnswer
    {
        /// <summary>答えから、まとめの文を読む。</summary>
        /// <param name="answer">AI から届いた答え。</param>
        /// <param name="subject">何のまとめか。読めなかったときの例外の文に入れる。</param>
        /// <returns>前後の空白を除いた、まとめの文。</returns>
        /// <exception cref="LlmException">答えが求めた形に合わないか、文が空白だけか、保存できない文字を含んでいる。</exception>
        internal static string Read(LanguageModelAnswer answer, string subject)
        {
            var summary = AnswerJson.ReadObject(answer.Text)?["summary"];
            var text = summary?.Type == JTokenType.String ? ((string)summary).Trim() : "";
            return IsStorable(text)
                ? text
                : throw new LlmException(
                    LlmFailureKind.UnusableAnswer, $"AI の答えから、{subject}を読めませんでした。", usage: answer.Usage);
        }

        /// <summary>文が、空でも空白だけでもなく、保存できない文字を含まないかを調べる。</summary>
        /// <param name="text">調べる文。</param>
        internal static bool IsStorable(string text)
        {
            try
            {
                StorableText.RequireFilled(text, nameof(text));
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }
}
