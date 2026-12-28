using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Characters;
using Hmcs.Characters.Tests.Player;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Player
{
    /// <summary>テスト 1 つぶんの、読み込んだ組み込みの MOD の行動、ヒューマノイド、実行する部品。時刻とフレームの時間は、テストが決める。</summary>
    internal sealed class BuiltInActionSandbox : IDisposable
    {
        /// <summary>1 フレームで進む時間（秒）。</summary>
        internal const float FrameTime = 0.05f;

        const float PoseTolerance = 0.0001f;

        readonly BundledMods mods;

        BuiltInActionSandbox(BundledMods mods)
        {
            this.mods = mods;
            Time.captureDeltaTime = FrameTime;
            Humanoid = new TestHumanoid();
            Runner = new ActionRunner(() => Now, new CharacterBody(Humanoid.Animator), Notes.Add, Mind);
        }

        /// <summary>行動がログに書いた文。</summary>
        internal List<string> Notes { get; } = new List<string>();

        /// <summary>行動が考えるときに使う口。</summary>
        internal StubMind Mind { get; } = new StubMind();

        /// <summary>行動が動かすヒューマノイド。</summary>
        internal TestHumanoid Humanoid { get; }

        /// <summary><see cref="Humanoid"/> の体で、行動を実行する部品。</summary>
        internal ActionRunner Runner { get; }

        /// <summary>実行する部品に見せる、今の時刻。</summary>
        internal DateTime Now { get; set; } = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Local);

        /// <summary>右手の位置。</summary>
        internal Vector3 RightHand => Humanoid.Find(HumanBodyBones.RightHand).position;

        /// <summary>同梱の MOD を読み込み、ヒューマノイドと、実行する部品を用意する。</summary>
        internal static async UniTask<BuiltInActionSandbox> CreateAsync()
        {
            return new BuiltInActionSandbox(await BundledMods.LoadAsync());
        }

        /// <summary>ご飯を食べる行動を、今の時刻からの持ち時間で実行する。</summary>
        /// <param name="timeLimit">持ち時間。</param>
        /// <param name="cancellationToken">頼んだ側の取り消しの合図。</param>
        internal UniTask<ActionResult> RunEatAsync(TimeSpan timeLimit, CancellationToken cancellationToken)
        {
            return Runner.RunAsync(mods.Eat, "", Now + timeLimit, cancellationToken);
        }

        /// <summary>考えごとをする行動を、今の時刻からの持ち時間で実行する。</summary>
        /// <param name="detail">この実行ですること。</param>
        /// <param name="timeLimit">持ち時間。</param>
        /// <param name="cancellationToken">頼んだ側の取り消しの合図。</param>
        internal UniTask<ActionResult> RunThinkAsync(string detail, TimeSpan timeLimit, CancellationToken cancellationToken)
        {
            return Runner.RunAsync(mods.Think, detail, Now + timeLimit, cancellationToken);
        }

        /// <summary>アニメーションが体に届いたあとまで、フレームを待つ。</summary>
        /// <param name="frames">待つフレームの数。</param>
        internal static async UniTask WaitFramesAsync(int frames)
        {
            for (var i = 0; i < frames; i++) await UniTask.Yield(PlayerLoopTiming.PostLateUpdate);
        }

        /// <summary>今の姿勢が、控えた姿勢と同じであることを確かめる。</summary>
        /// <param name="expected">前に <see cref="TestHumanoid.ReadPose"/> で控えた姿勢。</param>
        internal void AssertPoseIs((Vector3 Position, Quaternion Rotation)[] expected)
        {
            var actual = Humanoid.ReadPose();
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.That(Vector3.Distance(actual[i].Position, expected[i].Position), Is.LessThan(PoseTolerance), $"骨 {i} の位置");
                Assert.That(Quaternion.Angle(actual[i].Rotation, expected[i].Rotation), Is.LessThan(PoseTolerance), $"骨 {i} の向き");
            }
        }

        /// <summary>ヒューマノイドと、読み込んだ MOD を片付け、フレームの時間を元に戻す。</summary>
        public void Dispose()
        {
            Humanoid.Dispose();
            mods.Dispose();
            Time.captureDeltaTime = 0f;
        }
    }
}