using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>直らない失敗で回すのを止めて知らせることと、頼まれたら止められることを確かめる。</summary>
    public sealed class DayLoopStopTests
    {
        const string RefusePlanEntries =
            "CREATE TRIGGER refuse BEFORE INSERT ON plan_entries BEGIN SELECT RAISE(ABORT, 'refused'); END";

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

        /// <summary>利用者の手当てが要る失敗と、頼み方の誤りでは、頼み直さずに止まり、同じ失敗を知らせる。</summary>
        /// <param name="kind">待っても直らない失敗の種類。</param>
        [TestCase(LlmFailureKind.NeedsUserAction)]
        [TestCase(LlmFailureKind.InvalidRequest)]
        public async Task RunAsync_FailureThatWaitingCannotFix_StopsWithSameFailure(LlmFailureKind kind)
        {
            var failure = new LlmException(kind, "頼めません。");
            sandbox.Model.Fail(failure);
            sandbox.Start();

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.Running);

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Retries, Is.Empty);
            Assert.That(sandbox.Loop.IsRunning, Is.False);
        }

        /// <summary>作った計画を保存できなければ、止まって、保存できなかったと知らせる。</summary>
        [Test]
        public async Task RunAsync_PlanCannotBeSaved_StopsWithIOException()
        {
            await sandbox.ExecuteAsync(RefusePlanEntries);
            sandbox.ReplyPlan();
            sandbox.Start();

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.Running);

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Loop.IsRunning, Is.False);
        }

        /// <summary>行動の実行中に止めると、行動に止まるよう伝え、行動が終わってから、取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_CanceledWhileActing_StopsActionThenEndsAsCanceled()
        {
            await StartTwoStepsAsync();
            sandbox.Read.HoldAfterStop();

            sandbox.Stop();
            await Frames.UntilAsync(() => sandbox.Read.StopRequested);
            await Frames.WaitAsync();
            Assert.That(sandbox.Loop.IsRunning, Is.True);

            sandbox.Read.ReleaseAfterStop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);

            Assert.That(sandbox.Stretch.Starts, Is.Zero);
            Assert.That(sandbox.Loop.IsRunning, Is.False);
        }

        /// <summary>AI の答えを待っている間に止めると、頼みを取り消して、取り消しとして終わる。行動は始まらない。</summary>
        [Test]
        public async Task RunAsync_CanceledWhileAsking_CancelsRequest()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Hold();
            sandbox.Start();
            await sandbox.Model.WaitForCallsAsync(1);

            sandbox.Stop();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);
            Assert.That(sandbox.Model.Calls[0].CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(sandbox.Events, Has.None.StartsWith("start"));
        }

        /// <summary>頼み直しを待っている間に止めると、待つのをやめて、AI を呼ばずに、取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_CanceledWhileWaitingToRetry_EndsWithoutAsking()
        {
            sandbox.Model.Fail(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);

            sandbox.Stop();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>止めたあとで、もう一度回し始めると、保存されている計画を使い、そのときの時刻から予定を分ける。</summary>
        [Test]
        public async Task RunAsync_AfterStop_RunsAgainWithSavedPlan()
        {
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Model.ReplySteps(("09:30", "read", "続きを読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
            sandbox.Stop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);

            using var secondStop = new CancellationTokenSource();
            sandbox.Now = At(13, 9, 30);
            var again = sandbox.Loop.RunAsync(sandbox.Persona, secondStop.Token);
            await Frames.UntilAsync(() => sandbox.Read.Starts == 2);

            Assert.That(
                sandbox.Model.Calls.Select(call => call.Format.Name),
                Is.EqualTo(new[] { "daily_plan", "action_steps", "action_steps" }));
            Assert.That(sandbox.Events.Last(), Is.EqualTo("start read 09:30-12:00"));
            secondStop.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await again);
        }

        /// <summary>頼む前から取り消されていれば、AI を呼ばずに、取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_AlreadyCanceled_DoesNotAsk()
        {
            sandbox.Stop();
            sandbox.Start();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);

            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(sandbox.Loop.IsRunning, Is.False);
        }

        /// <summary>計画を保存しておき、9 時 0 分から 9 時 20 分までの read と、12 時までの stretch を、回し始める。</summary>
        async Task StartTwoStepsAsync()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }
    }
}
