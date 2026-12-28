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
    /// <summary>実行中の行動が、アプリが渡すものを通して、ログに文を書けることを確かめる。</summary>
    public sealed class ActionRunnerLogTests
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

        /// <summary>実行の間に書いた文は、書き手に渡り、行動は続く。</summary>
        [Test]
        public async Task LogActivity_WhileRunning_PassesTextToWriter()
        {
            var action = sandbox.Create();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            action.Context.LogActivity("疑問を 1 つ調べた");

            Assert.That(sandbox.Notes, Is.EqualTo(new[] { "疑問を 1 つ調べた" }));
            Assert.That(sandbox.Runner.IsRunning, Is.True);
            action.Finish();
            var result = await running;
            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Completed));
        }

        /// <summary>空か空白だけの文は、引数の誤りとして行動に返り、書き手は何も覚えない。</summary>
        /// <param name="text">空か空白だけの文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\n\t")]
        public async Task LogActivity_BlankText_IsRefused(string text)
        {
            var action = sandbox.Create();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.Throws<ArgumentException>(() => action.Context.LogActivity(text));

            Assert.That(sandbox.Notes, Is.Empty);
            action.Finish();
            await running;
        }

        /// <summary>保存できない文字（NUL、対になっていないサロゲート）を含む文も、引数の誤りとして行動に返る。</summary>
        [Test]
        public async Task LogActivity_TextThatCannotBeStored_IsRefused()
        {
            var action = sandbox.Create();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.Throws<ArgumentException>(() => action.Context.LogActivity("鍋の\0火を止めた"));
            Assert.Throws<ArgumentException>(() => action.Context.LogActivity("鍋の\ud83c火を止めた"));

            Assert.That(sandbox.Notes, Is.Empty);
            action.Finish();
            await running;
        }

        /// <summary>メインスレッドの外から書くと、呼び方の誤りとして行動に返り、書き手は呼ばれない。</summary>
        [Test]
        public async Task LogActivity_OutsideMainThread_IsRefused()
        {
            var action = sandbox.Create();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);
            var context = action.Context;

            await UniTask.RunOnThreadPool(() =>
            {
                Assert.Throws<InvalidOperationException>(() => context.LogActivity("疑問を 1 つ調べた"));
            });

            Assert.That(sandbox.Notes, Is.Empty);
            action.Finish();
            await running;
        }

        /// <summary>行動が終わったあとに、受け取ったものを使って書いても、例外にならず、書き手は呼ばれない。</summary>
        [Test]
        public async Task LogActivity_AfterActionEnded_IsIgnored()
        {
            var action = sandbox.Create();
            action.Finish();
            await sandbox.Runner.RunAsync(action, "", At(10, 30), CancellationToken.None);

            Assert.DoesNotThrow(() => action.Context.LogActivity("終わったあとの文"));
            Assert.DoesNotThrow(() => action.Context.LogActivity("   "));

            Assert.That(sandbox.Notes, Is.Empty);
        }

        /// <summary>止まるよう伝えたあとでも、行動が実際に終わるまでは、書いた文は書き手に渡る。落とすかは、書き手が決める。</summary>
        [Test]
        public async Task LogActivity_StoppingButNotEnded_PassesTextToWriter()
        {
            var action = sandbox.Create();
            action.HoldAfterStop();
            using var stop = new CancellationTokenSource();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 30), stop.Token);

            stop.Cancel();
            await Frames.UntilAsync(() => action.StopRequested);
            action.Context.LogActivity("鍋の火を止めた");

            Assert.That(sandbox.Notes, Is.EqualTo(new[] { "鍋の火を止めた" }));
            action.ReleaseAfterStop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);
        }
    }
}
