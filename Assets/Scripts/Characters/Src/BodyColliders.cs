using System;
using System.Collections.Generic;
using UnityEngine;

namespace Hmcs.Characters
{
    /// <summary>キャラクターの体を覆う、クリックを受けるための当たり判定。骨に沿ったカプセルと球で、頭、胴、手足を覆う。</summary>
    /// <remarks>
    /// 骨の子として付けるので、骨が動けば付いていく。髪や服など、骨の形からはみ出す部分は覆わない。
    /// トリガーなので、物理で動くものを押し返さない。
    /// </remarks>
    public sealed class BodyColliders
    {
        const float HeadCenter = 0.08f;
        const float HeadRadius = 0.1f;
        const float TorsoRadius = 0.09f;
        const float HandLength = 0.1f;
        const float HandRadius = 0.04f;
        const float FootDrop = 0.04f;
        const float FootRadius = 0.055f;

        static readonly (HumanBodyBones From, HumanBodyBones To, float Radius)[] Limbs =
        {
            (HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, 0.035f),
            (HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, 0.03f),
            (HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, 0.055f),
            (HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, 0.045f),
            (HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, 0.035f),
            (HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, 0.03f),
            (HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, 0.055f),
            (HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, 0.045f)
        };

        static readonly HumanBodyBones[] RequiredBones =
        {
            HumanBodyBones.Head, HumanBodyBones.Spine, HumanBodyBones.Hips,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot
        };

        readonly IReadOnlyDictionary<HumanBodyBones, Transform> bones;
        readonly Vector3 up;
        readonly float height;

        BodyColliders(Vector3 up, IReadOnlyDictionary<HumanBodyBones, Transform> bones)
        {
            this.up = up;
            this.bones = bones;
            height = Vector3.Dot(bones[HumanBodyBones.Head].position - bones[HumanBodyBones.LeftFoot].position, up);
            Trunk = Array.AsReadOnly(new[] { CoverHead(), CoverTorso() });
            CoverLimbs();
            CoverHand(HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            CoverHand(HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            CoverFoot(HumanBodyBones.LeftFoot);
            CoverFoot(HumanBodyBones.RightFoot);
        }

        /// <summary>頭と胴の当たり判定。手足は入らない。</summary>
        public IReadOnlyList<Collider> Trunk { get; }

        /// <summary>体に当たり判定を付ける。大きさは、頭の骨から足の骨までの高さに合わせて決める。</summary>
        /// <remarks>読み込んだ直後の、まっすぐ立った姿勢のときに、1 体に 1 回だけ呼ぶ。</remarks>
        /// <param name="root">キャラクターのルート。この上の向きを、体の上とみなす。</param>
        /// <param name="findBone">骨を探す関数。見つからなければ null を返す。</param>
        /// <exception cref="ArgumentException">頭、胴、手足のどれかの骨が見つからない。このとき、何も付けない。</exception>
        public static BodyColliders Attach(Transform root, Func<HumanBodyBones, Transform> findBone)
        {
            if (root == null) throw new ArgumentNullException(nameof(root));
            if (findBone == null) throw new ArgumentNullException(nameof(findBone));

            return new BodyColliders(root.up, FindRequiredBones(findBone));
        }

        static Dictionary<HumanBodyBones, Transform> FindRequiredBones(Func<HumanBodyBones, Transform> findBone)
        {
            var found = new Dictionary<HumanBodyBones, Transform>();
            foreach (var bone in RequiredBones)
            {
                var transform = findBone(bone);
                if (transform == null) throw new ArgumentException($"当たり判定に要る骨 {bone} が見つかりません。", nameof(findBone));

                found.Add(bone, transform);
            }

            return found;
        }

        Collider CoverHead()
        {
            var head = bones[HumanBodyBones.Head];
            return AddSphere(head, head.position + up * (HeadCenter * height), HeadRadius);
        }

        Collider CoverTorso()
        {
            return AddCapsule(
                bones[HumanBodyBones.Spine],
                bones[HumanBodyBones.Hips].position,
                bones[HumanBodyBones.Head].position,
                TorsoRadius);
        }

        void CoverLimbs()
        {
            foreach (var (from, to, radius) in Limbs)
            {
                AddCapsule(bones[from], bones[from].position, bones[to].position, radius);
            }
        }

        void CoverHand(HumanBodyBones lowerArm, HumanBodyBones hand)
        {
            var wrist = bones[hand].position;
            var toFingers = (wrist - bones[lowerArm].position).normalized;
            AddCapsule(bones[hand], wrist, wrist + toFingers * (HandLength * height), HandRadius);
        }

        void CoverFoot(HumanBodyBones foot)
        {
            AddSphere(bones[foot], bones[foot].position - up * (FootDrop * height), FootRadius);
        }

        Collider AddSphere(Transform bone, Vector3 center, float radiusRatio)
        {
            var sphere = AddPart<SphereCollider>(bone, center, Quaternion.identity);
            sphere.radius = radiusRatio * height;
            return sphere;
        }

        Collider AddCapsule(Transform bone, Vector3 from, Vector3 to, float radiusRatio)
        {
            var axis = to - from;
            var capsule = AddPart<CapsuleCollider>(bone, (from + to) / 2f, Quaternion.FromToRotation(Vector3.up, axis));
            capsule.radius = radiusRatio * height;
            capsule.height = axis.magnitude + capsule.radius * 2f;
            return capsule;
        }

        static T AddPart<T>(Transform bone, Vector3 position, Quaternion rotation) where T : Collider
        {
            var part = new GameObject($"{bone.name} Collider");
            part.transform.SetPositionAndRotation(position, rotation);
            part.transform.SetParent(bone);
            var collider = part.AddComponent<T>();
            collider.isTrigger = true;
            return collider;
        }
    }
}
