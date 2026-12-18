using Hmcs.Llm;
using Newtonsoft.Json.Linq;

namespace Hmcs.Remembering
{
    /// <summary>重要度の頼みへの、AI の JSON の答えを読む。</summary>
    internal static class ImportanceAnswer
    {
        /// <summary>答えから、重要度を読む。</summary>
        /// <param name="answer">AI から届いた答え。</param>
        /// <returns><see cref="MemoryRecord.LowestImportance"/> から <see cref="MemoryRecord.HighestImportance"/> までの重要度。</returns>
        /// <exception cref="LlmException">答えが求めた形に合わないか、重要度が範囲の外か、整数でない。</exception>
        internal static int Read(LanguageModelAnswer answer)
        {
            var importance = AnswerJson.ReadObject(answer.Text)?["importance"] as JValue;
            return importance?.Value is long value
                && value >= MemoryRecord.LowestImportance
                && value <= MemoryRecord.HighestImportance
                    ? (int)value
                    : throw new LlmException(
                        LlmFailureKind.UnusableAnswer, "AI の答えから、記憶の重要度を読めませんでした。", usage: answer.Usage);
        }
    }
}
