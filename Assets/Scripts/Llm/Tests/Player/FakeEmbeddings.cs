using System.Linq;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>OpenAI が返す埋め込みの答えを作る。</summary>
    internal static class FakeEmbeddings
    {
        /// <summary><see cref="AnswerAsync"/> が返す列の長さ。</summary>
        internal const int Dimensions = 2;

        /// <summary>答えが知らせる、入力のトークン数。</summary>
        internal const int InputTokens = 8;

        /// <summary>届いた文章と同じ数の列を返す。</summary>
        /// <param name="call">届いた頼み。</param>
        internal static Task AnswerAsync(FakeServerCall call)
        {
            return call.SendAsync(200, Body(call.Json["input"].Select((_, index) => Vector(index, 1f, 0f)).ToArray()));
        }

        /// <summary>列を並べて、答えの本文にする。</summary>
        /// <param name="vectors">並べる列。<see cref="Vector"/> で作る。</param>
        internal static string Body(params JObject[] vectors)
        {
            var usage = new JObject { ["prompt_tokens"] = InputTokens, ["total_tokens"] = InputTokens };
            return new JObject { ["data"] = new JArray(vectors), ["usage"] = usage }.ToString(Formatting.None);
        }

        /// <summary>列を 1 つ作る。</summary>
        /// <param name="index">何番目の文章の列か。0 から数える。</param>
        /// <param name="values">列の値。</param>
        internal static JObject Vector(int index, params float[] values)
        {
            return new JObject { ["index"] = index, ["embedding"] = new JArray(values) };
        }
    }
}
