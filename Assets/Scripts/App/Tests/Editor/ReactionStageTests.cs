using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Conversation;
using Hmcs.Conversation.Tests.Editor;
using Hmcs.Living.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Remembering.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.App.Tests.Editor
{
    /// <summary>反応の判断から見える今の様子と、話しかけることと、計画を変えることを確かめる。1 日を回す役、記録する部品、会話の相手は、本物である。</summary>
    public sealed class ReactionStageTests
    {
        const string Speech = "星座の本、半分まで読めたよ。";
        const string Reason = "冬の星座を調べたくなったので、09:20 から星座の本を読む";

        readonly List<string> shown = new List<string>();
        LivingSandbox living;
        MemorySandbox memory;
        PlanKeeper keeper;
        TalkPartner partner;
        ReactionStage stage;
        bool canShow;

        /// <summary>テストごとに、まだ回していない 1 日と、会話の相手をつなぐ。</summary>
        [SetUp]
        public async Task SetUp()
        {
            shown.Clear();
            canShow = true;
            living = await LivingSandbox.CreateAsync();
            memory = await MemorySandbox.CreateAsync();
            await memory.StartMemorizerAsync();
            keeper = new PlanKeeper(() => living.Now);
            keeper.Follow(living.Loop, living.Recorder);
            partner = new TalkPartner(() => living.Now);
            partner.Use(
                new Conversationalist(new FakeChatModel(), memory.ChatHistory, () => living.Now, new FakeReplyRecall()), memory.Persona);
            partner.JudgeWith(
                new ReplyJudge(new FakeJudgeModel(), memory.ChatHistory, () => living.Now), keeper, memory.Memorizer,
                CancellationToken.None);
            stage = new ReactionStage(keeper, partner, living.Recorder, () => canShow, shown.Add);
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await living.DisposeAsync();
            await memory.DisposeAsync();
        }

        /// <summary>1 日を回す前は、計画も、今している行動もなく、作り直せない。</summary>
        [Test]
        public void BeforeDay_HasNothing()
        {
            Assert.That(stage.Plan, Is.Null);
            Assert.That(stage.CurrentAction, Is.Null);
            Assert.That(stage.IsSleeping, Is.False);
            Assert.That(stage.CanReplan, Is.False);
        }

        /// <summary>行動をしている間は、今日の計画と、その行動の文が見え、作り直せる。空に戻したら、どれもなくなる。</summary>
        [Test]
        public async Task WhileActing_ShowsPlanAndAction()
        {
            await StartDayAsync("read", "本を開く");

            Assert.That(stage.Plan, Is.SameAs(keeper.Plan));
            Assert.That(stage.CurrentAction, Is.EqualTo("本を開く"));
            Assert.That(stage.IsSleeping, Is.False);
            Assert.That(stage.CanReplan, Is.True);

            keeper.Clear();
            Assert.That(stage.Plan, Is.Null);
            Assert.That(stage.CurrentAction, Is.Null);
            Assert.That(stage.CanReplan, Is.False);
        }

        /// <summary>計画の日が終わって、次の計画がまだなければ、計画はないことになる。</summary>
        [Test]
        public async Task AfterPlanDay_HasNoPlan()
        {
            await StartDayAsync("read", "本を開く");
            living.Model.Hold();

            living.Now = At(14, 4);

            Assert.That(stage.Plan, Is.Null);
            Assert.That(stage.CanReplan, Is.False);
        }

        /// <summary>眠る行動をしている間は、眠っている。</summary>
        [Test]
        public async Task WhileSleepAction_IsSleeping()
        {
            await StartDayAsync("sleep", "まだ眠っている");

            Assert.That(stage.IsSleeping, Is.True);
        }

        /// <summary>ほかの作り直しの途中は、作り直せない。</summary>
        [Test]
        public async Task WhileRemaking_CannotReplan()
        {
            await StartDayAsync("read", "本を開く");
            living.Model.Hold();

            keeper.RemakeAsync(CancellationToken.None).Forget();

            Assert.That(stage.CanReplan, Is.False);
        }

        /// <summary>話しかけられるかは、会話の画面に従う。</summary>
        /// <param name="allowed">会話の画面が、話しかけた文を出せるか。</param>
        [TestCase(true)]
        [TestCase(false)]
        public void CanSpeak_FollowsView(bool allowed)
        {
            canShow = allowed;

            Assert.That(stage.CanSpeak, Is.EqualTo(allowed));
        }

        /// <summary>話しかけると、会話の画面に出て、記録が 1 件足される。</summary>
        [Test]
        public async Task SpeakAsync_ShowsAndRecords()
        {
            var spoken = await stage.SpeakAsync(Speech, _ => UniTask.FromResult(true), CancellationToken.None);

            Assert.That(spoken, Is.True);
            Assert.That(shown, Is.EqualTo(new[] { Speech }));
            Assert.That(partner.UnansweredSpeech, Is.EqualTo(Speech));
            var record = living.Records.Single();
            Assert.That((record.Kind, record.Summary, record.Time), Is.EqualTo((ActivityKinds.Reaction, "話しかけた", At(13, 9))));
        }

        /// <summary>もう話しかけられなければ、会話の画面にも、記録にも残らない。</summary>
        [Test]
        public async Task SpeakAsync_Refused_LeavesNothing()
        {
            var spoken = await stage.SpeakAsync(Speech, _ => UniTask.FromResult(false), CancellationToken.None);

            Assert.That(spoken, Is.False);
            Assert.That(shown, Is.Empty);
            Assert.That(living.Records, Is.Empty);
        }

        /// <summary>
        /// 話しかけた文を残している間に、サインアウトで取り消されたら、会話の画面に出さず、返事を待つ話しかけにもしない。
        /// </summary>
        [Test]
        public async Task SpeakAsync_SignedOutMeanwhile_ShowsNothing()
        {
            using var period = new CancellationTokenSource();

            var canceled = await stage.SpeakAsync(Speech, SignOutAsync, period.Token).SuppressCancellationThrow();

            Assert.That(canceled.IsCanceled, Is.True);
            Assert.That(shown, Is.Empty);
            Assert.That(living.Records, Is.Empty);
            Assert.That(partner.UnansweredSpeech, Is.Null);

            UniTask<bool> SignOutAsync(CancellationToken cancellationToken)
            {
                partner.Withdraw();
                keeper.Clear();
                period.Cancel();
                return UniTask.FromResult(true);
            }
        }

        /// <summary>理由を付けて作り直すと、きっかけが「自分から」の記録が足され、理由が残る。</summary>
        [Test]
        public async Task ReplanAsync_RemakesWithReason()
        {
            await StartDayAsync("read", "本を開く");
            living.Now = At(13, 9, 20);
            living.Model.Reply(("09:20", "星座の本を読む"), ("23:00", "眠る"));
            living.Model.Hold();

            await stage.ReplanAsync(Reason, CancellationToken.None);

            var record = living.Records.Last();
            Assert.That((record.Summary, record.Note), Is.EqualTo(("計画を作り直した", "自分から・残り 2 件 → 2 件")));
            Assert.That(record.Details[0].Text, Is.EqualTo(Reason));
            Assert.That(keeper.Plan.Entries.Select(entry => entry.Activity), Does.Contain("星座の本を読む"));
        }

        /// <summary>作り直しに失敗しても、例外は外に出ず、今の計画が残る。</summary>
        [Test]
        public async Task ReplanAsync_ModelFails_KeepsPlan()
        {
            await StartDayAsync("read", "本を開く");
            var before = keeper.Plan;
            living.Model.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));

            await stage.ReplanAsync(Reason, CancellationToken.None);

            Assert.That(keeper.Plan, Is.SameAs(before));
            Assert.That(living.Records.Last().Summary, Is.EqualTo("計画を作り直せなかった"));
        }

        /// <summary>9 時の計画で、1 つの行動をしている 1 日を始める。</summary>
        /// <param name="actionId">行動の識別子。</param>
        /// <param name="detail">行動ですることの文。</param>
        async UniTask StartDayAsync(string actionId, string detail)
        {
            living.ReplyPlan();
            living.Model.ReplySteps(("09:00", actionId, detail));
            living.Start();
            await Frames.UntilAsync(() => living.Runner.IsRunning && keeper.CurrentStep == 0);
        }
    }
}
