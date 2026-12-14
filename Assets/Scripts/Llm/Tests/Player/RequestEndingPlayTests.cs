using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>答えの途中で止めたときや、答えが止まったときに、決めた時間のうちに終わることを確かめる。</summary>
    [Timeout(TestLimitMilliseconds)]
    public sealed class RequestEndingPlayTests
    {
        const int TestLimitMilliseconds = 10000;

        static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);
        static readonly TimeSpan ShortSilence = TimeSpan.FromMilliseconds(600);

        /// <summary>続きが届かない間に取り消すと、1 秒以内に終わり、接続も閉じる。</summary>
        [Test]
        public async Task StreamTextAsync_CanceledWhileStalled_EndsWithinOneSecond()
        {
            using var stalled = new StalledServer();
            using var connection = LlmSamples.Connect(stalled.Server);
            using var cancellation = new CancellationTokenSource();

            var streaming = StreamAsync(connection, stalled, cancellation.Token);
            await stalled.FirstPieceReceived;
            var watch = Stopwatch.StartNew();
            cancellation.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => streaming);
            Assert.That(watch.Elapsed, Is.LessThan(OneSecond));
            await AsyncAssert.CompletesWithinAsync(stalled.ClosedByClient, OneSecond);
            Assert.That(stalled.Pieces, Is.EqualTo(new[] { "一" }));
        }

        /// <summary>応答が始まる前に取り消しても、1 秒以内に終わり、接続も閉じる。</summary>
        [Test]
        public async Task GenerateJsonAsync_CanceledBeforeResponse_EndsWithinOneSecond()
        {
            var arrived = new TaskCompletionSource<bool>();
            var closed = new TaskCompletionSource<bool>();
            using var server = new FakeServer(async call =>
            {
                arrived.SetResult(true);
                await call.WaitForCloseAsync();
                closed.SetResult(true);
            });
            using var connection = LlmSamples.Connect(server);
            using var cancellation = new CancellationTokenSource();

            var generating = connection.CreateLanguageModel("test-model")
                .GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, cancellation.Token).AsUniTask();
            await arrived.Task;
            var watch = Stopwatch.StartNew();
            cancellation.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => generating);
            Assert.That(watch.Elapsed, Is.LessThan(OneSecond));
            await AsyncAssert.CompletesWithinAsync(closed.Task, OneSecond);
        }

        /// <summary>答えの途中で接続を閉じると、1 秒以内に取り消しとして終わる。</summary>
        [Test]
        public async Task Dispose_WhileStreaming_EndsAsCanceled()
        {
            using var stalled = new StalledServer();
            var connection = LlmSamples.Connect(stalled.Server);

            var streaming = StreamAsync(connection, stalled, CancellationToken.None);
            await stalled.FirstPieceReceived;
            var watch = Stopwatch.StartNew();
            connection.Dispose();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => streaming);
            Assert.That(watch.Elapsed, Is.LessThan(OneSecond));
            await AsyncAssert.CompletesWithinAsync(stalled.ClosedByClient, OneSecond);
            Assert.That(stalled.Pieces, Is.EqualTo(new[] { "一" }));
        }

        /// <summary>途中で何も届かなくなると、上限の時間で、待てば直る失敗になり、接続も閉じる。</summary>
        [Test]
        public async Task StreamTextAsync_Stalled_FailsAtSilenceLimit()
        {
            using var stalled = new StalledServer();
            using var connection = LlmSamples.Connect(stalled.Server, ShortSilence);

            var streaming = StreamAsync(connection, stalled, CancellationToken.None);
            await stalled.FirstPieceReceived;
            var watch = Stopwatch.StartNew();

            var error = await AsyncAssert.ThrowsAsync<LlmException>(() => streaming);
            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
            Assert.That(watch.Elapsed, Is.LessThan(ShortSilence + OneSecond));
            await AsyncAssert.CompletesWithinAsync(stalled.ClosedByClient, OneSecond);
        }

        /// <summary>応答が始まらないままでも、上限の時間で、待てば直る失敗になる。</summary>
        [Test]
        public async Task GenerateJsonAsync_NoResponse_FailsAtSilenceLimit()
        {
            using var server = new FakeServer(call => call.WaitForCloseAsync());
            using var connection = LlmSamples.Connect(server, ShortSilence);
            var watch = Stopwatch.StartNew();

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await connection.CreateLanguageModel("test-model")
                .GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
            Assert.That(watch.Elapsed, Is.LessThan(ShortSilence + OneSecond));
        }

        /// <summary>上限より短い間隔で届き続ければ、全体で上限を超えても、最後まで受け取れる。</summary>
        [Test]
        public async Task StreamTextAsync_SlowButSteady_Succeeds()
        {
            const int count = 6;
            var interval = TimeSpan.FromMilliseconds(250);
            using var server = new FakeServer(call => call.SendTextsAsync(Enumerable.Repeat("あ", count), () => Task.Delay(interval)));
            using var connection = LlmSamples.Connect(server, ShortSilence);

            var answer = await connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None);

            Assert.That(answer.Text, Has.Length.EqualTo(count));
        }

        /// <summary>終わりの知らせが届けば、接続先が接続を開いたままでも、待たずに終わる。</summary>
        [Test]
        public async Task StreamTextAsync_CompletedButOpen_ReturnsAtOnce()
        {
            using var server = new FakeServer(async call =>
            {
                await call.StartEventsAsync();
                await call.SendEventAsync(FakeEvents.Text("はい"));
                await call.SendEventAsync(FakeEvents.Completed());
                await call.WaitForCloseAsync();
            });
            using var connection = LlmSamples.Connect(server);

            var streaming = connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None).AsTask();

            await AsyncAssert.CompletesWithinAsync(streaming, TimeSpan.FromSeconds(3));
        }

        /// <summary>8 つの頼みは、1 つ目の答えを待たずに、すべて接続先に届く。</summary>
        [Test]
        public async Task AnyRequest_EightAtOnce_AllArriveBeforeFirstAnswer()
        {
            const int count = 8;
            var arrived = 0;
            var allArrived = new TaskCompletionSource<bool>();
            using var server = new FakeServer(async call =>
            {
                if (Interlocked.Increment(ref arrived) == count) allArrived.SetResult(true);
                await allArrived.Task;
                await call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed());
            });
            using var connection = LlmSamples.Connect(server);
            var model = connection.CreateLanguageModel("test-model");

            var requests = Enumerable.Range(0, count)
                .Select(_ => model.GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None).AsTask())
                .ToArray();

            await AsyncAssert.CompletesWithinAsync(Task.WhenAll(requests), TimeSpan.FromSeconds(5));
        }

        static UniTask StreamAsync(OpenAIConnection connection, StalledServer stalled, CancellationToken cancellationToken)
        {
            return connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), stalled.Receive, cancellationToken).AsUniTask();
        }

        /// <summary>1 つ目の部分だけを送り、あとは接続を開いたまま何も送らない接続先。</summary>
        sealed class StalledServer : IDisposable
        {
            readonly TaskCompletionSource<bool> closedByClient = new TaskCompletionSource<bool>();
            readonly TaskCompletionSource<bool> firstPieceReceived = new TaskCompletionSource<bool>();

            /// <summary>待ち始める。</summary>
            internal StalledServer()
            {
                Server = new FakeServer(RespondAsync);
            }

            /// <summary>つなぐ相手。</summary>
            internal FakeServer Server { get; }

            /// <summary>受け取った部分。</summary>
            internal List<string> Pieces { get; } = new List<string>();

            /// <summary>1 つ目の部分を受け取ったら終わる。</summary>
            internal Task FirstPieceReceived => firstPieceReceived.Task;

            /// <summary>頼んだ側が接続を閉じたら終わる。</summary>
            internal Task ClosedByClient => closedByClient.Task;

            /// <summary>部分を受け取る。</summary>
            /// <param name="text">届いた部分。</param>
            internal void Receive(string text)
            {
                Pieces.Add(text);
                firstPieceReceived.TrySetResult(true);
            }

            /// <summary>待つのをやめる。</summary>
            public void Dispose()
            {
                Server.Dispose();
            }

            async Task RespondAsync(FakeServerCall call)
            {
                await call.StartEventsAsync();
                await call.SendEventAsync(FakeEvents.Text("一"));
                await call.WaitForCloseAsync();
                closedByClient.TrySetResult(true);
            }
        }
    }
}
