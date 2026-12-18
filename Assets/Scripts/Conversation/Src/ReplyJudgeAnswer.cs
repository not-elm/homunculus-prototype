using System.IO;
using Hmcs.Llm;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Conversation
{
    /// <summary>返事のあとの判断の頼みへの、AI の JSON の答えを読む。</summary>
    internal static class ReplyJudgeAnswer
    {
        /// <summary>答えから、会話の区切りと、聞いたときは計画を作り直す理由を読む。</summary>
        /// <param name="answer">AI から届いた答え。</param>
        /// <param name="askedReplan">計画を変える必要が出たかも聞いたか。聞いていなければ、答えに書かれていても理由は読まない。</param>
        /// <exception cref="LlmException">
        /// 答えが求めた形に合わない。または、計画を変える必要が出たのに、理由が空白だけである。
        /// </exception>
        internal static ReplyJudgement Read(LanguageModelAnswer answer, bool askedReplan)
        {
            var root = ReadObject(answer.Text) ?? throw Unusable(answer);
            var newConversation = ReadFlag(root, "new_conversation") ?? throw Unusable(answer);
            var ended = ReadFlag(root, "conversation_ended") ?? throw Unusable(answer);
            var reason = askedReplan ? ReadReason(root, answer) : null;
            return new ReplyJudgement(newConversation, ended, reason);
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

        /// <summary>真偽値の項目を読む。ないか、真偽値でなければ null。</summary>
        /// <param name="root">答えのオブジェクト。</param>
        /// <param name="name">項目の名前。</param>
        static bool? ReadFlag(JObject root, string name)
        {
            var token = root[name];
            return token?.Type == JTokenType.Boolean ? (bool)token : (bool?)null;
        }

        /// <summary>計画を作り直す理由の文を読む。</summary>
        /// <param name="root">答えのオブジェクト。</param>
        /// <param name="answer">AI から届いた答え。失敗に使う量を持つ。</param>
        /// <returns>前後の空白を除いた、理由の文。変える必要がないという答えなら null。</returns>
        static string ReadReason(JObject root, LanguageModelAnswer answer)
        {
            var replan = ReadFlag(root, "replan") ?? throw Unusable(answer);
            if (!replan) return null;

            var reason = root["reason"];
            var text = reason?.Type == JTokenType.String ? ((string)reason).Trim() : "";
            return text.Length > 0 ? text : throw Unusable(answer);
        }

        static LlmException Unusable(LanguageModelAnswer answer)
        {
            return new LlmException(LlmFailureKind.UnusableAnswer, "AI の答えから、返事のあとの判断を読めませんでした。", usage: answer.Usage);
        }
    }
}
