using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>同じキャラクターへの発言に、届いた順に 1 つずつ答えることを確かめる。</summary>
    public sealed class ConversationalistOrderTests
    {
        ConversationSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await ConversationSandbox.CreateAsync();
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>返事の途中で届いた発言は、前の返事が終わるまで保存も頼みもされず、終わると、前のやり取りを踏まえて頼まれる。</summary>
        [Test]
        public async Task ReplyAsync_SecondWhileReplying_WaitsAndSeesFirstExchange()
        {
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply("図鑑を読むよ。");
            var first = sandbox.SayAsync("おはよう");
            await sandbox.Model.WaitForCallsAsync(1);

            var second = sandbox.SayAsync("今日は何するの");
            await sandbox.SettleAsync();
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう" }));

            held.Send("おはよう。");
            held.Finish();
            await first;
            await second;

            Assert.That(sandbox.Model.Calls[1].Messages, Is.EqualTo(new[]
            {
                (ChatRole.User, "おはよう"), (ChatRole.Assistant, "おはよう。"), (ChatRole.User, "今日は何するの")
            }));
            Assert.That(
                await sandbox.HistoryTextsAsync(),
                Is.EqualTo(new[] { "おはよう", "おはよう。", "今日は何するの", "図鑑を読むよ。" }));
        }

        /// <summary>前の返事が失敗しても、待っていた発言は頼まれ、その頼みには前の利用者の発言が入る。</summary>
        [Test]
        public async Task ReplyAsync_FirstFails_SecondProceeds()
        {
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply("聞こえてるよ。");
            var first = sandbox.SayAsync("おはよう");
            await sandbox.Model.WaitForCallsAsync(1);
            var second = sandbox.SayAsync("聞こえてる？");

            held.Fail(new LlmException(LlmFailureKind.Temporary, "つながりません。"));
            await AsyncAssert.ThrowsAsync<LlmException>(async () => await first);
            var reply = await second;

            Assert.That(reply.Text, Is.EqualTo("聞こえてるよ。"));
            Assert.That(
                sandbox.Model.Calls[1].Messages,
                Is.EqualTo(new[] { (ChatRole.User, "おはよう"), (ChatRole.User, "聞こえてる？") }));
        }

        /// <summary>ほかのキャラクターへの発言は、待たずに答える。</summary>
        [Test]
        public async Task ReplyAsync_OtherPersona_DoesNotWait()
        {
            var other = PersonaSamples.Create(name: "ソラ");
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply("やあ。");
            var first = sandbox.SayAsync("おはよう");
            await sandbox.Model.WaitForCallsAsync(1);

            var reply = await sandbox.SayAsync("こんにちは", persona: other);

            Assert.That(reply.PersonaId, Is.EqualTo(other.Id));
            Assert.That(await sandbox.HistoryTextsAsync(other), Is.EqualTo(new[] { "こんにちは", "やあ。" }));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう" }));

            held.Send("おはよう。");
            held.Finish();
            await first;
        }

        /// <summary>続けて届いた 3 つの発言は、届いた順に頼まれ、その順に保存される。</summary>
        [Test]
        public async Task ReplyAsync_ThreeUtterances_AreAnsweredInArrivalOrder()
        {
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply("2 への返事");
            sandbox.Model.Reply("3 への返事");
            var first = sandbox.SayAsync("1");
            var second = sandbox.SayAsync("2");
            var third = sandbox.SayAsync("3");
            await sandbox.Model.WaitForCallsAsync(1);

            held.Send("1 への返事");
            held.Finish();
            var replies = new[] { await first, await second, await third };

            Assert.That(replies.Select(reply => reply.Text), Is.EqualTo(new[] { "1 への返事", "2 への返事", "3 への返事" }));
            Assert.That(sandbox.Model.Calls.Select(call => call.Messages.Last().Text), Is.EqualTo(new[] { "1", "2", "3" }));
            Assert.That(
                await sandbox.HistoryTextsAsync(),
                Is.EqualTo(new[] { "1", "1 への返事", "2", "2 への返事", "3", "3 への返事" }));
        }

        /// <summary>待っている間に取り消された発言は、保存も頼みもされず、後ろの発言に、前の発言を追い越させない。</summary>
        [Test]
        public async Task ReplyAsync_CanceledWhileWaiting_DoesNotLetLaterOnePass()
        {
            using var canceling = new CancellationTokenSource();
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply("3 への返事");
            var first = sandbox.SayAsync("1");
            await sandbox.Model.WaitForCallsAsync(1);
            var second = sandbox.SayAsync("2", cancellationToken: canceling.Token);
            var third = sandbox.SayAsync("3");

            canceling.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await second);
            await sandbox.SettleAsync();
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "1" }));

            held.Send("1 への返事");
            held.Finish();
            await first;
            await third;

            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "1", "1 への返事", "3", "3 への返事" }));
        }
    }
}
