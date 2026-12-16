using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using Hmcs.Planning.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>1 日を回している間に計画を作り直し、できた計画に乗り換えることを確かめる。</summary>
    public sealed class DayLoopReplanTests
    {
        const string Reason = "利用者と 16:00 から一緒に絵を描く約束をした";

        LivingSandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、3 つの行動を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await LivingSandbox.CreateAsync();
        }

        /// <summary>回しているものを止めて、片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>作り直しの答えを待っている間は、実行中の行動に、止まるよう伝えない。</summary>
        [Test]
        public async Task ReplanAsync_WhileWaitingForAnswer_KeepsActing()
        {
            await StartReadingUntilThreeAsync();
            using var source = new CancellationTokenSource();
            sandbox.Model.Hold();

            var replan = sandbox.Loop.ReplanAsync(Reason, source.Token).SuppressCancellationThrow();
            await sandbox.Model.WaitForCallsAsync(2);
            await Frames.WaitAsync();

            Assert.That(sandbox.Read.StopRequested, Is.False);
            Assert.That(sandbox.Runner.IsRunning, Is.True);
            Assert.That(sandbox.Events.Count(text => text.StartsWith("plan")), Is.EqualTo(1));
            source.Cancel();
            Assert.That((await replan).IsCanceled, Is.True);
        }

        /// <summary>
        /// 行動の実行中に新しい計画ができると、行動に止まるよう伝え、それが終わってから、新しい予定を分けて、最初の行動を実行する。
        /// 計画が用意できた、予定を分けた、行動を始めた、の順に知らせ、止めた行動が終わったとは知らせない。
        /// 計画が用意できたという知らせは、作り直した計画を渡す。
        /// </summary>
        [Test]
        public async Task ReplanAsync_WhileActing_StopsActionThenFollowsNewEntry()
        {
            await StartReadingUntilThreeAsync();
            sandbox.Read.HoldAfterStop();
            sandbox.Now = At(13, 13, 20);
            sandbox.Model.Reply(("13:20", "絵を描く準備をする"), ("16:00", "絵を描く"));
            sandbox.Model.ReplySteps(("13:20", "stretch", "画材を並べる"));
            DailyPlan ready = null;
            sandbox.Loop.PlanReady += plan => ready = plan;

            var remade = await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);
            await Frames.UntilAsync(() => sandbox.Read.StopRequested);
            await Frames.WaitAsync();

            Assert.That(ready, Is.SameAs(remade));
            Assert.That(sandbox.Stretch.Starts, Is.Zero);
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(2));
            Assert.That(ToPairs(remade), Is.EqualTo(new[]
            {
                (At(13, 9), "本を読む"), (At(13, 13, 20), "絵を描く準備をする"), (At(13, 16), "絵を描く")
            }));

            sandbox.Read.ReleaseAfterStop();
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Model.Calls[1].Material, Does.Contain(Reason));
            Assert.That(sandbox.Events, Is.EqualTo(new[]
            {
                "plan 12/13",
                "schedule 09:00-15:00",
                "start read 09:00-15:00",
                "plan 12/13",
                "schedule 13:20-16:00",
                "start stretch 13:20-16:00"
            }));
        }

        /// <summary>予定を分ける答えを待っている間に新しい計画ができると、前の頼みを取り消して、新しい計画の予定を分ける。</summary>
        [Test]
        public async Task ReplanAsync_WhileDecomposing_CancelsRequestAndFollowsNewPlan()
        {
            await sandbox.SavePlanAsync(Create(sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 15), "散歩する")));
            sandbox.Model.Hold();
            sandbox.Start();
            await sandbox.Model.WaitForCallsAsync(1);
            sandbox.Now = At(13, 9, 10);
            sandbox.Model.Reply(("09:10", "絵を描く準備をする"), ("16:00", "絵を描く"));
            sandbox.Model.ReplySteps(("09:10", "stretch", "画材を並べる"));

            await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Model.Calls[0].CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(sandbox.Read.Starts, Is.Zero);
            Assert.That(sandbox.Events, Is.EqualTo(new[]
            {
                "plan 12/13", "plan 12/13", "schedule 09:10-16:00", "start stretch 09:10-16:00"
            }));
        }

        /// <summary>頼み直しを待っている間に新しい計画ができると、待つのをやめて、新しい計画の予定を分ける。</summary>
        [Test]
        public async Task ReplanAsync_WhileWaitingToRetry_StopsWaitingAndFollowsNewPlan()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);
            sandbox.Model.Reply(("09:00", "絵を描く"), ("15:00", "散歩する"));
            sandbox.Model.ReplySteps(("09:00", "stretch", "画材を並べる"));

            await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Now, Is.EqualTo(At(13, 9)));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(3));
            Assert.That(sandbox.Events.Last(), Is.EqualTo("start stretch 09:00-15:00"));
        }

        /// <summary>作り直しが失敗しても、頼んだ側に同じ失敗が届くだけで、行動も、1 日を回すのも止まらない。</summary>
        /// <param name="kind">作り直しの頼みの、失敗の種類。</param>
        [TestCase(LlmFailureKind.NeedsUserAction)]
        [TestCase(LlmFailureKind.Temporary)]
        public async Task ReplanAsync_Fails_KeepsActingAndRunning(LlmFailureKind kind)
        {
            await StartReadingUntilThreeAsync();
            var failure = new LlmException(kind, "頼めません。");
            sandbox.Model.Fail(failure);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(
                async () => await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None));
            await Frames.WaitAsync();

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.Read.StopRequested, Is.False);
            Assert.That(sandbox.Loop.IsRunning, Is.True);
            Assert.That(sandbox.Retries, Is.Empty);
            Assert.That(sandbox.Events.Count(text => text.StartsWith("plan")), Is.EqualTo(1));
            Assert.That(ToPairs(await sandbox.FindPlanAsync(13)), Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 15), "散歩する") }));
        }

        /// <summary>作り直しの頼みを取り消しても、行動も、1 日を回すのも止まらない。</summary>
        [Test]
        public async Task ReplanAsync_Canceled_KeepsActingAndRunning()
        {
            await StartReadingUntilThreeAsync();
            using var source = new CancellationTokenSource();
            sandbox.Model.Hold();
            var replan = sandbox.Loop.ReplanAsync(Reason, source.Token).SuppressCancellationThrow();
            await sandbox.Model.WaitForCallsAsync(2);

            source.Cancel();

            Assert.That((await replan).IsCanceled, Is.True);
            await Frames.WaitAsync();
            Assert.That(sandbox.Read.StopRequested, Is.False);
            Assert.That(sandbox.Loop.IsRunning, Is.True);
        }

        /// <summary>答えが届いたときに、計画の日が終わっていたら、乗り換えずに、次の日の計画を用意して続ける。</summary>
        [Test]
        public async Task ReplanAsync_AnswerArrivesAfterDayEnds_DoesNotSwitch()
        {
            sandbox.Now = At(14, 3, 59);
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("03:59", "sleep", "眠る"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply(("04:01", "眠る"));
            sandbox.Model.ReplySteps(("04:01", "sleep", "二度寝する"));
            var replan = sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);
            await sandbox.Model.WaitForCallsAsync(2);

            sandbox.Now = At(14, 4, 1);
            held.TrySetResult(FakeLanguageModel.ToAnswer(("03:59", "本を読む")));

            Assert.That(await replan, Is.Null);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 2);
            Assert.That(sandbox.Events.Where(text => text.StartsWith("plan")), Is.EqualTo(new[] { "plan 12/13", "plan 12/14" }));
            Assert.That(sandbox.Read.Starts, Is.Zero);
        }

        /// <summary>答えが届く前に、1 日を回すのが終わっていたら、乗り換えない。</summary>
        [Test]
        public async Task ReplanAsync_LoopStoppedBeforeAnswer_DoesNotSwitch()
        {
            await StartReadingUntilThreeAsync();
            var held = sandbox.Model.Hold();
            var replan = sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);
            await sandbox.Model.WaitForCallsAsync(2);
            sandbox.Stop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);

            held.TrySetResult(FakeLanguageModel.ToAnswer(("09:00", "絵を描く")));

            Assert.That(await replan, Is.Null);
            Assert.That(sandbox.Events.Count(text => text.StartsWith("plan")), Is.EqualTo(1));
        }

        /// <summary>今日の計画がまだなければ、AI に頼まずに、作り直さなかったことを返す。</summary>
        [Test]
        public async Task ReplanAsync_NoPlanYet_ReturnsNullWithoutAsking()
        {
            sandbox.Model.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);

            Assert.That(await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None), Is.Null);

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Events, Has.None.StartsWith("plan"));
        }

        /// <summary>1 日を回していないときの頼みは、AI を呼ばず、何も保存せずに断る。</summary>
        [Test]
        public async Task ReplanAsync_BeforeStart_IsRefused()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Reply(("09:00", "絵を描く"));

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None));

            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(ToPairs(await sandbox.FindPlanAsync(13)).First(), Is.EqualTo((At(13, 9), "本を読む")));
        }

        /// <summary>1 日を回すのを止めたあとの頼みは、AI を呼ばず、何も保存せずに断る。</summary>
        [Test]
        public async Task ReplanAsync_AfterStop_IsRefused()
        {
            await StartReadingUntilThreeAsync();
            sandbox.Stop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);
            sandbox.Model.Reply(("09:00", "絵を描く"));

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None));

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(ToPairs(await sandbox.FindPlanAsync(13)), Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 15), "散歩する") }));
        }

        /// <summary>メインスレッドの外からの頼みは断る。</summary>
        [Test]
        public async Task ReplanAsync_OutsideMainThread_IsRefused()
        {
            await StartReadingUntilThreeAsync();
            sandbox.Model.Reply(("09:00", "絵を描く"));

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None)));

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>乗り換えの合図が出ていないのに、AI への頼みが取り消しとして終わったら、回り続けずに、取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_RequestEndsAsCanceledWithoutSwitching_EndsAsCanceled()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Fail(new OperationCanceledException());
            sandbox.Start();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Loop.IsRunning, Is.False);
        }

        /// <summary>乗り換えたあとの回りでも、乗り換えの合図が出ていない取り消しでは、回り続けずに終わる。</summary>
        [Test]
        public async Task RunAsync_RequestEndsAsCanceledAfterSwitching_EndsAsCanceled()
        {
            await StartReadingUntilThreeAsync();
            sandbox.Now = At(13, 13, 20);
            sandbox.Model.Reply(("13:20", "絵を描く準備をする"));
            sandbox.Model.Fail(new OperationCanceledException());

            await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);
            Assert.That(sandbox.Loop.IsRunning, Is.False);
        }

        /// <summary>
        /// 9 時「本を読む」、15 時「散歩する」の計画を保存しておき、9 時から 15 時までの read を、回し始める。
        /// AI への頼みは、予定を分ける 1 回だけである。
        /// </summary>
        async Task StartReadingUntilThreeAsync()
        {
            await sandbox.SavePlanAsync(Create(sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 15), "散歩する")));
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }
    }
}
