using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hmcs.Characters.Tests.Player
{
    /// <summary>テストのための、腕を横に広げて立つヒューマノイド。VRM の代わりに使う。</summary>
    /// <remarks>
    /// ヒューマノイドに要る 15 本の骨だけを持つ。骨の位置は、身長がおよそ 1.6 のときの、ルートから見た座標で持つ。
    /// 左は x の負の側である。プレイヤーの中でも作れる。
    /// </remarks>
    internal sealed class TestHumanoid : IDisposable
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
        readonly Avatar avatar;

        /// <summary>骨を並べ、ヒューマノイドのアバターを付けた <see cref="UnityEngine.Animator"/> を作る。</summary>
        internal TestHumanoid()
        {
            var root = new GameObject("TestHumanoid").transform;
            foreach (var (bone, parent, position) in Layout)
            {
                var transform = new GameObject(bone.ToString()).transform;
                transform.SetParent(parent.HasValue ? bones[parent.Value] : root);
                transform.SetPositionAndRotation(position, Quaternion.identity);
                bones.Add(bone, transform);
            }

            avatar = AvatarBuilder.BuildHumanAvatar(root.gameObject, Describe(root));
            Animator = root.gameObject.AddComponent<Animator>();
            Animator.avatar = avatar;
        }

        /// <summary>ヒューマノイドのアバターを持つ <see cref="UnityEngine.Animator"/>。ルートに付いている。</summary>
        internal Animator Animator { get; }

        /// <summary>骨を探す。</summary>
        /// <param name="bone">探す骨。</param>
        /// <returns>見つかった骨。15 本のほかは null。</returns>
        internal Transform Find(HumanBodyBones bone)
        {
            return bones.TryGetValue(bone, out var transform) ? transform : null;
        }

        /// <summary>今の姿勢を読む。骨ごとの、ローカルの位置と向きを、決まった順に並べて返す。</summary>
        internal (Vector3 Position, Quaternion Rotation)[] ReadPose()
        {
            return Layout.Select(part => (bones[part.Bone].localPosition, bones[part.Bone].localRotation)).ToArray();
        }

        /// <summary>ヒューマノイドを、アバターごと取り除く。</summary>
        public void Dispose()
        {
            if (Animator != null) Object.Destroy(Animator.gameObject);
            Object.Destroy(avatar);
        }

        HumanDescription Describe(Transform root)
        {
            return new HumanDescription
            {
                human = Layout.Select(part => DescribeHumanBone(part.Bone)).ToArray(),
                skeleton = bones.Values.Prepend(root).Select(DescribeSkeletonBone).ToArray(),
                upperArmTwist = 0.5f,
                lowerArmTwist = 0.5f,
                upperLegTwist = 0.5f,
                lowerLegTwist = 0.5f,
                armStretch = 0.05f,
                legStretch = 0.05f
            };
        }

        static HumanBone DescribeHumanBone(HumanBodyBones bone)
        {
            return new HumanBone
            {
                boneName = bone.ToString(),
                humanName = HumanTrait.BoneName[(int)bone],
                limit = new HumanLimit { useDefaultValues = true }
            };
        }

        static SkeletonBone DescribeSkeletonBone(Transform bone)
        {
            return new SkeletonBone
            {
                name = bone.name,
                position = bone.localPosition,
                rotation = bone.localRotation,
                scale = bone.localScale
            };
        }
    }
}
