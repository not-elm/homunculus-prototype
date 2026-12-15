#if UNITY_EDITOR
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Characters.Tests.Player
{
    /// <summary>体が、止められたら再生をやめ、キャラクターを再生の前の姿勢に戻すことを確かめる。</summary>
    public sealed class CharacterBodyStopTests
    {
        const int PlayingFrames = 10;

        BodySandbox sandbox;

        /// <summary>テストごとに、ヒューマノイドと体を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new BodySandbox();
        }

        /// <summary>ヒューマノイドを片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox.Dispose();
        }

        /// <summary>再生の途中で止めると、取り消しとして終わり、どの骨も再生の前の位置と向きに戻る。次のフレームでも、そのままである。</summary>
        [Test]
        public async Task Stop_WhilePlaying_EndsAsCanceledAndRestoresPose()
        {
            var before = sandbox.Humanoid.ReadPose();
            using var stop = new CancellationTokenSource();
            var playing = sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token);
            await BodySandbox.WaitFramesAsync(PlayingFrames);

            stop.Cancel();
            var wasCanceled = await playing.SuppressCancellationThrow();

            Assert.That(wasCanceled, Is.True);
            sandbox.AssertPoseIs(before);
            await BodySandbox.WaitFramesAsync(2);
            sandbox.AssertPoseIs(before);
        }

        /// <summary>止めたあと、同じ体でもう一度再生できる。2 回目も体が動き、止めると、最初の再生の前の姿勢に戻る。</summary>
        [Test]
        public async Task Stop_ThenPlayAgain_MovesAndRestoresFirstPose()
        {
            var before = sandbox.Humanoid.ReadPose();
            var heightBefore = sandbox.RightHandHeight;
            await PlayThenStopAsync();

            using var stop = new CancellationTokenSource();
            var playing = sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token);
            await BodySandbox.WaitFramesAsync(PlayingFrames);
            var heightWhilePlaying = sandbox.RightHandHeight;
            stop.Cancel();
            var wasCanceled = await playing.SuppressCancellationThrow();

            Assert.That(heightWhilePlaying, Is.GreaterThan(heightBefore + 0.05f));
            Assert.That(wasCanceled, Is.True);
            sandbox.AssertPoseIs(before);
        }

        /// <summary>始める前から止められていると、体は動かず、取り消しとして終わる。</summary>
        [Test]
        public async Task PlayLoopAsync_AlreadyStopped_DoesNotMoveAndEndsAsCanceled()
        {
            var before = sandbox.Humanoid.ReadPose();
            using var stop = new CancellationTokenSource();
            stop.Cancel();

            var wasCanceled = await sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token).SuppressCancellationThrow();
            await BodySandbox.WaitFramesAsync(2);

            Assert.That(wasCanceled, Is.True);
            sandbox.AssertPoseIs(before);
        }

        /// <summary>再生中にキャラクターが消されたら、例外を出さずに、取り消しとして終わる。</summary>
        [Test]
        public async Task CharacterDestroyed_WhilePlaying_EndsAsCanceled()
        {
            var playing = sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), CancellationToken.None);
            await BodySandbox.WaitFramesAsync(PlayingFrames);

            Object.Destroy(sandbox.Humanoid.Animator.gameObject);
            var wasCanceled = await playing.SuppressCancellationThrow();

            Assert.That(wasCanceled, Is.True);
        }

        async UniTask PlayThenStopAsync()
        {
            using var stop = new CancellationTokenSource();
            var playing = sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token);
            await BodySandbox.WaitFramesAsync(PlayingFrames);
            stop.Cancel();
            await playing.SuppressCancellationThrow();
        }
    }
}
#endif
