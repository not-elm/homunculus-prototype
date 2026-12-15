#if UNITY_EDITOR
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Characters.Tests.Player
{
    /// <summary>体が、クリップの動きでキャラクターを動かし、止められるまでくり返すことを確かめる。</summary>
    public sealed class CharacterBodyPlayTests
    {
        const int HalfClipFrames = 10;
        const int TwoLoopsFrames = 40;
        const float SamePlace = 0.001f;
        const float FootTolerance = 0.02f;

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

        /// <summary>右腕を上げるクリップを、長さの半分だけ再生すると、右手が再生の前より高い。</summary>
        [Test]
        public async Task PlayLoopAsync_HalfOfArmRaisingClip_RaisesRightHand()
        {
            var before = sandbox.RightHandHeight;

            var playing = sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token);
            await BodySandbox.WaitFramesAsync(HalfClipFrames);

            Assert.That(sandbox.RightHandHeight, Is.GreaterThan(before + 0.05f));
            Assert.That(playing.Status, Is.EqualTo(UniTaskStatus.Pending));
        }

        /// <summary>クリップの終わりを越えても終わらず、頭からくり返す。くり返しの設定のないクリップでも同じである。</summary>
        [Test]
        public async Task PlayLoopAsync_PastClipEnd_KeepsLoopingFromStart()
        {
            var clip = sandbox.RaiseRightArm();
            Assert.That(clip.isLooping, Is.False);

            var playing = sandbox.Body.PlayLoopAsync(clip, stop.Token);
            await BodySandbox.WaitFramesAsync(HalfClipFrames);
            var atHalf = sandbox.RightHandHeight;
            await BodySandbox.WaitFramesAsync(HalfClipFrames / 2);
            var atThreeQuarters = sandbox.RightHandHeight;
            await BodySandbox.WaitFramesAsync(TwoLoopsFrames - HalfClipFrames / 2);

            Assert.That(playing.Status, Is.EqualTo(UniTaskStatus.Pending));
            Assert.That(sandbox.RightHandHeight, Is.EqualTo(atHalf).Within(SamePlace));
            Assert.That(atThreeQuarters, Is.GreaterThan(atHalf + 0.02f));
        }

        /// <summary>足の置き場所の曲線のないクリップでも、脚は筋肉の値のとおりになり、両足が立った所から動かない。</summary>
        /// <param name="foot">調べる足の骨。</param>
        [TestCase(HumanBodyBones.LeftFoot)]
        [TestCase(HumanBodyBones.RightFoot)]
        public async Task PlayLoopAsync_ClipWithoutFootGoals_KeepsFootWhereItStood(HumanBodyBones foot)
        {
            var before = sandbox.Humanoid.Find(foot).position;

            sandbox.Body.PlayLoopAsync(sandbox.RaiseRightArm(), stop.Token).Forget();
            await BodySandbox.WaitFramesAsync(HalfClipFrames);

            Assert.That(Vector3.Distance(sandbox.Humanoid.Find(foot).position, before), Is.LessThan(FootTolerance));
        }
    }
}
#endif
