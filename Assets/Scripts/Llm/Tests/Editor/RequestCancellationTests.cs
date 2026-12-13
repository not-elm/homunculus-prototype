using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>送る前の取り消しと、閉じた接続の扱いを確かめる。</summary>
    public sealed class RequestCancellationTests
    {
        /// <summary>すでに取り消されていれば、何も送らずに取り消しとして終わる。</summary>
        [Test]
        public async Task AnyRequest_AlreadyCanceled_SendsNothing()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);
            var model = connection.CreateLanguageModel("test-model");
            var canceled = new CancellationToken(true);

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () =>
                await model.StreamTextAsync(LlmSamples.Request(), _ => { }, canceled));
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () =>
                await model.GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, canceled));

            Assert.That(server.Calls, Is.Empty);
        }

        /// <summary>部分を受け取る処理の中で取り消すと、すでに届いている続きも渡されない。</summary>
        [Test]
        public async Task StreamTextAsync_CanceledByReceiver_DeliversNoMore()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(
                FakeEvents.Text("一"), FakeEvents.Text("二"), FakeEvents.Text("三"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);
            using var cancellation = new CancellationTokenSource();
            var pieces = new List<string>();

            void CancelAtFirst(string text)
            {
                pieces.Add(text);
                cancellation.Cancel();
            }

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), CancelAtFirst, cancellation.Token));

            Assert.That(pieces, Is.EqualTo(new[] { "一" }));
        }

        /// <summary>閉じたあとに頼むと、何も送らずに、閉じていることを示すエラーになる。</summary>
        [Test]
        public async Task AnyRequest_AfterDispose_SendsNothing()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed()));
            var connection = LlmSamples.Connect(server);
            var model = connection.CreateLanguageModel("test-model");
            connection.Dispose();

            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(async () =>
                await model.StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ObjectDisposedException>(async () =>
                await model.GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None));

            Assert.That(server.Calls, Is.Empty);
        }

        /// <summary>2 回閉じても、エラーにならない。</summary>
        [Test]
        public void Dispose_Twice_DoesNotThrow()
        {
            using var server = new FakeServer(call => call.SendAsync(200, "{}"));
            var connection = LlmSamples.Connect(server);

            connection.Dispose();

            Assert.DoesNotThrow(() => connection.Dispose());
        }
    }
}
