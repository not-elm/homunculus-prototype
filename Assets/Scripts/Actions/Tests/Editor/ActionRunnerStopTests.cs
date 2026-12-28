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
    /// <summary>実行を途中で止められ、行動が止まるまで待ち、そのあと次を実行できることを確かめる。</summary>
    public sealed class ActionRunnerStopTests
    {
        ActionSandbox sandbox;
        CancellationTokenSource stop;

        /// <summary>テストごとに、実行の部品と、取り消しの元を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new ActionSandbox();
            stop = new CancellationTokenSource();
        }

        /// <summary>作った行動と、取り消しの元を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            stop.Dispose();
            sandbox.Dispose();
        }

        /// <summary>実行中に取り消すと、行動に止まるよう伝わり、取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_CanceledWhileRunning_StopsActionAndEndsAsCanceled()
        {
            var action = sandbox.Create();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), stop.Token);
            await Frames.UntilAsync(() => action.Starts == 1);

            stop.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);

            Assert.That(action.StopRequested, Is.True);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>止められた行動が、例外を投げずに返っても、取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_ActionReturnsWhenCanceled_EndsAsCanceled()
        {
            var action = sandbox.Create();
            action.ReturnOnStop();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), stop.Token);
            await Frames.UntilAsync(() => action.Starts == 1);

            stop.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);
        }

        /// <summary>止めたあとは、次の行動を実行できる。</summary>
        [Test]
        public async Task RunAsync_AfterCancel_RunsNextAction()
        {
            var first = sandbox.Create("read");
            var next = sandbox.Create("stretch");
            next.Finish();
            var running = sandbox.Runner.RunAsync(first, "", At(10, 30), stop.Token);
            await Frames.UntilAsync(() => first.Starts == 1);
            stop.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);

            var result = await sandbox.Runner.RunAsync(next, "", At(10, 30), CancellationToken.None);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Completed));
            Assert.That(next.Starts, Is.EqualTo(1));
        }

        /// <summary>始める前に取り消してあれば、行動を始めずに、取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_AlreadyCanceled_DoesNotStart()
        {
            var action = sandbox.Create();
            stop.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await sandbox.Runner.RunAsync(action, "", At(10, 30), stop.Token));

            Assert.That(action.Starts, Is.Zero);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>止まるのに時間のかかる行動は、終わるまで実行が終わらず、その間は次を実行できない。</summary>
        [Test]
        public async Task RunAsync_ActionSlowToStopAfterCancel_WaitsForIt()
        {
            var action = sandbox.Create("read");
            action.HoldAfterStop();
            var next = sandbox.Create("stretch");
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), stop.Token);
            await Frames.UntilAsync(() => action.Starts == 1);

            stop.Cancel();
            await Frames.UntilAsync(() => action.StopRequested);
            await Frames.WaitAsync();

            Assert.That(running.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(sandbox.Runner.IsRunning, Is.True);
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Runner.RunAsync(next, "", At(10, 30), CancellationToken.None));
            Assert.That(next.Starts, Is.Zero);

            action.ReleaseAfterStop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }
    }
}
