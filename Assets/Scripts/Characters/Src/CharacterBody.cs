using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace Hmcs.Characters
{
    /// <summary>キャラクターの体。<see cref="Animator"/> に、ヒューマノイドのアニメーションを流して動かす。</summary>
    /// <remarks>
    /// キャラクターごとに 1 つ作る。どのメンバーもメインスレッドから呼ぶ。
    /// 再生のたびにグラフを作り、止めるときに壊す。<see cref="Animator"/> のコントローラーは使わない。
    /// </remarks>
    public sealed class CharacterBody : ICharacterBody
    {
        const string GraphName = "CharacterBody";

        readonly Animator animator;
        bool isPlaying;

        /// <summary>動かす <see cref="Animator"/> から作る。</summary>
        /// <param name="animator">キャラクターの <see cref="Animator"/>。ヒューマノイドのアバターを持つものを渡す。</param>
        /// <exception cref="ArgumentException">アバターがヒューマノイドではない。</exception>
        public CharacterBody(Animator animator)
        {
            if (animator == null) throw new ArgumentNullException(nameof(animator));
            if (!animator.isHuman) throw new ArgumentException("ヒューマノイドのアバターを持つ Animator を渡してください。", nameof(animator));

            this.animator = animator;
        }

        /// <inheritdoc />
        /// <remarks>再生中にキャラクターが消されたら、姿勢を戻さずに、取り消しとして終わる。</remarks>
        public async UniTask PlayLoopAsync(AnimationClip clip, CancellationToken cancellationToken)
        {
            RequireMainThread();
            if (clip == null) throw new ArgumentNullException(nameof(clip));

            RequireIdle();
            cancellationToken.ThrowIfCancellationRequested();

            isPlaying = true;
            var pose = Pose.Read(animator);
            var graph = PlayableGraph.Create(GraphName);
            try
            {
                await LoopAsync(Connect(graph, clip), clip.length, cancellationToken);
            }
            finally
            {
                graph.Destroy();
                if (animator != null) pose.Write();
                isPlaying = false;
            }
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("体は、メインスレッドから動かしてください。");
        }

        void RequireIdle()
        {
            if (isPlaying) throw new InvalidOperationException("ほかのクリップを再生しています。止めてから頼んでください。");
        }

        /// <summary>クリップを、グラフを通して <see cref="Animator"/> につなぎ、グラフを動かし始める。</summary>
        /// <remarks>再生の位置は、<see cref="LoopAsync"/> が毎フレーム決めるので、クリップが自分で進まないよう、速さを 0 にする。</remarks>
        /// <param name="graph">つなぐ先のグラフ。</param>
        /// <param name="clip">再生するクリップ。</param>
        AnimationClipPlayable Connect(PlayableGraph graph, AnimationClip clip)
        {
            var playable = AnimationClipPlayable.Create(graph, clip);
            playable.SetSpeed(0d);
            // NOTE: 足の IK は既定で有効で、足の置き場所の曲線のないクリップでは、両足が 1 点に引かれる。
            playable.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(graph, GraphName, animator).SetSourcePlayable(playable);
            graph.Play();
            return playable;
        }

        /// <summary>取り消されるまで、フレームごとに再生の位置を進める。クリップの終わりを越えたら、頭に戻す。</summary>
        /// <remarks>クリップのくり返しの設定には頼らない。長さが 0 のクリップは、その姿勢のままにする。</remarks>
        /// <param name="playable">再生の位置を決めるクリップ。</param>
        /// <param name="length">クリップの長さ（秒）。</param>
        /// <param name="cancellationToken">止める合図。</param>
        async UniTask LoopAsync(AnimationClipPlayable playable, float length, CancellationToken cancellationToken)
        {
            var elapsed = 0d;
            while (true)
            {
                playable.SetTime(length > 0f ? elapsed % length : 0d);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                if (animator == null) throw new OperationCanceledException();

                elapsed += Time.deltaTime;
            }
        }

        /// <summary>ヒューマノイドの骨の、ローカルの位置と向きの控え。</summary>
        sealed class Pose
        {
            readonly List<(Transform Bone, Vector3 Position, Quaternion Rotation)> bones =
                new List<(Transform Bone, Vector3 Position, Quaternion Rotation)>();

            /// <summary>今の姿勢を控える。</summary>
            /// <param name="animator">骨を持つ <see cref="Animator"/>。</param>
            internal static Pose Read(Animator animator)
            {
                var pose = new Pose();
                for (var bone = HumanBodyBones.Hips; bone < HumanBodyBones.LastBone; bone++)
                {
                    var transform = animator.GetBoneTransform(bone);
                    if (transform != null) pose.bones.Add((transform, transform.localPosition, transform.localRotation));
                }

                return pose;
            }

            /// <summary>控えた姿勢を、骨に書き戻す。消された骨は飛ばす。</summary>
            internal void Write()
            {
                foreach (var (bone, position, rotation) in bones)
                {
                    if (bone != null) bone.SetLocalPositionAndRotation(position, rotation);
                }
            }
        }
    }
}
