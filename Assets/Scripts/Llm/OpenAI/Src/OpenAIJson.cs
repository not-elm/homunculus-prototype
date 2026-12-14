using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>外から届いた JSON を読む。</summary>
    internal static class OpenAIJson
    {
        /// <summary>1 つの JSON のオブジェクトとして読む。</summary>
        /// <param name="json">読む JSON の文。</param>
        /// <returns>読んだもの。JSON のオブジェクトとして読めなければ null。</returns>
        /// <remarks>
        /// 日付の形をした文も、文のまま残す。既定の読み方だと、日付に変えられて、元の文に戻らない。
        /// 読めなかった理由の例外には、読んだ中身の一部が入るので、外へ出さない。
        /// </remarks>
        internal static JObject ReadObject(string json)
        {
            try
            {
                using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
                var value = JObject.Load(reader);
                return reader.Read() ? null : value;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>文として読む。文でなければ null。</summary>
        /// <param name="token">読む値。なければ null。</param>
        internal static string Text(JToken token)
        {
            return token?.Type == JTokenType.String ? (string)token : null;
        }

        /// <summary>0 以上の整数として読む。整数でないか、<see cref="int"/> に収まらなければ null。</summary>
        /// <param name="token">読む値。なければ null。</param>
        internal static int? Count(JToken token)
        {
            return token is JValue { Value: long and >= 0 and <= int.MaxValue } ? (int)token : null;
        }
    }
}
