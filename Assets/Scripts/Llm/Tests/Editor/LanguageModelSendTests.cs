using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm.Tests.Player;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>頼みが、決めたとおりの形で接続先に届くことを確かめる。</summary>
    public sealed class LanguageModelSendTests
    {
        /// <summary>指示の文と発言が、同じ順番と同じ話し手で届く。</summary>
        [Test]
        public async Task StreamTextAsync_Conversation_SendsInOrder()
        {
            var request = new LanguageModelRequest("短く答える", new[]
            {
                new ChatMessage(ChatRole.User, "おはよう"),
                new ChatMessage(ChatRole.Assistant, "おはようございます"),
                new ChatMessage(ChatRole.User, "今日の予定は？")
            });

            var call = await StreamAsync(request);

            Assert.That(call.Head, Does.StartWith("POST /v1/responses ").And.Contains("Authorization: Bearer " + LlmSamples.AccessToken));
            Assert.That((string)call.Json["model"], Is.EqualTo("test-model"));
            Assert.That((string)call.Json["instructions"], Is.EqualTo("短く答える"));
            Assert.That(call.Json["input"].Select(message => $"{message["role"]}:{message["content"]}"), Is.EqualTo(new[]
            {
                "user:おはよう",
                "assistant:おはようございます",
                "user:今日の予定は？"
            }));
        }

        /// <summary>日本語、絵文字、改行が、同じ文字のまま届く。</summary>
        [Test]
        public async Task StreamTextAsync_UnicodeText_SendsSameText()
        {
            const string text = "星座を\n覚えた🌟 \"2026-12-13T09:00:00+09:00\"";

            var call = await StreamAsync(LlmSamples.Request(text));

            Assert.That((string)call.Json["input"][0]["content"], Is.EqualTo(text));
        }

        /// <summary>文章を頼むときも、JSON の答えを頼むときも、保存しない指定が入る。</summary>
        [Test]
        public async Task AnyRequest_Always_AsksNotToStore()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);
            var model = connection.CreateLanguageModel("test-model");

            await model.StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None);
            await model.GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None);

            Assert.That(server.Calls.Select(call => (bool?)call.Json["store"]), Is.EqualTo(new bool?[] { false, false }));
        }

        /// <summary>形を指定すると、必ずその形に合わせる指定が届く。</summary>
        [Test]
        public async Task GenerateJsonAsync_WithFormat_SendsStrictSchema()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);

            await connection.CreateLanguageModel("test-model")
                .GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None);

            var format = server.Calls[0].Json["text"]["format"];
            Assert.That((string)format["type"], Is.EqualTo("json_schema"));
            Assert.That((string)format["name"], Is.EqualTo("scores"));
            Assert.That((bool)format["strict"], Is.True);
            Assert.That(JToken.DeepEquals(format["schema"], JObject.Parse(LlmSamples.ScoresFormat.Schema)), Is.True);
        }

        /// <summary>JSON として読めない形を渡すと、何も送らずに断る。</summary>
        [Test]
        public async Task GenerateJsonAsync_UnreadableSchema_SendsNothing()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);
            var model = connection.CreateLanguageModel("test-model");

            await AsyncAssert.ThrowsAsync<ArgumentException>(async () =>
                await model.GenerateJsonAsync(LlmSamples.Request(), new JsonAnswerFormat("broken", "{"), CancellationToken.None));

            Assert.That(server.Calls, Is.Empty);
        }

        static async Task<FakeServerCall> StreamAsync(LanguageModelRequest request)
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("はい"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);

            await connection.CreateLanguageModel("test-model").StreamTextAsync(request, _ => { }, CancellationToken.None);

            return server.Calls.Single();
        }
    }
}
