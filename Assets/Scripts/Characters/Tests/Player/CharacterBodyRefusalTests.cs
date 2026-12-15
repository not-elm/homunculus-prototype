#if UNITY_EDITOR
using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Characters.Tests.Player
{
    /// <summary>体が、再生中の 2 つ目の頼みと、間違った頼みを、体を動かさずに断ることを確かめる。</summary>
    public sealed class CharacterBodyRefusalTests
    {
        const int PlayingFrames = 5;

        BodySandbox sandbox;
        CancellationTokenSource stop;

        /// <summary>テストごとに、ヒューマノイドと体を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new BodySandbox();
            stop = new CancellationTokenSource();
        }

        /// <summary>再生を止め、ヒューマノイドを片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            stop.Cancel();
            stop.Dispose();
            sandbox.Dispose();
        }

        /// <summary>再生中に頼まれた 2 つ目は断り、1 つ目はそのまま続ける。</summary>
        [Test]
        public async Task PlayLoopAsync_WhilePlaying_RefusesSecondAndKeepsFirst()
        {
            var first = sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token);
            await BodySandbox.WaitFramesAsync(PlayingFrames);
            var heightAtRefusal = sandbox.RightHandHeight;
            var another = sandbox.RaiseRightArm();

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.Body.PlayLoopAsync(another, stop.Token));
            await BodySandbox.WaitFramesAsync(PlayingFrames);

            Assert.That(first.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(sandbox.RightHandHeight, Is.GreaterThan(heightAtRefusal + 0.02f));
        }

        /// <summary>クリップを渡さない頼みは断り、体を動かさない。断ったあとも、再生を頼める。</summary>
        [Test]
        public async Task PlayLoopAsync_NoClip_IsRefused()
        {
            var before = sandbox.Humanoid.ReadPose();

            await AsyncAssert.ThrowsAsync<ArgumentNullException>(
                async () => await sandbox.Body.PlayLoopAsync(null, stop.Token));
            await BodySandbox.WaitFramesAsync(2);

            sandbox.AssertPoseIs(before);
            var playing = sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token);
            await BodySandbox.WaitFramesAsync(PlayingFrames);
            Assert.That(playing.Status, Is.EqualTo(UniTaskStatus.Pending));
        }

        /// <summary>メインスレッドの外からの頼みは断り、体を動かさない。</summary>
        [Test]
        public async Task PlayLoopAsync_OutsideMainThread_IsRefused()
        {
            var before = sandbox.Humanoid.ReadPose();
            var body = sandbox.Body;
            var clip = sandbox.RaiseRightArm();
            var token = stop.Token;

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await body.PlayLoopAsync(clip, token)));
            await BodySandbox.WaitFramesAsync(2);

            sandbox.AssertPoseIs(before);
        }

        /// <summary><see cref="Animator"/> を渡さずには作れない。</summary>
        [Test]
        public void Constructor_NoAnimator_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new CharacterBody(null));
        }

        /// <summary>ヒューマノイドのアバターを持たない <see cref="Animator"/> からは作れない。</summary>
        [Test]
        public void Constructor_NotHumanoid_IsRefused()
        {
            var plain = new GameObject("plain").AddComponent<Animator>();

            Assert.Throws<ArgumentException>(() => _ = new CharacterBody(plain));

            UnityEngine.Object.Destroy(plain.gameObject);
        }
    }
}
#endif
