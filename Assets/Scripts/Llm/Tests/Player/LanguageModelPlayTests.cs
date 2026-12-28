using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Llm.Tests.Player
{
    /// <summary>再生中と、ビルドしたプレイヤーの中で、画面を止めずに答えを受け取れることを確かめる。</summary>
    public sealed class LanguageModelPlayTests
    {
        /// <summary>終わりを待たずに、届いた部分から順に受け取り、最後に全文を受け取る。</summary>
        [Test]
        public async Task StreamTextAsync_PiecesSentApart_ArriveBeforeNext()
        {
            var sentences = new[] { "土星の", "環は", "氷です。" };
            using var arrived = new SemaphoreSlim(0);
            using var server = new FakeServer(call => call.SendTextsAsync(sentences, () => arrived.WaitAsync()));
            using var connection = LlmSamples.Connect(server);
            var pieces = new List<string>();

            void Receive(string text)
            {
                pieces.Add(text);
                arrived.Release();
            }

            var answer = await connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), Receive, CancellationToken.None);

            Assert.That(pieces, Is.EqualTo(sentences));
            Assert.That(answer.Text, Is.EqualTo("土星の環は氷です。"));
        }

        /// <summary>300 個の部分を続けて受け取っても、1 フレームに 1 個ずつにはならない。</summary>
        [Test]
        public async Task StreamTextAsync_ManyPieces_DoesNotWaitFramePerPiece()
        {
            const int count = 300;
            var expected = Enumerable.Range(0, count).Select(number => $"{number},").ToArray();
            var events = expected.Select(text => FakeEvents.Text(text)).Append(FakeEvents.Completed()).ToArray();
            using var server = new FakeServer(call => call.SendEventsAsync(events));
            using var connection = LlmSamples.Connect(server);
            var pieces = new List<string>();
            var frames = new HashSet<int>();

            void Receive(string text)
            {
                pieces.Add(text);
                frames.Add(Time.frameCount);
            }

            await connection.CreateLanguageModel("test-model").StreamTextAsync(LlmSamples.Request(), Receive, CancellationToken.None);

            Assert.That(pieces, Is.EqualTo(expected));
            Assert.That(frames.Count, Is.LessThan(count / 3));
        }

        /// <summary>応答を 1 秒待っている間も、フレームが進む。</summary>
        [Test]
        public async Task GenerateJsonAsync_WhileWaiting_KeepsFramesRunning()
        {
            using var server = new FakeServer(async call =>
            {
                await Task.Delay(TimeSpan.FromSeconds(1));
                await call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed());
            });
            using var connection = LlmSamples.Connect(server);
            var longestFrame = 0f;

            var generating = connection.CreateLanguageModel("test-model")
                .GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None).Preserve();
            var frames = 0;
            while (generating.Status == UniTaskStatus.Pending)
            {
                await UniTask.Yield();
                longestFrame = Mathf.Max(longestFrame, Time.unscaledDeltaTime);
                frames++;
            }

            await generating;
            Assert.That(frames, Is.GreaterThan(10));
            Assert.That(longestFrame, Is.LessThan(0.5f));
        }

        /// <summary>少しずつ届く文章の途中で JSON の答えを頼んでも、文章が終わる前に返る。</summary>
        [Test]
        public async Task GenerateJsonAsync_WhileStreaming_ReturnsBeforeAnswerEnds()
        {
            var answered = new TaskCompletionSource<bool>();
            using var server = new FakeServer(call => call.Json["text"] != null
                ? call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed())
                : call.SendTextsAsync(new[] { "星の", "話" }, () => answered.Task));
            using var connection = LlmSamples.Connect(server);
            var model = connection.CreateLanguageModel("test-model");
            var started = new TaskCompletionSource<bool>();

            var streaming = model
                .StreamTextAsync(LlmSamples.Request(), _ => started.TrySetResult(true), CancellationToken.None).AsTask();
            await started.Task;
            var json = await model.GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None);
            var wasStreaming = !streaming.IsCompleted;
            answered.SetResult(true);
            var text = await streaming;

            Assert.That(wasStreaming, Is.True);
            Assert.That(json.Text, Is.EqualTo("{}"));
            Assert.That(text.Text, Is.EqualTo("星の話"));
        }
    }
}
