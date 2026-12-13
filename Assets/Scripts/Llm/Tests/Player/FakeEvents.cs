using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>OpenAI が少しずつの答えで送る知らせを作る。</summary>
    internal static class FakeEvents
    {
        /// <summary>文章の一部。</summary>
        internal static string Text(string delta, int outputIndex = 0)
        {
            return Create("response.output_text.delta", new JProperty("output_index", outputIndex), new JProperty("delta", delta));
        }

        /// <summary>発言の始まり。</summary>
        /// <param name="phase">途中経過なら commentary、最後の答えなら final_answer。</param>
        internal static string MessageAdded(string phase, int outputIndex)
        {
            var item = new JObject { ["type"] = "message", ["phase"] = phase };
            return Create("response.output_item.added", new JProperty("output_index", outputIndex), new JProperty("item", item));
        }

        /// <summary>断りの文の一部。</summary>
        internal static string Refusal(string delta)
        {
            return Create("response.refusal.delta", new JProperty("output_index", 0), new JProperty("delta", delta));
        }

        /// <summary>答えの終わり。</summary>
        internal static string Completed(int inputTokens = 1, int outputTokens = 1)
        {
            var response = new JObject { ["status"] = "completed", ["usage"] = Usage(inputTokens, outputTokens) };
            return Create("response.completed", new JProperty("response", response));
        }

        /// <summary>途中で終わった答えの終わり。</summary>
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
        internal static string Failed(string code, string message = "failed")
        {
            var response = new JObject { ["status"] = "failed", ["error"] = new JObject { ["code"] = code, ["message"] = message } };
            return Create("response.failed", new JProperty("response", response));
        }

        /// <summary>誤りの知らせ。</summary>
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
