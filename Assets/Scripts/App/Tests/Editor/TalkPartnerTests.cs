using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Conversation.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using Hmcs.Talk;
using NUnit.Framework;

namespace Hmcs.App.Tests.Editor
{
    /// <summary>会話の相手の、用意、取り下げ、知らせの文を確かめる。AI は偽物で、発言の保存先は本物である。</summary>
    public sealed class TalkPartnerTests
    {
        const string ConnectionNotice = "AI に接続できません。メニューから、ChatGPT とのつながりを確かめてください。";

        ConversationSandbox sandbox;
        TalkPartner partner;

        /// <summary>テストごとに、空のデータベースと、まだ用意していない会話の相手を作る。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await ConversationSandbox.CreateAsync();
            partner = new TalkPartner(() => sandbox.Now);
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>失敗の種類に合った知らせの文で終わる。</summary>
        /// <param name="kind">AI への頼みの失敗の種類。</param>
        /// <param name="notice">吹き出しに出る文。</param>
        [TestCase(LlmFailureKind.Temporary, "返事を受け取れませんでした。少し待ってから、もう一度送ってください。")]
        [TestCase(LlmFailureKind.UsageLimitReached, "ChatGPT の契約枠の上限になりました。メニューの「ChatGPT の利用」で確かめられます。")]
        [TestCase(LlmFailureKind.NeedsUserAction, ConnectionNotice)]
        [TestCase(LlmFailureKind.UnusableAnswer, "返事を受け取れませんでした。")]
        public async Task ReplyAsync_ModelFails_EndsWithNoticeForKind(LlmFailureKind kind, string notice)
        {
            Use();
            sandbox.Model.FailAfter(new LlmException(kind, "失敗しました。"));

            Assert.That(await NoticeOfAsync(SayAsync()), Is.EqualTo(notice));
        }

        /// <summary>取り下げたあとの発言は、AI に頼まずに、つながりを確かめるよう促す知らせで終わる。</summary>
        [Test]
        public async Task ReplyAsync_AfterWithdraw_EndsWithConnectionNotice()
        {
            Use();
            partner.Withdraw();

            Assert.That(await NoticeOfAsync(SayAsync()), Is.EqualTo(ConnectionNotice));
            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>用意を待っている発言も、取り下げたら、同じ知らせで終わる。</summary>
        [Test]
        public async Task ReplyAsync_WithdrawnWhileWaiting_EndsWithConnectionNotice()
        {
            var notice = NoticeOfAsync(SayAsync());
            await Frames.WaitAsync();

            partner.Withdraw();

            Assert.That(await notice, Is.EqualTo(ConnectionNotice));
        }

        /// <summary>返事の途中で取り下げたら、AI への頼みを取り消し、同じ知らせで終わる。</summary>
        [Test]
        public async Task ReplyAsync_WithdrawnWhileReplying_CancelsAndEndsWithConnectionNotice()
        {
            Use();
            sandbox.Model.Hold();
            var notice = NoticeOfAsync(SayAsync());
            await sandbox.Model.WaitForCallsAsync(1);

            partner.Withdraw();

            Assert.That(await notice, Is.EqualTo(ConnectionNotice));
            Assert.That(sandbox.Model.Calls[0].CancellationToken.IsCancellationRequested, Is.True);
        }

        /// <summary>会話の画面からの取り消しは、知らせにせず、取り消しのまま終わる。</summary>
        [Test]
        public async Task ReplyAsync_CanceledByView_IsCanceled()
        {
            Use();
            sandbox.Model.Hold();
            using var closing = new CancellationTokenSource();
            var reply = SayAsync(closing.Token);
            await sandbox.Model.WaitForCallsAsync(1);

            closing.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(() => reply);
        }

        /// <summary>取り下げたあとで、もう一度用意すると、返事が作られる。</summary>
        [Test]
        public async Task ReplyAsync_UsedAgain_Replies()
        {
            Use();
            partner.Withdraw();
            Use();
            sandbox.Model.Reply("おかえり");

            await SayAsync();

            Assert.That(sandbox.Received, Is.EqualTo(new[] { "おかえり" }));
        }

        /// <summary>もう一度用意し始めたら、発言は知らせで終わらず、用意が終わるのを待って返事になる。</summary>
        [Test]
        public async Task ReplyAsync_PreparingAgain_WaitsUntilUse()
        {
            Use();
            partner.Withdraw();
            partner.Prepare();
            sandbox.Model.Reply("おかえり");

            var reply = SayAsync();
            await Frames.WaitAsync();
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Use();
            await reply;

            Assert.That(sandbox.Received, Is.EqualTo(new[] { "おかえり" }));
        }

        /// <summary>用意に失敗したあとでも、もう一度用意すると、返事が作られる。</summary>
        [Test]
        public async Task ReplyAsync_UsedAfterGivingUp_Replies()
        {
            partner.GiveUp(new LlmException(LlmFailureKind.Temporary, "開けません。"));
            Assert.That(await NoticeOfAsync(SayAsync()), Does.StartWith("返事を受け取れませんでした。"));

            partner.Withdraw();
            partner.Prepare();
            Use();
            sandbox.Model.Reply("やあ");
            await SayAsync();

            Assert.That(sandbox.Received, Is.EqualTo(new[] { "やあ" }));
        }

        void Use()
        {
            partner.Use(sandbox.Talker, sandbox.Persona);
        }

        UniTask SayAsync(CancellationToken cancellationToken = default)
        {
            return partner.ReplyAsync("おはよう", sandbox.Received.Add, cancellationToken).Preserve();
        }

        static async UniTask<string> NoticeOfAsync(UniTask reply)
        {
            return (await AsyncAssert.ThrowsAsync<TalkFailedException>(() => reply.Timeout(TimeSpan.FromSeconds(5)))).Notice;
        }
    }
}
