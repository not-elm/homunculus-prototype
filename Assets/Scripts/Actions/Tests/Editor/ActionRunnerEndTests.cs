using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using NUnit.Framework;
using static Hmcs.Actions.Tests.Editor.ActionSandbox;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>行動が自分で終わったときと、失敗したときに、終わり方が分かることを確かめる。</summary>
    public sealed class ActionRunnerEndTests
    {
        ActionSandbox sandbox;

        /// <summary>テストごとに、実行の部品を用意する。</summary>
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

        /// <summary>自分で終わる行動は、1 回だけ始まり、「最後までした」になる。</summary>
        [Test]
        public async Task RunAsync_ActionFinishesItself_ReportsCompleted()
        {
            var action = sandbox.Create();
            action.Finish();

            var result = await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Completed));
            Assert.That(result.Error, Is.Null);
            Assert.That(action.Starts, Is.EqualTo(1));
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>行動がほかのスレッドで終わっても、結果はメインスレッドで受け取る。</summary>
        [Test]
        public async Task RunAsync_ActionFinishesOutsideMainThread_ReportsOnMainThread()
        {
            var action = sandbox.Create();
            action.FinishOutsideMainThread();

            var result = await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(PlayerLoopHelper.IsMainThread, Is.True);
            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Completed));
        }

        /// <summary>行動に、持ち時間の終わりが伝わる。</summary>
        [Test]
        public async Task RunAsync_Always_TellsActionWhenTimeEnds()
        {
            var action = sandbox.Create();
            action.Finish();

            await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(action.EndsAt, Is.EqualTo(At(10, 30)));
        }

        /// <summary>行動に、実行の部品を作るときに決めた体が渡る。</summary>
        [Test]
        public async Task RunAsync_Always_GivesActionTheBody()
        {
            var action = sandbox.Create();
            action.Finish();

            await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(action.Body, Is.SameAs(sandbox.Body));
        }

        /// <summary>途中で例外を投げる行動は、「失敗した」になり、原因が分かる。</summary>
        [Test]
        public async Task RunAsync_ActionThrows_ReportsFailureWithCause()
        {
            var cause = new InvalidOperationException("小道具がありません。");
            var action = sandbox.Create();
            action.Fail(cause);

            var result = await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Failed));
            Assert.That(result.Error, Is.SameAs(cause));
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>待つ前に例外を投げる行動も、「失敗した」になり、原因が分かる。</summary>
        [Test]
        public async Task RunAsync_ActionThrowsAtStart_ReportsFailureWithCause()
        {
            var cause = new InvalidOperationException("始められません。");
            var action = sandbox.Create();
            action.ThrowAtStart(cause);

            var result = await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Failed));
            Assert.That(result.Error, Is.SameAs(cause));
        }

        /// <summary>止められていないのに取り消しで終わる行動は、「失敗した」になる。</summary>
        [Test]
        public async Task RunAsync_ActionEndsAsCanceledUnasked_ReportsFailure()
        {
            var action = sandbox.Create();
            action.EndAsCanceled();

            var result = await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Failed));
            Assert.That(result.Error, Is.InstanceOf<OperationCanceledException>());
        }

        /// <summary>失敗のあとも、次の行動を実行できる。</summary>
        [Test]
        public async Task RunAsync_AfterFailure_RunsNextAction()
        {
            var failing = sandbox.Create("fall");
            failing.Fail(new InvalidOperationException("転びました。"));
            var next = sandbox.Create("stretch");
            next.Finish();
            await sandbox.Runner.RunAsync(failing, "", At(10, 30), CancellationToken.None);

            var result = await sandbox.Runner.RunAsync(next, "", At(10, 30), CancellationToken.None);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Completed));
            Assert.That(next.Starts, Is.EqualTo(1));
        }

        /// <summary>同じ行動を、続けて 2 回実行できる。</summary>
        [Test]
        public async Task RunAsync_SameActionTwice_StartsItTwice()
        {
            var action = sandbox.Create();
            action.Finish();
            await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            await sandbox.Runner.RunAsync(action, "", At(11, 0), CancellationToken.None);

            Assert.That(action.Starts, Is.EqualTo(2));
            Assert.That(action.EndsAt, Is.EqualTo(At(11, 0)));
        }
    }
}
