using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hmcs.Characters.Tests.Editor
{
    /// <summary>テストのための、腕を横に広げて立つ骨組み。VRM の代わりに使う。</summary>
    /// <remarks>骨の位置は、身長がおよそ 1.6 のときの、ルートから見た座標で持つ。左は x の負の側である。</remarks>
    internal sealed class Skeleton : IDisposable
    {
        static readonly (HumanBodyBones Bone, HumanBodyBones? Parent, Vector3 Position)[] Layout =
        {
            (HumanBodyBones.Hips, null, new Vector3(0f, 0.9f, 0f)),
            (HumanBodyBones.Spine, HumanBodyBones.Hips, new Vector3(0f, 1f, 0f)),
            (HumanBodyBones.Head, HumanBodyBones.Spine, new Vector3(0f, 1.4f, 0f)),
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.Spine, new Vector3(-0.15f, 1.3f, 0f)),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftUpperArm, new Vector3(-0.4f, 1.3f, 0f)),
            (HumanBodyBones.LeftHand, HumanBodyBones.LeftLowerArm, new Vector3(-0.62f, 1.3f, 0f)),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.Spine, new Vector3(0.15f, 1.3f, 0f)),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightUpperArm, new Vector3(0.4f, 1.3f, 0f)),
            (HumanBodyBones.RightHand, HumanBodyBones.RightLowerArm, new Vector3(0.62f, 1.3f, 0f)),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.Hips, new Vector3(-0.09f, 0.88f, 0f)),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftUpperLeg, new Vector3(-0.09f, 0.48f, 0f)),
            (HumanBodyBones.LeftFoot, HumanBodyBones.LeftLowerLeg, new Vector3(-0.09f, 0.08f, 0f)),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.Hips, new Vector3(0.09f, 0.88f, 0f)),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightUpperLeg, new Vector3(0.09f, 0.48f, 0f)),
            (HumanBodyBones.RightFoot, HumanBodyBones.RightLowerLeg, new Vector3(0.09f, 0.08f, 0f))
        };

        readonly Dictionary<HumanBodyBones, Transform> bones = new Dictionary<HumanBodyBones, Transform>();
        readonly float size;

        /// <summary>骨組みを作る。</summary>
        /// <param name="size">大きさ。1 で、身長がおよそ 1.6 になる。</param>
        /// <param name="boneRotation">どの骨にも付けておく向き。骨の向きがモデルごとに違うことを表す。</param>
        internal Skeleton(float size = 1f, Quaternion? boneRotation = null)
        {
            this.size = size;
            Root = new GameObject("Skeleton").transform;
            foreach (var (bone, parent, position) in Layout)
            {
                var transform = new GameObject(bone.ToString()).transform;
                transform.SetParent(parent.HasValue ? bones[parent.Value] : Root);
                transform.SetPositionAndRotation(position * size, boneRotation ?? Quaternion.identity);
                bones.Add(bone, transform);
            }
        }

        /// <summary>骨組みのルート。</summary>
        internal Transform Root { get; }

        /// <summary>骨を取り除き、見つからないようにする。</summary>
        /// <param name="bone">取り除く骨。</param>
        internal void Forget(HumanBodyBones bone)
        {
            bones.Remove(bone);
        }

        /// <summary>骨を探す。</summary>
        /// <param name="bone">探す骨。</param>
        /// <returns>見つかった骨。なければ null。</returns>
        internal Transform Find(HumanBodyBones bone)
        {
            return bones.TryGetValue(bone, out var transform) ? transform : null;
        }

        /// <summary>正面から奥へ向けたレイが、この骨組みの当たり判定に当たるか。</summary>
        /// <param name="x">ルートから見た左右の位置。大きさが 1 のときの座標で渡す。</param>
        /// <param name="y">ルートから見た高さ。大きさが 1 のときの座標で渡す。</param>
        internal bool IsHitAt(float x, float y)
        {
            Physics.SyncTransforms();
            var origin = new Vector3(x, y, -5f) * size;
            return Physics.Raycast(origin, Vector3.forward, out var hit, 10f * size, ~0, QueryTriggerInteraction.Collide)
                && hit.transform.IsChildOf(Root);
        }

        /// <summary>骨組みを、付けた当たり判定ごと取り除く。</summary>
        public void Dispose()
        {
            UnityEngine.Object.DestroyImmediate(Root.gameObject);
        }
    }
}
