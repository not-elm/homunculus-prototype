using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>返事を作れなかったときの知らせ方、取り消し、断る頼みを確かめる。</summary>
    public sealed class ConversationalistFailureTests
    {
        const string RefuseCharacterUtterances = @"CREATE TRIGGER refuse BEFORE INSERT ON chat_utterances
WHEN NEW.speaker = 'character' BEGIN SELECT RAISE(ABORT, 'refused'); END";

        const string RefuseEveryUtterance = @"CREATE TRIGGER refuse BEFORE INSERT ON chat_utterances
BEGIN SELECT RAISE(ABORT, 'refused'); END";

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

        /// <summary>AI への頼みの失敗は、種類を変えずにそのまま知らせ、頼み直さない。利用者の発言だけが残る。</summary>
        [Test]
        public async Task ReplyAsync_ModelFails_PassesSameFailureAndKeepsUserUtterance()
        {
            var failure = new LlmException(LlmFailureKind.Temporary, "つながりません。");
            sandbox.Model.FailAfter(failure);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.SayAsync("おはよう"));

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう" }));
        }

        /// <summary>返事が途中で切れたら、届いた部分は返事として保存しない。</summary>
        [Test]
        public async Task ReplyAsync_FailsAfterPieces_DoesNotSaveReply()
        {
            sandbox.Model.FailAfter(new LlmException(LlmFailureKind.Temporary, "切れました。"), "おは", "よう");

            await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.SayAsync("おはよう"));

            Assert.That(sandbox.Received, Is.EqualTo(new[] { "おは", "よう" }));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう" }));
        }

        /// <summary>失敗したあとに話しかけると、返事のなかった利用者の発言も、順に入る。</summary>
        [Test]
        public async Task ReplyAsync_AfterFailure_SendsBothUserUtterances()
        {
            sandbox.Model.FailAfter(new LlmException(LlmFailureKind.NeedsUserAction, "鍵が違います。"));
            sandbox.Model.Reply("聞こえてるよ。");
            await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.SayAsync("おはよう"));

            await sandbox.SayAsync("聞こえてる？");

            Assert.That(
                sandbox.Model.Calls[1].Messages,
                Is.EqualTo(new[] { (ChatRole.User, "おはよう"), (ChatRole.User, "聞こえてる？") }));
        }

        /// <summary>保存すると変わってしまう文字を含む返事と、空白だけの返事は、使えない答えだったと分かる失敗にし、保存しない。</summary>
        [Test]
        public async Task ReplyAsync_ReplyThatCannotBeStored_FailsAsUnusableAnswer()
        {
            // NOTE: 属性の引数に書くと、壊れた文字はコンパイルのときに別の文字へ変わるので、ここで並べる。
            foreach (var answer in new[] { "ひみつ\ud83d", "ひみつ\0", "　\n" })
            {
                var usage = new TokenUsage(100, 20);
                sandbox.Model.ReplyWithUsage(usage, answer);

                var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.SayAsync("おはよう"));

                Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
                Assert.That(error.Usage, Is.SameAs(usage));
                Assert.That(error.ToString(), Does.Not.Contain("ひみつ"));
            }

            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう", "おはよう", "おはよう" }));
        }

        /// <summary>使えない答えだったことの知らせに、AI に渡した文を入れない。</summary>
        [Test]
        public async Task ReplyAsync_UnusableAnswer_DoesNotExposeMaterial()
        {
            var plan = Create(sandbox.Persona.Id, (At(13, 9), "本を読む"));
            sandbox.Model.Reply("　");

            var error = await AsyncAssert.ThrowsAsync<LlmException>(
                async () => await sandbox.SayAsync("ないしょの話", plan));

            foreach (var text in new[] { "ないしょの話", sandbox.Persona.Name, sandbox.Persona.CurrentGoal, "本を読む" })
            {
                Assert.That(error.ToString(), Does.Not.Contain(text));
            }
        }

        /// <summary>返事が最後まで届いても、保存できなければ、保存できなかったと知らせ、発言は返さない。</summary>
        [Test]
        public async Task ReplyAsync_CannotSaveReply_Fails()
        {
            await sandbox.ExecuteAsync(RefuseCharacterUtterances);
            sandbox.Model.Reply("おはよう。");

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.SayAsync("おはよう"));

            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう" }));
        }

        /// <summary>利用者の発言を保存できなければ、AI に頼まずに、保存できなかったと知らせる。</summary>
        [Test]
        public async Task ReplyAsync_CannotSaveUserUtterance_FailsWithoutCallingModel()
        {
            await sandbox.ExecuteAsync(RefuseEveryUtterance);
            sandbox.Model.Reply("おはよう。");

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.SayAsync("おはよう"));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>保存されている発言を読めなければ、AI に頼まずに、読めなかったと知らせる。</summary>
        /// <param name="column">書き換える列の名前。</param>
        /// <param name="value">発言として読めない値。</param>
        [TestCase("speaker", "robot")]
        [TestCase("time", "昼ごろ")]
        public async Task ReplyAsync_StoredUtteranceUnreadable_FailsWithoutCallingModel(string column, string value)
        {
            await sandbox.AppendAsync(User(sandbox.Persona.Id, "きのうの発言", At(12, 20)));
            await sandbox.ExecuteAsync($"UPDATE chat_utterances SET {column} = ?", value);
            sandbox.Model.Reply("おはよう。");

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.SayAsync("おはよう"));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>返事を受け取っている途中で取り消すと、取り消しとして終わり、AI への頼みも取り消され、利用者の発言だけが残る。</summary>
        [Test]
        public async Task ReplyAsync_CanceledWhileReceiving_KeepsOnlyUserUtterance()
        {
            using var canceling = new CancellationTokenSource();
            var held = sandbox.Model.Hold();
            var replying = sandbox.SayAsync("おはよう", cancellationToken: canceling.Token);
            await sandbox.Model.WaitForCallsAsync(1);
            held.Send("おは");

            canceling.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await replying);
            Assert.That(sandbox.Model.Calls[0].CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(sandbox.Received, Is.EqualTo(new[] { "おは" }));
            Assert.That(await sandbox.HistoryTextsAsync(), Is.EqualTo(new[] { "おはよう" }));
        }

        /// <summary>頼む前から取り消されていれば、何も保存せず、AI も呼ばずに、取り消しとして終わる。</summary>
        [Test]
        public async Task ReplyAsync_AlreadyCanceled_SavesNothing()
        {
            sandbox.Model.Reply("おはよう。");

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await sandbox.SayAsync("おはよう", cancellationToken: new CancellationToken(true)));

            await AssertNothingHappenedAsync();
        }

        /// <summary>文が空か空白だけの発言は断る。</summary>
        /// <param name="text">空か空白だけの文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("　\n")]
        public async Task ReplyAsync_BlankText_IsRejected(string text)
        {
            await AssertRejectedAsync("text", () => sandbox.SayAsync(text));
        }

        /// <summary>保存すると変わってしまう文字を含む発言は断る。</summary>
        [Test]
        public async Task ReplyAsync_TextThatCannotBeStored_IsRejected()
        {
            // NOTE: 属性の引数に書くと、壊れた文字はコンパイルのときに別の文字へ変わるので、ここで並べる。
            foreach (var text in new[] { "おはよう\ud83d", "おは\0よう" })
            {
                await AssertRejectedAsync("text", () => sandbox.SayAsync(text));
            }
        }

        /// <summary>ペルソナのない頼みと、返事の受け取り先のない頼みは断る。</summary>
        [Test]
        public async Task ReplyAsync_NoPersonaOrReceiver_IsRejected()
        {
            await AssertRejectedAsync("persona", () => sandbox.Talker.ReplyAsync(
                null, "おはよう", null, sandbox.Received.Add, CancellationToken.None));
            await AssertRejectedAsync("onText", () => sandbox.Talker.ReplyAsync(
                sandbox.Persona, "おはよう", null, null, CancellationToken.None));
        }

        /// <summary>ほかのキャラクターの計画を渡した頼みは断る。</summary>
        [Test]
        public async Task ReplyAsync_PlanOfAnotherPersona_IsRejected()
        {
            var plan = CreateReading(Guid.NewGuid(), 13);

            await AssertRejectedAsync("plan", () => sandbox.SayAsync("おはよう", plan));
        }

        /// <summary>メインスレッドの外からの頼みは断る。</summary>
        [Test]
        public async Task ReplyAsync_OutsideMainThread_IsRefused()
        {
            sandbox.Model.Reply("おはよう。");

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.SayAsync("おはよう")));

            await AssertNothingHappenedAsync();
        }

        /// <summary>メインスレッドの外からの頼みは、保存先がスレッドを確かめないものでも、保存先に触る前に断る。</summary>
        [Test]
        public async Task ReplyAsync_OutsideMainThread_IsRefusedBeforeTouchingStore()
        {
            var store = new CountingHistoryStore();
            var talker = new Conversationalist(sandbox.Model, store, () => sandbox.Now);

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await talker.ReplyAsync(sandbox.Persona, "おはよう", null, _ => { }, CancellationToken.None)));

            Assert.That(store.Calls, Is.Zero);
            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        async UniTask AssertRejectedAsync(string expectedParamName, Func<UniTask<ChatUtterance>> say)
        {
            sandbox.Model.Reply("おはよう。");

            var error = await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await say());

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
            await AssertNothingHappenedAsync();
        }

        async UniTask AssertNothingHappenedAsync()
        {
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(await sandbox.HistoryAsync(), Is.Empty);
        }
    }
}
