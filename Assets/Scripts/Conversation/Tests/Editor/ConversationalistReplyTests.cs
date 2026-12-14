using System;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>利用者の発言に答えて、やり取りを残すことと、返事を届いたところから渡すことを確かめる。</summary>
    public sealed class ConversationalistReplyTests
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

        /// <summary>利用者の発言と返事が、この順に、それぞれの時刻で保存され、返事が返る。</summary>
        [Test]
        public async Task ReplyAsync_FirstUtterance_SavesBothInOrder()
        {
            var id = sandbox.Persona.Id;
            var held = sandbox.Model.Hold();
            sandbox.Now = AtSecond(13, 10, 0, 5);
            var replying = sandbox.SayAsync("おはよう");
            await sandbox.Model.WaitForCallsAsync(1);

            sandbox.Now = AtSecond(13, 10, 0, 9);
            held.Send("おはよう。よく眠れた？");
            held.Finish();
            var reply = await replying;

            var expected = Character(id, "おはよう。よく眠れた？", AtSecond(13, 10, 0, 9));
            Assert.That(ToTuples(new[] { reply }), Is.EqualTo(ToTuples(new[] { expected })));
            Assert.That(
                ToTuples(await sandbox.HistoryAsync()),
                Is.EqualTo(ToTuples(new[] { User(id, "おはよう", AtSecond(13, 10, 0, 5)), expected })));
        }

        /// <summary>データベースを開き直しても、前のやり取りが、次の頼みに入る。</summary>
        [Test]
        public async Task ReplyAsync_AfterReopen_SendsEarlierExchange()
        {
            sandbox.Model.Reply("おはよう。");
            sandbox.Model.Reply("元気だよ。");
            await sandbox.SayAsync("おはよう");

            await sandbox.ReopenAsync();
            await sandbox.SayAsync("元気？");

            Assert.That(sandbox.Model.Calls[1].Messages, Is.EqualTo(new[]
            {
                (ChatRole.User, "おはよう"), (ChatRole.Assistant, "おはよう。"), (ChatRole.User, "元気？")
            }));
        }

        /// <summary>少しずつ届いた返事を、届いた順に渡す。返る文と保存される文は、つないだものと同じである。</summary>
        [Test]
        public async Task ReplyAsync_ReplyInPieces_PassesEachInOrder()
        {
            sandbox.Model.Reply("おは", "よう。", "よく眠れた？");

            var reply = await sandbox.SayAsync("おはよう");

            Assert.That(sandbox.Received, Is.EqualTo(new[] { "おは", "よう。", "よく眠れた？" }));
            Assert.That(reply.Text, Is.EqualTo("おはよう。よく眠れた？"));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう", "おはよう。よく眠れた？" }));
        }

        /// <summary>返事の前後の空白や改行は、削らずに、そのまま返して保存する。</summary>
        [Test]
        public async Task ReplyAsync_ReplyWithSurroundingSpaces_IsKeptAsIs()
        {
            sandbox.Model.Reply(" うん。", "\nそうだね。\n");

            var reply = await sandbox.SayAsync("そうかな");

            Assert.That(reply.Text, Is.EqualTo(" うん。\nそうだね。\n"));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "そうかな", " うん。\nそうだね。\n" }));
        }

        /// <summary>返事を受け取る処理が失敗すると、その失敗がそのまま届き、返事は保存されず、利用者の発言は残る。</summary>
        [Test]
        public async Task ReplyAsync_ReceiverFails_PassesErrorAndKeepsOnlyUserUtterance()
        {
            var failure = new InvalidOperationException("画面に出せません。");
            var received = 0;
            sandbox.Model.Reply("おは", "よう。", "よく眠れた？");

            var error = await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await sandbox.SayAsync(
                "おはよう", onText: _ => { if (++received == 2) throw failure; }));

            Assert.That(error, Is.SameAs(failure));
            Assert.That(received, Is.EqualTo(2));
            var saved = await sandbox.HistoryAsync();
            Assert.That(saved.Count, Is.EqualTo(1));
            Assert.That(saved[0].Speaker, Is.EqualTo(ChatSpeaker.User));
        }
    }
}
