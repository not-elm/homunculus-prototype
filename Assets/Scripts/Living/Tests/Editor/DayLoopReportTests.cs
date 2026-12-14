using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>していることを知らせることと、間違った始め方を断ることを確かめる。</summary>
    public sealed class DayLoopReportTests
    {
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

        /// <summary>計画が用意できた、予定を分けた、行動を始めた、行動が終わった、を、起きた順に知らせる。</summary>
        [Test]
        public async Task RunAsync_TwoSteps_ReportsEachThingInOrder()
        {
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Model.Hold();
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Now = At(13, 9, 20);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);
            sandbox.Now = At(13, 12);
            await sandbox.Model.WaitForCallsAsync(3);

            Assert.That(sandbox.Events, Is.EqualTo(new[]
            {
                "plan 12/13",
                "schedule 09:00-12:00",
                "start read 09:00-09:20",
                "end read TimeLimitReached",
                "start stretch 09:20-12:00",
                "end stretch TimeLimitReached"
            }));
        }

        /// <summary>行動が例外で終わったら、失敗で終わったことを、行動が投げた例外と一緒に知らせる。</summary>
        [Test]
        public async Task RunAsync_StepFails_ReportsFailureWithItsError()
        {
            var failure = new InvalidOperationException("椅子がありません。");
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Read.Fail(failure);
            await Frames.UntilAsync(() => sandbox.Ended.Count == 1);

            Assert.That(sandbox.Ended[0].Step.Action, Is.SameAs(sandbox.Read));
            Assert.That(sandbox.Ended[0].Result.Outcome, Is.EqualTo(ActionOutcome.Failed));
            Assert.That(sandbox.Ended[0].Result.Error, Is.SameAs(failure));
        }

        /// <summary>頼み直しを待つことを、その失敗と、次に頼む時刻と一緒に知らせる。</summary>
        [Test]
        public async Task RunAsync_RetryScheduled_ReportsFailureAndNextTime()
        {
            var failure = new LlmException(LlmFailureKind.Temporary, "混んでいます。");
            await sandbox.SavePlanAsync();
            sandbox.Model.Fail(failure);
            sandbox.Start();

            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);

            Assert.That(sandbox.Retries[0].Error, Is.SameAs(failure));
            Assert.That(sandbox.Retries[0].At, Is.EqualTo(At(13, 9).AddSeconds(30)));
            Assert.That(sandbox.Events, Is.EqualTo(new[] { "plan 12/13", "retry Temporary 09:00:30" }));
        }

        /// <summary>知らせを受け取る処理が例外を投げたら、回すのを止めて、その例外で終わる。</summary>
        [Test]
        public async Task RunAsync_ListenerThrows_StopsWithThatError()
        {
            var failure = new InvalidOperationException("画面がありません。");
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Loop.StepStarted += _ => throw failure;
            sandbox.Start();

            var error = await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await sandbox.Running);

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.Read.Starts, Is.Zero);
            Assert.That(sandbox.Loop.IsRunning, Is.False);
        }

        /// <summary>行動が 1 つも登録されていなければ、AI を呼ばず、計画も保存せずに断る。</summary>
        [Test]
        public async Task RunAsync_NoActionRegistered_IsRefused()
        {
            var loop = new DayLoop(
                sandbox.Planner, sandbox.Decomposer, new ActionRegistry(), sandbox.Runner, () => sandbox.Now);
            sandbox.ReplyPlan();

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await loop.RunAsync(sandbox.Persona, CancellationToken.None));

            await AssertNothingHappenedAsync();
            Assert.That(loop.IsRunning, Is.False);
        }

        /// <summary>すでに回しているときの頼みは断り、先に回していたほうは、そのまま続く。</summary>
        [Test]
        public async Task RunAsync_AlreadyRunning_IsRefusedAndFirstContinues()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Loop.RunAsync(sandbox.Persona, CancellationToken.None));

            await Frames.WaitAsync();
            Assert.That(sandbox.Loop.IsRunning, Is.True);
            Assert.That(sandbox.Runner.IsRunning, Is.True);
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>メインスレッドの外からの頼みは、AI を呼ばず、計画も保存せずに断る。</summary>
        [Test]
        public async Task RunAsync_OutsideMainThread_IsRefused()
        {
            sandbox.ReplyPlan();

            var error = await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Loop.RunAsync(sandbox.Persona, CancellationToken.None)));

            // NOTE: 登録簿も、メインスレッドの外からの呼び出しを断る。回す役が自分で断ったことを、文で見分ける。
            Assert.That(error.Message, Does.Contain("1 日を回す"));
            await AssertNothingHappenedAsync();
        }

        /// <summary>ペルソナのない頼みは断る。</summary>
        [Test]
        public async Task RunAsync_NoPersona_IsRefused()
        {
            sandbox.ReplyPlan();

            var error = await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await sandbox.Loop.RunAsync(null, CancellationToken.None));

            Assert.That(error.ParamName, Is.EqualTo("persona"));
            await AssertNothingHappenedAsync();
        }

        async UniTask AssertNothingHappenedAsync()
        {
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(await sandbox.FindPlanAsync(31), Is.Null);
            Assert.That(sandbox.Events, Is.Empty);
        }
    }
}
