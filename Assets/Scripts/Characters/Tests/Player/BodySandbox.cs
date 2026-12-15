#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hmcs.Characters.Tests.Player
{
    /// <summary>テスト 1 つぶんの、ヒューマノイド、体、クリップ。フレームの時間を、決まった長さに固定する。</summary>
    /// <remarks>ヒューマノイドのクリップは、プレイヤーの中では作れないので、エディターの中だけで使う。</remarks>
    internal sealed class BodySandbox : IDisposable
    {
        /// <summary>1 フレームで進む時間（秒）。</summary>
        internal const float FrameTime = 0.05f;

        /// <summary><see cref="RaiseRightArm"/> の長さ（秒）。20 フレームぶんである。</summary>
        internal const float ClipLength = 1f;

        const float PoseTolerance = 0.0001f;

        readonly List<AnimationClip> clips = new List<AnimationClip>();

        /// <summary>ヒューマノイドと体を作り、フレームの時間を固定する。</summary>
        internal BodySandbox()
        {
            Time.captureDeltaTime = FrameTime;
            Humanoid = new TestHumanoid();
            Body = new CharacterBody(Humanoid.Animator);
        }

        /// <summary>体が動かすヒューマノイド。</summary>
        internal TestHumanoid Humanoid { get; }

        /// <summary><see cref="Humanoid"/> を動かす体。</summary>
        internal CharacterBody Body { get; }

        /// <summary>右手の高さ。</summary>
        internal float RightHandHeight => Humanoid.Find(HumanBodyBones.RightHand).position.y;

        /// <summary>立ったまま、右腕を、横に広げた所から上へ、一定の速さで上げるクリップを作る。くり返しの設定はない。</summary>
        internal AnimationClip RaiseRightArm()
        {
            var clip = new AnimationClip { name = "raise-right-arm" };
            Stand(clip);
            foreach (var side in new[] { "Left", "Right" }) SpreadLimbs(clip, side);
            SetCurve(clip, "Right Arm Down-Up", AnimationCurve.Linear(0f, 0.4f, ClipLength, 1f));
            clips.Add(clip);
            return clip;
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

        /// <summary>ヒューマノイドとクリップを取り除き、フレームの時間を元に戻す。</summary>
        public void Dispose()
        {
            Humanoid.Dispose();
            foreach (var clip in clips) Object.Destroy(clip);
            Time.captureDeltaTime = 0f;
        }

        /// <summary>体を、立った高さで、正面に向けておく。この曲線がないと、体が原点に沈む。</summary>
        /// <param name="clip">曲線を足すクリップ。</param>
        static void Stand(AnimationClip clip)
        {
            Hold(clip, "RootT.x", 0f);
            Hold(clip, "RootT.y", 1f);
            Hold(clip, "RootT.z", 0f);
            Hold(clip, "RootQ.x", 0f);
            Hold(clip, "RootQ.y", 0f);
            Hold(clip, "RootQ.z", 0f);
            Hold(clip, "RootQ.w", 1f);
        }

        /// <summary>片側の腕と脚を、腕を横に広げて立った姿勢の値にしておく。曲線のない筋肉は 0 になり、ひざと股が曲がる。</summary>
        /// <param name="clip">曲線を足すクリップ。</param>
        /// <param name="side">筋肉の名前の頭に付く側。<c>Left</c> か <c>Right</c>。</param>
        static void SpreadLimbs(AnimationClip clip, string side)
        {
            Hold(clip, $"{side} Upper Leg Front-Back", 0.6f);
            Hold(clip, $"{side} Lower Leg Stretch", 1f);
            Hold(clip, $"{side} Arm Down-Up", 0.4f);
            Hold(clip, $"{side} Arm Front-Back", 0.3f);
            Hold(clip, $"{side} Forearm Stretch", 1f);
        }

        static void Hold(AnimationClip clip, string muscle, float value)
        {
            SetCurve(clip, muscle, AnimationCurve.Constant(0f, ClipLength, value));
        }

        static void SetCurve(AnimationClip clip, string muscle, AnimationCurve curve)
        {
            AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve("", typeof(Animator), muscle), curve);
        }
    }
}
#endif
