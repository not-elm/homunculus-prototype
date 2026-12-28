using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Actions.Tests.Editor.ActionSandbox;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>持ち時間が来たら行動を終わらせ、行動が止まるまで待つことを確かめる。</summary>
    public sealed class ActionRunnerTimeLimitTests
    {
        ActionSandbox sandbox;

        /// <summary>テストごとに、時計を 10 時 0 分に合わせた実行の部品を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new ActionSandbox();
        }

        /// <summary>作った行動を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox.Dispose();
        }

        /// <summary>持ち時間が来たら、行動に止まるよう伝え、「持ち時間が来た」になる。</summary>
        [Test]
        public async Task RunAsync_TimeLimitComes_StopsActionAndReportsIt()
        {
            var action = sandbox.Create();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);
            await Frames.UntilAsync(() => action.Starts == 1);

            sandbox.Now = At(10, 30);
            var result = await running;

            Assert.That(action.StopRequested, Is.True);
            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            Assert.That(result.Error, Is.Null);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>止められた行動が、例外を投げずに返っても、「持ち時間が来た」になる。</summary>
        [Test]
        public async Task RunAsync_ActionReturnsAtTimeLimit_ReportsTimeLimit()
        {
            var action = sandbox.Create();
            action.ReturnOnStop();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);
            await Frames.UntilAsync(() => action.Starts == 1);

            sandbox.Now = At(10, 45);
            var result = await running;

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
        }

        /// <summary>始める前から持ち時間が過ぎていたら、行動を始めずに、「持ち時間が来た」になる。</summary>
        /// <param name="minuteNow">頼むときの時刻の分。持ち時間の終わりは 30 分である。</param>
        [TestCase(30)]
        [TestCase(31)]
        public async Task RunAsync_TimeLimitAlreadyPassed_DoesNotStart(int minuteNow)
        {
            var action = sandbox.Create();
            sandbox.Now = At(10, minuteNow);

            var result = await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            Assert.That(action.Starts, Is.Zero);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>持ち時間の前は、行動が続き、何も知らされない。</summary>
        [Test]
        public async Task RunAsync_BeforeTimeLimit_KeepsRunning()
        {
            using var stop = new CancellationTokenSource();
            var action = sandbox.Create();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), stop.Token);
            await Frames.UntilAsync(() => action.Starts == 1);

            sandbox.Now = At(10, 29);
            await Frames.WaitAsync();

            Assert.That(running.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(action.StopRequested, Is.False);
            Assert.That(sandbox.Runner.IsRunning, Is.True);

            stop.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);
        }

        /// <summary>止まるのに時間のかかる行動は、終わるまで待ってから、「持ち時間が来た」になる。</summary>
        [Test]
        public async Task RunAsync_ActionSlowToStopAtTimeLimit_WaitsForIt()
        {
            var action = sandbox.Create();
            action.HoldAfterStop();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);
            await Frames.UntilAsync(() => action.Starts == 1);

            sandbox.Now = At(10, 30);
            await Frames.UntilAsync(() => action.StopRequested);
            await Frames.WaitAsync();

            Assert.That(running.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(sandbox.Runner.IsRunning, Is.True);

            action.ReleaseAfterStop();
            var result = await running;

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
        }
    }
}
