using System.IO;
using Hmcs.Llm;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Conversation
{
    /// <summary>判断の頼みへの、AI の JSON の答えを読む。</summary>
    internal static class ReplanJudgeAnswer
    {
        /// <summary>答えから、計画を作り直す理由の文を読む。</summary>
        /// <param name="answer">AI から届いた答え。</param>
        /// <returns>前後の空白を除いた、理由の文。変える必要がないという答えなら null。</returns>
        /// <exception cref="LlmException">答えが求めた形に合わない。または、変える必要が出たのに、理由が空白だけである。</exception>
        internal static string ReadReason(LanguageModelAnswer answer)
        {
            var root = ReadObject(answer.Text);
            var replan = root?["replan"];
            if (replan?.Type != JTokenType.Boolean) throw Unusable(answer);
            if (!(bool)replan) return null;

            var reason = root["reason"];
            var text = reason?.Type == JTokenType.String ? ((string)reason).Trim() : "";
            return text.Length > 0 ? text : throw Unusable(answer);
        }

        /// <summary>1 つの JSON のオブジェクトとして読む。読めなければ null。</summary>
        /// <remarks>読めなかった理由の例外には、答えの一部が入るので、外へ出さない。</remarks>
        /// <param name="json">読む JSON の文。</param>
        static JObject ReadObject(string json)
        {
            try
            {
                using var reader = new JsonTextReader(new StringReader(json ?? ""));
                reader.DateParseHandling = DateParseHandling.None;
                return JToken.ReadFrom(reader) as JObject;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        static LlmException Unusable(LanguageModelAnswer answer)
        {
            return new LlmException(
                LlmFailureKind.UnusableAnswer, "AI の答えから、計画を変える必要が出たかを読めませんでした。", usage: answer.Usage);
        }
    }
}
