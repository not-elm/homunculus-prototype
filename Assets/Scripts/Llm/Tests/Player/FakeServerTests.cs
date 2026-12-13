using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>ほかのテストが頼る偽の接続先が、決めたとおりに動くことを、<see cref="HttpClient"/> で直接つないで確かめる。</summary>
    public sealed class FakeServerTests
    {
        /// <summary>次を送る前の部分が、先に届く。</summary>
        [Test]
        public async Task SendEventAsync_BeforeNextEvent_ArrivesFirst()
        {
            var firstArrived = new TaskCompletionSource<bool>();
            using var server = new FakeServer(async call =>
            {
                await call.StartEventsAsync();
                await call.SendEventAsync(FakeEvents.Text("一"));
                await firstArrived.Task;
                await call.SendEventAsync(FakeEvents.Text("二"));
                await call.EndEventsAsync();
            });
            using var client = new HttpClient();

            using var response = await PostAsync(client, server);
            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync());
            var type = await reader.ReadLineAsync();
            var first = await reader.ReadLineAsync();
            firstArrived.SetResult(true);
            var rest = await reader.ReadToEndAsync();

            Assert.That(type, Is.EqualTo("event: response.output_text.delta"));
            Assert.That(first, Does.StartWith("data: {").And.Contains("一"));
            Assert.That(rest, Does.Contain("二"));
        }

        /// <summary>届いた頼みの 1 行目、ヘッダー、本文が記録される。</summary>
        [Test]
        public async Task Calls_AfterRequest_RecordsHeadAndBody()
        {
            using var server = new FakeServer(call => call.SendAsync(200, "{}"));
            using var client = new HttpClient();

            using var response = await PostAsync(client, server);

            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("{}"));
            Assert.That(server.Calls.Count, Is.EqualTo(1));
            Assert.That(server.Calls[0].Head, Does.StartWith("POST /v1/test HTTP/1.1").And.Contains("X-Test: 1"));
            Assert.That((string)server.Calls[0].Json["text"], Is.EqualTo("星🌟"));
        }

        static Task<HttpResponseMessage> PostAsync(HttpClient client, FakeServer server)
        {
            var request = new HttpRequestMessage(HttpMethod.Post, server.Address + "test")
            {
                Content = new StringContent("{\"text\":\"星🌟\"}", Encoding.UTF8, "application/json")
            };
            request.Headers.Add("X-Test", "1");
            return client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        }
    }
}
