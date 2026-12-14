using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm.Tests.Player;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>最後まで届いた答えを、正しく受け取れることを確かめる。</summary>
    public sealed class LanguageModelAnswerTests
    {
        const string DateLikeText = "2026-12-13T09:00:00+09:00";

        /// <summary>途中経過の発言は、渡される文章にも全文にも入らない。</summary>
        [Test]
        public async Task StreamTextAsync_WithCommentary_ReturnsOnlyFinalAnswer()
        {
            var (pieces, answer) = await StreamAsync(
                FakeEvents.MessageAdded("commentary", 0),
                FakeEvents.Text("確認しています", 0),
                FakeEvents.MessageAdded("final_answer", 1),
                FakeEvents.Text("晴れ", 1),
                FakeEvents.Text("です", 1),
                FakeEvents.Completed());

            Assert.That(pieces, Is.EqualTo(new[] { "晴れ", "です" }));
            Assert.That(answer.Text, Is.EqualTo("晴れです"));
        }

        /// <summary>日付の形をした文章も、同じ文字のまま受け取る。</summary>
        [Test]
        public async Task StreamTextAsync_DateLikeText_StaysSame()
        {
            var (pieces, answer) = await StreamAsync(FakeEvents.Text(DateLikeText), FakeEvents.Completed());

            Assert.That(pieces, Is.EqualTo(new[] { DateLikeText }));
            Assert.That(answer.Text, Is.EqualTo(DateLikeText));
        }

        /// <summary>知らない種類の知らせは、読み飛ばす。</summary>
        [Test]
        public async Task StreamTextAsync_UnknownEvent_IsIgnored()
        {
            var (_, answer) = await StreamAsync(
                @"{""type"":""response.something_new"",""delta"":""混ざらない""}", FakeEvents.Text("はい"), FakeEvents.Completed());

            Assert.That(answer.Text, Is.EqualTo("はい"));
        }

        /// <summary>接続先が知らせた量が、結果に入る。</summary>
        [Test]
        public async Task StreamTextAsync_Completed_ReturnsUsage()
        {
            var (_, answer) = await StreamAsync(FakeEvents.Text("はい"), FakeEvents.Completed(120, 30));

            Assert.That(answer.Usage.InputTokens, Is.EqualTo(120));
            Assert.That(answer.Usage.OutputTokens, Is.EqualTo(30));
        }

        /// <summary>渡されるたびの処理も、終わったあとの続きも、メインスレッドで動く。</summary>
        [Test]
        public async Task StreamTextAsync_FromMainThread_StaysOnMainThread()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("一"), FakeEvents.Text("二"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);
            var onMainThread = new List<bool>();

            await connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), _ => onMainThread.Add(PlayerLoopHelper.IsMainThread), CancellationToken.None);
            onMainThread.Add(PlayerLoopHelper.IsMainThread);

            Assert.That(onMainThread, Is.EqualTo(new[] { true, true, true }));
        }

        /// <summary>使った量が数として読めなければ、0 ではなく、分からないことにする。番号が読めなくても、文章は受け取れる。</summary>
        /// <param name="usage">接続先が知らせる、数として読めない使った量の JSON。</param>
        [TestCase("{}")]
        [TestCase(@"{""input_tokens"":12}")]
        [TestCase(@"{""input_tokens"":""many"",""output_tokens"":3}")]
        [TestCase(@"{""input_tokens"":99999999999,""output_tokens"":3}")]
        public async Task StreamTextAsync_UnreadableNumbers_LeavesUsageUnknown(string usage)
        {
            using var server = new FakeServer(call => call.SendEventsAsync(
                @"{""type"":""response.output_text.delta"",""output_index"":""first"",""delta"":""はい""}",
                $@"{{""type"":""response.completed"",""response"":{{""usage"":{usage}}}}}"));
            using var connection = LlmSamples.Connect(server);

            var answer = await connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None);

            Assert.That(answer.Text, Is.EqualTo("はい"));
            Assert.That(answer.Usage, Is.Null);
        }

        /// <summary>受け取る処理が投げたエラーは、そのまま届き、続きは渡されず、受信も終わる。</summary>
        [Test]
        public async Task StreamTextAsync_ReceiverThrows_StopsReceiving()
        {
            var closed = new TaskCompletionSource<bool>();
            using var server = new FakeServer(async call =>
            {
                await call.StartEventsAsync();
                await call.SendEventAsync(FakeEvents.Text("一"));
                await call.SendEventAsync(FakeEvents.Text("二"));
                await call.WaitForCloseAsync();
                closed.SetResult(true);
            });
            using var connection = LlmSamples.Connect(server);
            var received = new List<string>();

            void ThrowAtFirst(string text)
            {
                received.Add(text);
                throw new FormatException("受け取れない");
            }

            var error = await AsyncAssert.ThrowsAsync<FormatException>(async () =>
                await connection.CreateLanguageModel("test-model").StreamTextAsync(LlmSamples.Request(), ThrowAtFirst, CancellationToken.None));

            Assert.That(error.Message, Is.EqualTo("受け取れない"));
            Assert.That(received, Is.EqualTo(new[] { "一" }));
            await AsyncAssert.CompletesWithinAsync(closed.Task, TimeSpan.FromSeconds(1));
        }

        /// <summary>メインスレッドの外から頼むと、何も送らずに断る。</summary>
        [Test]
        public async Task AnyRequest_FromWorkerThread_SendsNothing()
        {
            using var server = new FakeServer(call => call.SendEventsAsync(FakeEvents.Text("{}"), FakeEvents.Completed()));
            using var connection = LlmSamples.Connect(server);
            var model = connection.CreateLanguageModel("test-model");

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => UniTask.RunOnThreadPool(async () =>
                await model.StreamTextAsync(LlmSamples.Request(), _ => { }, CancellationToken.None)));
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => UniTask.RunOnThreadPool(async () =>
                await model.GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None)));

            Assert.That(server.Calls, Is.Empty);
        }

        /// <summary>JSON の答えを、同じ文のまま受け取る。</summary>
        [Test]
        public async Task GenerateJsonAsync_ValidJson_ReturnsSameText()
        {
            var answer = await GenerateAsync(FakeEvents.Text(@"{""scores"""), FakeEvents.Text(":[3,7]}"), FakeEvents.Completed(120, 30));

            Assert.That(answer.Text, Is.EqualTo(@"{""scores"":[3,7]}"));
            Assert.That(answer.Usage.OutputTokens, Is.EqualTo(30));
        }

        /// <summary>JSON として読めない答えは、使えない答えになる。量は分かり、答えの中身はエラーに出ない。</summary>
        /// <param name="text">JSON として読めない答えの文。</param>
        [TestCase(@"{""himitsu"":ひみつ}")]
        [TestCase(@"{""himitsu"":1")]
        [TestCase(@"{""himitsu"":1} himitsu")]
        public async Task GenerateJsonAsync_BrokenJson_IsUnusable(string text)
        {
            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () =>
                await GenerateAsync(FakeEvents.Text(text), FakeEvents.Completed(120, 30)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.Usage.InputTokens, Is.EqualTo(120));
            Assert.That(error.ToString(), Does.Not.Contain("himitsu").And.Not.Contains("ひ"));
        }

        static async Task<(List<string> Pieces, LanguageModelAnswer Answer)> StreamAsync(params string[] events)
        {
            using var server = new FakeServer(call => call.SendEventsAsync(events));
            using var connection = LlmSamples.Connect(server);
            var pieces = new List<string>();

            var answer = await connection.CreateLanguageModel("test-model")
                .StreamTextAsync(LlmSamples.Request(), pieces.Add, CancellationToken.None);

            return (pieces, answer);
        }

        static async UniTask<LanguageModelAnswer> GenerateAsync(params string[] events)
        {
            using var server = new FakeServer(call => call.SendEventsAsync(events));
            using var connection = LlmSamples.Connect(server);

            return await connection.CreateLanguageModel("test-model")
                .GenerateJsonAsync(LlmSamples.Request(), LlmSamples.ScoresFormat, CancellationToken.None);
        }
    }
}
