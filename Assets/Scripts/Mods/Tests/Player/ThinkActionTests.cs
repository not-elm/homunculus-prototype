using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Player
{
    /// <summary>読み込んだ考えごとをする行動が、考えるしぐさをくり返しながら考え、考えたことをログに書き、終わると体を元の姿勢に戻すことを確かめる。</summary>
    public sealed class ThinkActionTests
    {
        const string Detail = "土星の環がどうして消えないのかを考える";
        const string Thought = "環が氷だと知って、少し身近に感じた。";
        const int GestureFrames = 10;
        const int LongerThanClipFrames = 200;
        const float Moved = 0.05f;

        static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(10);

        /// <summary>考えの答えを待っている間も、右手が、始める前の位置から動いている。</summary>
        [Test]
        public async Task Think_WhileWaitingForThought_MovesRightHand()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            using var stop = new CancellationTokenSource();
            sandbox.Mind.IsHeld = true;
            var before = sandbox.RightHand;

            var running = sandbox.RunThinkAsync(Detail, TimeLimit, stop.Token);
            await BuiltInActionSandbox.WaitFramesAsync(GestureFrames);
            var whileThinking = sandbox.RightHand;
            stop.Cancel();
            await running.SuppressCancellationThrow();

            Assert.That(sandbox.Mind.Topics, Is.EqualTo(new[] { Detail }));
            Assert.That(Vector3.Distance(whileThinking, before), Is.GreaterThan(Moved));
        }

        /// <summary>考えたことをログに書き、アニメーションの長さを越えても続き、持ち時間が来ると、持ち時間で終わったという結果になり、始める前の姿勢に戻る。</summary>
        [Test]
        public async Task Think_ThoughtArrives_LogsItAndRunsUntilTimeLimitThenRestoresPose()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            sandbox.Mind.Thought = Thought;
            var before = sandbox.Humanoid.ReadPose();

            var running = sandbox.RunThinkAsync(Detail, TimeLimit, CancellationToken.None);
            await BuiltInActionSandbox.WaitFramesAsync(LongerThanClipFrames);
            var statusBeforeTimeLimit = running.Status;
            sandbox.Now += TimeLimit;
            var result = await running;

            Assert.That(statusBeforeTimeLimit, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            Assert.That(sandbox.Notes, Is.EqualTo(new[] { "思ったこと: " + Thought }));
            sandbox.AssertPoseIs(before);
        }

        /// <summary>考えられなくても、失敗せず、ログに何も書かずに、しぐさを続ける。</summary>
        [Test]
        public async Task Think_NoThought_KeepsGestureAndLogsNothing()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            var before = sandbox.RightHand;

            var running = sandbox.RunThinkAsync(Detail, TimeLimit, CancellationToken.None);
            await BuiltInActionSandbox.WaitFramesAsync(GestureFrames);
            var afterNoThought = sandbox.RightHand;
            sandbox.Now += TimeLimit;
            var result = await running;

            Assert.That(sandbox.Mind.Topics, Has.Count.EqualTo(1));
            Assert.That(Vector3.Distance(afterNoThought, before), Is.GreaterThan(Moved));
            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            Assert.That(sandbox.Notes, Is.Empty);
        }

        /// <summary>考えの答えを待っている間に止めると、取り消しとして終わり、始める前の姿勢に戻る。</summary>
        [Test]
        public async Task Think_StoppedWhileWaitingForThought_EndsAsCanceledAndRestoresPose()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            using var stop = new CancellationTokenSource();
            sandbox.Mind.IsHeld = true;
            var before = sandbox.Humanoid.ReadPose();

            var running = sandbox.RunThinkAsync(Detail, TimeLimit, stop.Token);
            await BuiltInActionSandbox.WaitFramesAsync(GestureFrames);
            stop.Cancel();
            var (wasCanceled, _) = await running.SuppressCancellationThrow();

            Assert.That(wasCanceled, Is.True);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
            Assert.That(sandbox.Notes, Is.Empty);
            sandbox.AssertPoseIs(before);
        }
    }
}
