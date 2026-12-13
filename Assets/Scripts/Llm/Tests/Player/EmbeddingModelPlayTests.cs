using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.OpenAI;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>埋め込みも、途中で止められ、会話と同時に頼めることを確かめる。</summary>
    [Timeout(TestLimitMilliseconds)]
    public sealed class EmbeddingModelPlayTests
    {
        const int TestLimitMilliseconds = 10000;

        static readonly TimeSpan OneSecond = TimeSpan.FromSeconds(1);
        static readonly TimeSpan ShortSilence = TimeSpan.FromMilliseconds(600);

        /// <summary>少しずつ届く文章の途中で頼んでも、文章が終わる前に結果が返る。</summary>
        [Test]
        public async Task EmbedAsync_WhileStreaming_ReturnsBeforeAnswerEnds()
        {
            var embedded = new TaskCompletionSource<bool>();
            using var server = new FakeServer(call => call.Head.Contains("/embeddings ")
                ? FakeEmbeddings.AnswerAsync(call)
                : call.SendTextsAsync(new[] { "星の", "話" }, () => embedded.Task));
            using var connection = LlmSamples.Connect(server);
            var started = new TaskCompletionSource<bool>();

            var streaming = connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), _ => started.TrySetResult(true), CancellationToken.None).AsTask();
            await started.Task;
            var result = await EmbedAsync(connection, CancellationToken.None);
            var wasStreaming = !streaming.IsCompleted;
            embedded.SetResult(true);
            var answer = await streaming;

            Assert.That(wasStreaming, Is.True);
            Assert.That(result.Vectors.Count, Is.EqualTo(1));
            Assert.That(answer.Text, Is.EqualTo("星の話"));
        }

        /// <summary>本文の途中で止まっている間に取り消すと、1 秒以内に終わり、接続も閉じる。</summary>
        [Test]
        public async Task EmbedAsync_CanceledWhileStalled_EndsWithinOneSecond()
        {
            var (server, stalled, closed) = StartStalledServer();
            using var _ = server;
            using var connection = LlmSamples.Connect(server);
            using var cancellation = new CancellationTokenSource();

            var embedding = EmbedAsync(connection, cancellation.Token).AsUniTask();
            await stalled;
            var watch = Stopwatch.StartNew();
            cancellation.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => embedding);
            Assert.That(watch.Elapsed, Is.LessThan(OneSecond));
            await AsyncAssert.CompletesWithinAsync(closed, OneSecond);
        }

        /// <summary>本文の途中で接続を閉じると、1 秒以内に取り消しとして終わる。</summary>
        [Test]
        public async Task Dispose_WhileEmbedding_EndsAsCanceled()
        {
            var (server, stalled, closed) = StartStalledServer();
            using var _ = server;
            var connection = LlmSamples.Connect(server);

            var embedding = EmbedAsync(connection, CancellationToken.None).AsUniTask();
            await stalled;
            var watch = Stopwatch.StartNew();
            connection.Dispose();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => embedding);
            Assert.That(watch.Elapsed, Is.LessThan(OneSecond));
            await AsyncAssert.CompletesWithinAsync(closed, OneSecond);
        }

        /// <summary>本文の途中で何も届かなくなると、上限の時間で、待てば直る失敗になる。</summary>
        [Test]
        public async Task EmbedAsync_Stalled_FailsAtSilenceLimit()
        {
            var (server, _, closed) = StartStalledServer();
            using var running = server;
            using var connection = LlmSamples.Connect(server, ShortSilence);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(() => EmbedAsync(connection, CancellationToken.None).AsUniTask());

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.Temporary));
            await AsyncAssert.CompletesWithinAsync(closed, OneSecond);
        }

        static UniTask<EmbeddingResult> EmbedAsync(OpenAIConnection connection, CancellationToken cancellationToken)
        {
            return connection.CreateEmbeddingModel("test-embedding", FakeEmbeddings.Dimensions).EmbedAsync(new[] { "星" }, cancellationToken);
        }

        /// <summary>本文の途中までを送り、あとは接続を開いたまま何も送らない接続先を作る。</summary>
        static (FakeServer Server, Task Stalled, Task ClosedByClient) StartStalledServer()
        {
            var stalled = new TaskCompletionSource<bool>();
            var closed = new TaskCompletionSource<bool>();
            var server = new FakeServer(async call =>
            {
                await call.SendPartAsync("{\"data\":[");
                stalled.SetResult(true);
                await call.WaitForCloseAsync();
                closed.SetResult(true);
            });
            return (server, stalled.Task, closed.Task);
        }
    }
}
