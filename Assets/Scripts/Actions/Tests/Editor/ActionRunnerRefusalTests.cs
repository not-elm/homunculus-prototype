using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Actions.Tests.Editor.ActionSandbox;
using Object = UnityEngine.Object;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>実行中の 2 つ目の頼みと、間違った頼みを、行動を始めずに断ることを確かめる。</summary>
    public sealed class ActionRunnerRefusalTests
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

        /// <summary>実行中に頼まれた 2 つ目は断り、1 つ目は止めずに最後まで動かす。</summary>
        [Test]
        public async Task RunAsync_WhileRunning_RefusesSecondAndKeepsFirst()
        {
            var first = sandbox.Create("read");
            var second = sandbox.Create("stretch");
            var running = sandbox.Runner.RunAsync(first, "", At(10, 30), CancellationToken.None);
            await Frames.UntilAsync(() => first.Starts == 1);

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Runner.RunAsync(second, "", At(10, 30), CancellationToken.None));

            Assert.That(second.Starts, Is.Zero);
            Assert.That(first.StopRequested, Is.False);
            Assert.That(sandbox.Runner.IsRunning, Is.True);

            first.Finish();
            var result = await running;

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Completed));
        }

        /// <summary>何も実行していなければ、実行中ではない。</summary>
        [Test]
        public void IsRunning_NothingStarted_IsFalse()
        {
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>行動を渡さない実行は断る。</summary>
        [Test]
        public async Task RunAsync_NoAction_IsRefused()
        {
            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await sandbox.Runner.RunAsync(null, "", At(10, 30), CancellationToken.None));

            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>破棄したアセットの実行は、行動がないものとして断る。</summary>
        [Test]
        public async Task RunAsync_DestroyedAsset_IsRefused()
        {
            var action = sandbox.Create();
            Object.DestroyImmediate(action);

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None));

            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>することの文を null で渡した実行は断り、行動を始めない。</summary>
        [Test]
        public async Task RunAsync_NoDetail_IsRefused()
        {
            var action = sandbox.Create();
            action.Finish();

            var error = await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await sandbox.Runner.RunAsync(action, null, At(10, 30), CancellationToken.None));

            Assert.That(error.ParamName, Is.EqualTo("detail"));
            Assert.That(action.Starts, Is.Zero);
        }

        /// <summary>持ち時間の終わりを協定世界時で渡した実行は断り、行動を始めない。</summary>
        [Test]
        public async Task RunAsync_UtcEndTime_IsRefused()
        {
            var action = sandbox.Create();
            var utc = DateTime.SpecifyKind(At(10, 30), DateTimeKind.Utc);

            var error = await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await sandbox.Runner.RunAsync(action, "", utc, CancellationToken.None));

            Assert.That(error.ParamName, Is.EqualTo("endsAt"));
            Assert.That(action.Starts, Is.Zero);
        }

        /// <summary>メインスレッドの外からの実行は断り、行動を始めない。</summary>
        [Test]
        public async Task RunAsync_OutsideMainThread_IsRefused()
        {
            var action = sandbox.Create();
            var runner = sandbox.Runner;

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await runner.RunAsync(action, "", At(10, 30), CancellationToken.None)));

            Assert.That(action.Starts, Is.Zero);
            Assert.That(runner.IsRunning, Is.False);
        }

        /// <summary>時計を渡さずには作れない。</summary>
        [Test]
        public void Constructor_NoClock_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new ActionRunner(null, sandbox.Body, _ => { }, sandbox.Mind));
        }

        /// <summary>体を渡さずには作れない。</summary>
        [Test]
        public void Constructor_NoBody_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new ActionRunner(() => At(10, 0), null, _ => { }, sandbox.Mind));
        }

        /// <summary>行動がログに書いた文の書き手を渡さずには作れない。</summary>
        [Test]
        public void Constructor_NoNoteWriter_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new ActionRunner(() => At(10, 0), sandbox.Body, null, sandbox.Mind));
        }

        /// <summary>考えさせる口を渡さずには作れない。</summary>
        [Test]
        public void Constructor_NoMind_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new ActionRunner(() => At(10, 0), sandbox.Body, _ => { }, null));
        }
    }
}
