using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>OpenAI が少しずつの答えで送る知らせを作る。</summary>
    internal static class FakeEvents
    {
        /// <summary>文章の一部。</summary>
        /// <param name="delta">届く文章。</param>
        /// <param name="outputIndex">何番目の出力の文章か。0 から数える。</param>
        internal static string Text(string delta, int outputIndex = 0)
        {
            return Create("response.output_text.delta", new JProperty("output_index", outputIndex), new JProperty("delta", delta));
        }

        /// <summary>発言の始まり。</summary>
        /// <param name="phase">途中経過なら commentary、最後の答えなら final_answer。</param>
        /// <param name="outputIndex">何番目の出力の発言か。0 から数える。</param>
        internal static string MessageAdded(string phase, int outputIndex)
        {
            var item = new JObject { ["type"] = "message", ["phase"] = phase };
            return Create("response.output_item.added", new JProperty("output_index", outputIndex), new JProperty("item", item));
        }

        /// <summary>断りの文の一部。</summary>
        /// <param name="delta">届く断りの文。</param>
        internal static string Refusal(string delta)
        {
            return Create("response.refusal.delta", new JProperty("output_index", 0), new JProperty("delta", delta));
        }

        /// <summary>答えの終わり。</summary>
        /// <param name="inputTokens">入力のトークン数。</param>
        /// <param name="outputTokens">出力のトークン数。</param>
        internal static string Completed(int inputTokens = 1, int outputTokens = 1)
        {
            var response = new JObject { ["status"] = "completed", ["usage"] = Usage(inputTokens, outputTokens) };
            return Create("response.completed", new JProperty("response", response));
        }

        /// <summary>途中で終わった答えの終わり。</summary>
        /// <param name="reason">途中で終わった理由の名前。</param>
        /// <param name="inputTokens">入力のトークン数。</param>
        /// <param name="outputTokens">出力のトークン数。</param>
        internal static string Incomplete(string reason, int inputTokens = 1, int outputTokens = 1)
        {
            var response = new JObject
            {
                ["status"] = "incomplete",
                ["incomplete_details"] = new JObject { ["reason"] = reason },
                ["usage"] = Usage(inputTokens, outputTokens)
            };
            return Create("response.incomplete", new JProperty("response", response));
        }

        /// <summary>答えを作れなかった知らせ。</summary>
        /// <param name="code">誤りの名前。</param>
        /// <param name="message">誤りの説明。</param>
        internal static string Failed(string code, string message = "failed")
        {
            var response = new JObject { ["status"] = "failed", ["error"] = new JObject { ["code"] = code, ["message"] = message } };
            return Create("response.failed", new JProperty("response", response));
        }

        /// <summary>誤りの知らせ。</summary>
        /// <param name="code">誤りの名前。</param>
        /// <param name="message">誤りの説明。</param>
        internal static string Error(string code, string message = "error")
        {
            return Create("error", new JProperty("code", code), new JProperty("message", message), new JProperty("param", null));
        }

        static JObject Usage(int inputTokens, int outputTokens)
        {
            return new JObject
            {
                ["input_tokens"] = inputTokens,
                ["output_tokens"] = outputTokens,
                ["total_tokens"] = inputTokens + outputTokens
            };
        }

        static string Create(string type, params JProperty[] properties)
        {
            return new JObject(new JProperty("type", type), properties).ToString(Formatting.None);
        }
    }
}
