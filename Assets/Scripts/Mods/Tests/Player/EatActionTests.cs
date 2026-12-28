using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Player
{
    /// <summary>読み込んだご飯を食べる行動が、持ち時間の間、食べるしぐさをくり返し、終わると体を元の姿勢に戻すことを確かめる。</summary>
    public sealed class EatActionTests
    {
        const int EatingFrames = 10;
        const int LongerThanClipFrames = 60;
        const float Moved = 0.05f;

        static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

        /// <summary>食べている間、右手が、食べる前の位置から動いている。</summary>
        [Test]
        public async Task Eat_WhileRunning_MovesRightHand()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            using var stop = new CancellationTokenSource();
            var before = sandbox.RightHand;

            var running = sandbox.RunEatAsync(TimeLimit, stop.Token);
            await BuiltInActionSandbox.WaitFramesAsync(EatingFrames);
            var whileEating = sandbox.RightHand;
            stop.Cancel();
            await running.SuppressCancellationThrow();

            Assert.That(Vector3.Distance(whileEating, before), Is.GreaterThan(Moved));
        }

        /// <summary>アニメーションの長さを越えても終わらず、持ち時間が来ると、持ち時間で終わったという結果になり、食べる前の姿勢に戻る。</summary>
        [Test]
        public async Task Eat_TimeLimitLongerThanClip_RunsUntilTimeLimitThenRestoresPose()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            var before = sandbox.Humanoid.ReadPose();

            var running = sandbox.RunEatAsync(TimeLimit, CancellationToken.None);
            await BuiltInActionSandbox.WaitFramesAsync(LongerThanClipFrames);
            var statusBeforeTimeLimit = running.Status;
            sandbox.Now += TimeLimit;
            var result = await running;

            Assert.That(statusBeforeTimeLimit, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            sandbox.AssertPoseIs(before);
        }

        /// <summary>実行している間に止めると、取り消しとして終わり、食べる前の姿勢に戻る。</summary>
        [Test]
        public async Task Eat_StoppedWhileRunning_EndsAsCanceledAndRestoresPose()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            using var stop = new CancellationTokenSource();
            var before = sandbox.Humanoid.ReadPose();

            var running = sandbox.RunEatAsync(TimeLimit, stop.Token);
            await BuiltInActionSandbox.WaitFramesAsync(EatingFrames);
            stop.Cancel();
            var (wasCanceled, _) = await running.SuppressCancellationThrow();

            Assert.That(wasCanceled, Is.True);
            Assert.That(sandbox.Runner.IsRunning, Is.False);
            sandbox.AssertPoseIs(before);
        }

        /// <summary>続けて 2 回実行すると、2 回とも体が動き、持ち時間で終わる。</summary>
        [Test]
        public async Task Eat_RunTwice_MovesAndEndsAtTimeLimitBothTimes()
        {
            using var sandbox = await BuiltInActionSandbox.CreateAsync();
            var before = sandbox.RightHand;

            for (var run = 1; run <= 2; run++)
            {
                var running = sandbox.RunEatAsync(TimeLimit, CancellationToken.None);
                await BuiltInActionSandbox.WaitFramesAsync(EatingFrames);
                var whileEating = sandbox.RightHand;
                sandbox.Now += TimeLimit;
                var result = await running;

                Assert.That(Vector3.Distance(whileEating, before), Is.GreaterThan(Moved), $"{run} 回目の動き");
                Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached), $"{run} 回目の終わり方");
            }
        }
    }
}