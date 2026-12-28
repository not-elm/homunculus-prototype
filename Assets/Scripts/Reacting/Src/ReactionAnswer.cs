using System;
using System.IO;
using Hmcs.Llm;
using Hmcs.Memory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Reacting
{
    /// <summary>反応の判断の頼みへの、AI の JSON の答えを読む。</summary>
    internal static class ReactionAnswer
    {
        /// <summary>答えから、話しかける文と、計画を変える理由を読む。聞いていないことは、答えに書かれていても読まない。</summary>
        /// <param name="answer">AI から届いた答え。</param>
        /// <param name="asked">聞いたこと。</param>
        /// <exception cref="LlmException">
        /// 答えが求めた形に合わない。話しかけるのに文が空白だけか、保存できない文字を含む。または、計画を変えるのに理由が空白だけである。
        /// </exception>
        internal static Reaction Read(LanguageModelAnswer answer, ReactionQuestions asked)
        {
            var root = ReadObject(answer.Text) ?? throw Unusable(answer);
            var speech = asked.HasFlag(ReactionQuestions.Speech) ? ReadIfChosen(root, "speak", "speech", answer) : null;
            var reason = asked.HasFlag(ReactionQuestions.Replan) ? ReadIfChosen(root, "replan", "reason", answer) : null;
            return speech == null || CanBeUttered(speech) ? new Reaction(speech, reason) : throw Unusable(answer);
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

        /// <summary>するかしないかの項目を読み、するなら、その文を読む。</summary>
        /// <param name="root">答えのオブジェクト。</param>
        /// <param name="flagName">するかしないかの項目の名前。</param>
        /// <param name="textName">文の項目の名前。</param>
        /// <param name="answer">AI から届いた答え。失敗に使う量を持つ。</param>
        /// <returns>前後の空白を除いた文。しないという答えなら null。</returns>
        static string ReadIfChosen(JObject root, string flagName, string textName, LanguageModelAnswer answer)
        {
            var flag = root[flagName];
            if (flag?.Type != JTokenType.Boolean) throw Unusable(answer);
            if (!(bool)flag) return null;

            var value = root[textName];
            var text = value?.Type == JTokenType.String ? ((string)value).Trim() : "";
            return text.Length > 0 ? text : throw Unusable(answer);
        }

        /// <summary>文を、発言として保存できるかを調べる。文の決まりは発言の型が持っているので、作ってみて確かめる。</summary>
        /// <param name="text">調べる文。</param>
        static bool CanBeUttered(string text)
        {
            try
            {
                _ = new ChatUtterance(Guid.NewGuid(), ChatSpeaker.Character, text, default);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        static LlmException Unusable(LanguageModelAnswer answer)
        {
            return new LlmException(LlmFailureKind.UnusableAnswer, "AI の答えから、反応の判断を読めませんでした。", usage: answer.Usage);
        }
    }
}
