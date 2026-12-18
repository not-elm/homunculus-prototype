using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Remembering
{
    /// <summary>AI の JSON の答えを読む。</summary>
    internal static class AnswerJson
    {
        /// <summary>1 つの JSON のオブジェクトとして読む。読めなければ null。</summary>
        /// <remarks>読めなかった理由の例外には、答えの一部が入るので、外へ出さない。</remarks>
        /// <param name="json">読む JSON の文。</param>
        internal static JObject ReadObject(string json)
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
    }
}
