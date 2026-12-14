using System;
using System.Linq;
using Newtonsoft.Json.Linq;

namespace Hmcs.Llm.OpenAI
{
    /// <summary>文章と JSON の答えを頼むときに送る JSON を作る。</summary>
    internal static class ResponsesBody
    {
        /// <summary>頼みを、OpenAI に送る形にする。</summary>
        /// <param name="modelName">OpenAI のモデルの名前。</param>
        /// <param name="request">送る頼み。</param>
        /// <param name="format">JSON の答えの形。文章を頼むときは null。</param>
        /// <exception cref="ArgumentException">形が JSON として読めない。</exception>
        internal static JObject Create(string modelName, LanguageModelRequest request, JsonAnswerFormat format)
        {
            var body = new JObject
            {
                ["model"] = modelName,
                ["instructions"] = request.Instructions,
                ["input"] = new JArray(request.Messages.Select(CreateMessage)),
                ["stream"] = true,
                ["store"] = false
            };
            if (format != null) body["text"] = new JObject { ["format"] = CreateFormat(format) };

            return body;
        }

        static JObject CreateMessage(ChatMessage message)
        {
            return new JObject
            {
                ["role"] = message.Role == ChatRole.User ? "user" : "assistant",
                ["content"] = message.Text
            };
        }

        static JObject CreateFormat(JsonAnswerFormat format)
        {
            return new JObject
            {
                ["type"] = "json_schema",
                ["name"] = format.Name,
                ["strict"] = true,
                ["schema"] = OpenAIJson.ReadObject(format.Schema)
                    ?? throw new ArgumentException("JSON Schema が、JSON のオブジェクトとして読めません。", nameof(format))
            };
        }
    }
}
