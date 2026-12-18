using System;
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
    /// <summary>返事のあとの判断の答えの読み方と、失敗の届き方、間違った頼み方を断ることを確かめる。</summary>
    public sealed class ReplyJudgeAnswerTests
    {
        const string Reason = "利用者と 16:00 から一緒に絵を描く約束をした";

        /// <summary>区切りの答えのうち、どちらでもないもの。計画の答えの前に付ける。</summary>
        const string NoBoundaries = "\"new_conversation\": false, \"conversation_ended\": false";

        ConversationSandbox sandbox;
        ChatUtterance reply;

        /// <summary>テストごとに、空のデータベースと、1 往復の発言を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await ConversationSandbox.CreateAsync();
            sandbox.Now = At(13, 13, 20);
            reply = Character(sandbox.Persona.Id, "いいね、描こう。", At(13, 13, 20));
            await sandbox.AppendAsync(User(sandbox.Persona.Id, "16 時から一緒に絵を描こう", At(13, 13, 19)));
            await sandbox.AppendAsync(reply);
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>変える必要が出たという答えなら、理由の文を、前後の空白を除いて返す。AI を呼ぶのは 1 回である。</summary>
        [Test]
        public async Task JudgeAsync_NeedsReplan_ReturnsReason()
        {
            sandbox.JudgeModel.Reply(true, $" {Reason}  ");

            var judgement = await sandbox.JudgeAsync(Plan(), reply);

            Assert.That(judgement.ReplanReason, Is.EqualTo(Reason));
            Assert.That(sandbox.JudgeModel.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>変える必要がないという答えなら、理由が書かれていても、null を返す。AI を呼ぶのは 1 回である。</summary>
        /// <param name="replanPart">AI の答えのうち、計画のことの部分。</param>
        [TestCase("\"replan\": false, \"reason\": \"\"")]
        [TestCase("\"replan\": false, \"reason\": \"雑談だった\"")]
        [TestCase("\"replan\": false")]
        [TestCase("\"replan\": false, \"reason\": null")]
        public async Task JudgeAsync_NoNeed_ReturnsNull(string replanPart)
        {
            sandbox.JudgeModel.ReplyText($"{{{NoBoundaries}, {replanPart}}}");

            var judgement = await sandbox.JudgeAsync(Plan(), reply);

            Assert.That(judgement.ReplanReason, Is.Null);
            Assert.That(sandbox.JudgeModel.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>計画を渡しても渡さなくても、新しい会話が始まったかと、会話が終わったかの答えを、そのまま返す。</summary>
        /// <param name="withPlan">計画を渡すか。</param>
        /// <param name="newConversation">新しい会話が始まったという答えか。</param>
        /// <param name="ended">会話が終わったという答えか。</param>
        [TestCase(true, true, false)]
        [TestCase(true, false, true)]
        [TestCase(true, true, true)]
        [TestCase(true, false, false)]
        [TestCase(false, true, false)]
        [TestCase(false, false, true)]
        [TestCase(false, false, false)]
        public async Task JudgeAsync_ReturnsBoundaries(bool withPlan, bool newConversation, bool ended)
        {
            if (withPlan) sandbox.JudgeModel.Reply(newConversation, ended, false, "");
            else sandbox.JudgeModel.ReplyBoundaries(newConversation, ended);

            var judgement = await sandbox.JudgeAsync(withPlan ? Plan() : null, reply);

            Assert.That(
                (judgement.NewConversationStarted, judgement.ConversationEnded, judgement.ReplanReason),
                Is.EqualTo((newConversation, ended, (string)null)));
        }

        /// <summary>計画を渡さなければ、答えに計画を変える理由が書かれていても、作り直す理由は null である。</summary>
        [Test]
        public async Task JudgeAsync_WithoutPlan_IgnoresReplanInAnswer()
        {
            sandbox.JudgeModel.Reply(false, true, true, Reason);

            var judgement = await sandbox.JudgeAsync(null, reply);

            Assert.That((judgement.ConversationEnded, judgement.ReplanReason), Is.EqualTo((true, (string)null)));
        }

        /// <summary>
        /// 変える必要が出たのに理由が空白だけの答えと、形の合わない答えは、使えない答えの失敗になる。頼み直さない。
        /// </summary>
        /// <param name="answer">AI の答えの全文。</param>
        [TestCase("{" + NoBoundaries + ", \"replan\": true, \"reason\": \"\"}")]
        [TestCase("{" + NoBoundaries + ", \"replan\": true, \"reason\": \" \\n\"}")]
        [TestCase("{" + NoBoundaries + ", \"replan\": true}")]
        [TestCase("{" + NoBoundaries + ", \"replan\": true, \"reason\": 16}")]
        [TestCase("{" + NoBoundaries + ", \"replan\": \"true\", \"reason\": \"約束をした\"}")]
        [TestCase("{" + NoBoundaries + ", \"reason\": \"約束をした\"}")]
        [TestCase("{\"conversation_ended\": false, \"replan\": true, \"reason\": \"約束をした\"}")]
        [TestCase("{\"new_conversation\": false, \"replan\": true, \"reason\": \"約束をした\"}")]
        [TestCase("{\"new_conversation\": \"false\", \"conversation_ended\": false, \"replan\": true, \"reason\": \"約束をした\"}")]
        [TestCase("{\"new_conversation\": false, \"conversation_ended\": 0, \"replan\": true, \"reason\": \"約束をした\"}")]
        [TestCase("[true, \"約束をした\"]")]
        [TestCase("約束をしたので、作り直す。")]
        [TestCase("")]
        public async Task JudgeAsync_UnusableAnswer_Fails(string answer)
        {
            sandbox.JudgeModel.ReplyText(answer);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.JudgeAsync(Plan(), reply));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.Message, Does.Not.Contain("約束をした"));
            Assert.That(sandbox.JudgeModel.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>計画を渡さないときも、区切りの答えが形に合わなければ、使えない答えの失敗になる。</summary>
        /// <param name="answer">AI の答えの全文。</param>
        [TestCase("{\"new_conversation\": true}")]
        [TestCase("{\"conversation_ended\": true}")]
        [TestCase("{\"new_conversation\": 1, \"conversation_ended\": false}")]
        [TestCase("[true, false]")]
        [TestCase("")]
        public async Task JudgeAsync_WithoutPlan_UnusableAnswer_Fails(string answer)
        {
            sandbox.JudgeModel.ReplyText(answer);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.JudgeAsync(null, reply));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(sandbox.JudgeModel.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>頼みの失敗は、種類を変えずに、そのまま届く。頼み直さない。</summary>
        /// <param name="kind">頼みの失敗の種類。</param>
        [TestCase(LlmFailureKind.Temporary)]
        [TestCase(LlmFailureKind.NeedsUserAction)]
        [TestCase(LlmFailureKind.InvalidRequest)]
        public async Task JudgeAsync_RequestFails_ThrowsSameFailure(LlmFailureKind kind)
        {
            var failure = new LlmException(kind, "頼めません。");
            sandbox.JudgeModel.Fail(failure);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.JudgeAsync(Plan(), reply));

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.JudgeModel.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>頼む前から取り消されていれば、AI を呼ばずに、取り消しとして終わる。</summary>
        [Test]
        public async Task JudgeAsync_AlreadyCanceled_DoesNotAsk()
        {
            using var source = new CancellationTokenSource();
            source.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await sandbox.JudgeAsync(Plan(), reply, cancellationToken: source.Token));

            Assert.That(sandbox.JudgeModel.Calls, Is.Empty);
        }

        /// <summary>頼みと一緒に、取り消しの合図を AI に渡す。</summary>
        [Test]
        public async Task JudgeAsync_PassesCancellationTokenToModel()
        {
            using var source = new CancellationTokenSource();
            sandbox.JudgeModel.Reply(false, "");

            await sandbox.JudgeAsync(Plan(), reply, cancellationToken: source.Token);

            Assert.That(sandbox.JudgeModel.Calls[0].CancellationToken, Is.EqualTo(source.Token));
        }

        /// <summary>ペルソナか返事がなければ、AI を呼ばずに断る。計画は、なくてもよい。</summary>
        [Test]
        public async Task JudgeAsync_MissingArgument_IsRefused()
        {
            var judge = sandbox.Judge;
            var persona = sandbox.Persona;

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await judge.JudgeAsync(null, Plan(), reply, CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await judge.JudgeAsync(persona, Plan(), null, CancellationToken.None));
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await judge.JudgeAsync(null, null, reply, CancellationToken.None));

            Assert.That(sandbox.JudgeModel.Calls, Is.Empty);
        }

        /// <summary>計画か返事が、ほかのペルソナのものなら、AI を呼ばずに断る。</summary>
        [Test]
        public async Task JudgeAsync_PlanOrReplyOfAnotherPersona_IsRefused()
        {
            var other = PersonaSamples.Create();
            var otherPlan = Create(other.Id, (At(13, 9), "本を読む"));
            var otherReply = Character(other.Id, "いいね。", At(13, 13, 20));

            var planError = await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await sandbox.JudgeAsync(otherPlan, reply));
            var replyError = await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await sandbox.JudgeAsync(Plan(), otherReply));

            Assert.That(planError.ParamName, Is.EqualTo("plan"));
            Assert.That(replyError.ParamName, Is.EqualTo("reply"));
            Assert.That(sandbox.JudgeModel.Calls, Is.Empty);
        }

        /// <summary>メインスレッドの外からの頼みは、AI を呼ばずに断る。</summary>
        [Test]
        public async Task JudgeAsync_OutsideMainThread_IsRefused()
        {
            var plan = Plan();

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.JudgeAsync(plan, reply)));

            Assert.That(sandbox.JudgeModel.Calls, Is.Empty);
        }

        /// <summary>9 時、12 時、15 時に予定が始まる、12 月 13 日の計画。</summary>
        DailyPlan Plan()
        {
            return Create(sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する"));
        }
    }
}
