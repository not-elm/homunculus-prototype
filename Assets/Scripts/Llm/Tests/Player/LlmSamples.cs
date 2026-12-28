using System;
using Hmcs.Llm.OpenAI;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>テストで繰り返し使う、接続と頼み。</summary>
    internal static class LlmSamples
    {
        /// <summary>テストで、頼みに付ける鍵。</summary>
        internal const string AccessToken = "test-token-0123456789";

        static readonly TimeSpan LongSilenceLimit = TimeSpan.FromSeconds(30);

        /// <summary>整数の並び scores を持つ、JSON の答えの形。</summary>
        internal static JsonAnswerFormat ScoresFormat => new JsonAnswerFormat("scores", @"{
            ""type"": ""object"",
            ""properties"": { ""scores"": { ""type"": ""array"", ""items"": { ""type"": ""integer"" } } },
            ""required"": [""scores""],
            ""additionalProperties"": false
        }");

        /// <summary>偽の接続先につなぐ。</summary>
        /// <param name="server">つなぐ、偽の接続先。</param>
        /// <param name="silenceLimit">何も届かないまま待つ時間の上限。決めなければ、テストの中では超えない長さにする。</param>
        internal static OpenAIConnection Connect(FakeServer server, TimeSpan? silenceLimit = null)
        {
            return new OpenAIConnection(new FixedAccess(AccessToken), server.Address, silenceLimit ?? LongSilenceLimit);
        }

        /// <summary>利用者の発言が 1 つだけの頼みを作る。</summary>
        /// <param name="text">利用者の発言の文。</param>
        internal static LanguageModelRequest Request(string text = "こんにちは")
        {
            return new LanguageModelRequest("短く答える", new[] { new ChatMessage(ChatRole.User, text) });
        }
    }
}
