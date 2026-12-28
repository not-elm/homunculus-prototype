using System;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Actions.BuiltIn;
using Hmcs.Actions.Host;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using UnityEngine;
using static Hmcs.Actions.Tests.Editor.ActionSandbox;
using Object = UnityEngine.Object;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>時間を過ごす行動が、止められるまで続くことを確かめる。</summary>
    public sealed class PassTimeActionTests
    {
        ActionSandbox sandbox;
        PassTimeAction action;

        /// <summary>テストごとに、時計を 10 時 0 分に合わせた実行の部品と、時間を過ごす行動を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new ActionSandbox();
            action = ScriptableObject.CreateInstance<PassTimeAction>();
            JsonUtility.FromJsonOverwrite("{\"id\":\"idle\",\"description\":\"何もせずに、ぼんやり過ごす。\"}", action);
        }

        /// <summary>作った行動を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(action);
            sandbox.Dispose();
        }

        /// <summary>持ち時間が来るまでは終わらず、持ち時間が来ると「持ち時間が来た」になる。</summary>
        [Test]
        public async Task RunAsync_UntilTimeLimit_KeepsRunningThenReportsTimeLimit()
        {
            var running = sandbox.Runner.RunAsync(action, "", At(10, 10), CancellationToken.None);
            sandbox.Now = At(10, 9);
            await Frames.WaitAsync();
            Assert.That(sandbox.Runner.IsRunning, Is.True);

            sandbox.Now = At(10, 10);
            var result = await running;

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            Assert.That(result.Error, Is.Null);
        }

        /// <summary>途中で止めるよう頼むと、行動は止まり、実行は取り消しとして終わる。</summary>
        [Test]
        public async Task RunAsync_CanceledWhileRunning_EndsAsCanceled()
        {
            using var stop = new CancellationTokenSource();
            var running = sandbox.Runner.RunAsync(action, "", At(10, 10), stop.Token);
            await Frames.WaitAsync();
            Assert.That(sandbox.Runner.IsRunning, Is.True);

            stop.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
        }

        /// <summary>同じ行動を続けて 2 回実行しても、どちらも持ち時間まで続いて、持ち時間で終わる。</summary>
        [Test]
        public async Task RunAsync_Twice_RunsUntilTimeLimitEachTime()
        {
            foreach (var minute in new[] { 10, 20 })
            {
                var running = sandbox.Runner.RunAsync(action, "", At(10, minute), CancellationToken.None);
                await Frames.WaitAsync();
                Assert.That(sandbox.Runner.IsRunning, Is.True);

                sandbox.Now = At(10, minute);
                var result = await running;

                Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            }
        }
    }
}
