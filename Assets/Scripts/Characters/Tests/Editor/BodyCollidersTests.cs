using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Characters.Tests.Editor
{
    /// <summary>体の当たり判定が、頭、胴、手足を覆い、骨に付いていくことを確かめる。</summary>
    public sealed class BodyCollidersTests
    {
        Skeleton skeleton;

        /// <summary>テストで作った骨組みを取り除く。</summary>
        [TearDown]
        public void TearDown()
        {
            skeleton?.Dispose();
            skeleton = null;
        }

        /// <summary>頭、胴、腕、手、脚、足のどこに向けたレイも、体に当たる。</summary>
        /// <param name="x">左右の位置。</param>
        /// <param name="y">高さ。</param>
        [TestCase(0f, 1.5f, TestName = "Attach_Head_IsHit")]
        [TestCase(0f, 1.1f, TestName = "Attach_Torso_IsHit")]
        [TestCase(-0.28f, 1.3f, TestName = "Attach_LeftUpperArm_IsHit")]
        [TestCase(-0.5f, 1.3f, TestName = "Attach_LeftLowerArm_IsHit")]
        [TestCase(-0.65f, 1.3f, TestName = "Attach_LeftHand_IsHit")]
        [TestCase(-0.75f, 1.3f, TestName = "Attach_LeftFingers_IsHit")]
        [TestCase(0.28f, 1.3f, TestName = "Attach_RightUpperArm_IsHit")]
        [TestCase(0.5f, 1.3f, TestName = "Attach_RightLowerArm_IsHit")]
        [TestCase(0.65f, 1.3f, TestName = "Attach_RightHand_IsHit")]
        [TestCase(0.75f, 1.3f, TestName = "Attach_RightFingers_IsHit")]
        [TestCase(-0.1f, 0.7f, TestName = "Attach_LeftUpperLeg_IsHit")]
        [TestCase(-0.1f, 0.3f, TestName = "Attach_LeftLowerLeg_IsHit")]
        [TestCase(-0.1f, 0.05f, TestName = "Attach_LeftFoot_IsHit")]
        [TestCase(-0.09f, 0f, TestName = "Attach_LeftSole_IsHit")]
        [TestCase(0.1f, 0.7f, TestName = "Attach_RightUpperLeg_IsHit")]
        [TestCase(0.1f, 0.3f, TestName = "Attach_RightLowerLeg_IsHit")]
        [TestCase(0.1f, 0.05f, TestName = "Attach_RightFoot_IsHit")]
        [TestCase(0.09f, 0f, TestName = "Attach_RightSole_IsHit")]
        public void Attach_BodyPart_IsHit(float x, float y)
        {
            skeleton = new Skeleton();
            BodyColliders.Attach(skeleton.Root, skeleton.Find);

            Assert.That(skeleton.IsHitAt(x, y), Is.True);
        }

        /// <summary>体から離れた所と、腕と脚の間の何もない所に向けたレイは、当たらない。</summary>
        /// <param name="x">左右の位置。</param>
        /// <param name="y">高さ。</param>
        [TestCase(0f, 2f, TestName = "Attach_AboveHead_IsNotHit")]
        [TestCase(1f, 1.3f, TestName = "Attach_BeyondHand_IsNotHit")]
        [TestCase(0.4f, 1f, TestName = "Attach_BelowArm_IsNotHit")]
        [TestCase(0f, 0.3f, TestName = "Attach_BetweenLegs_IsNotHit")]
        public void Attach_EmptySpace_IsNotHit(float x, float y)
        {
            skeleton = new Skeleton();
            BodyColliders.Attach(skeleton.Root, skeleton.Find);

            Assert.That(skeleton.IsHitAt(x, y), Is.False);
        }

        /// <summary>腕を下ろしたら、下ろした先で当たり、元の場所では当たらない。</summary>
        [Test]
        public void Attach_ArmLowered_FollowsBone()
        {
            skeleton = new Skeleton();
            BodyColliders.Attach(skeleton.Root, skeleton.Find);

            skeleton.Find(HumanBodyBones.RightUpperArm).rotation = Quaternion.Euler(0f, 0f, -90f);

            Assert.That(skeleton.IsHitAt(0.15f, 0.95f), Is.True);
            Assert.That(skeleton.IsHitAt(0.5f, 1.3f), Is.False);
        }

        /// <summary>上体を横に倒したら、胴の当たり判定も倒れる。</summary>
        [Test]
        public void Attach_SpineBent_TorsoFollows()
        {
            skeleton = new Skeleton();
            BodyColliders.Attach(skeleton.Root, skeleton.Find);

            skeleton.Find(HumanBodyBones.Spine).rotation = Quaternion.Euler(0f, 0f, -90f);

            Assert.That(skeleton.IsHitAt(0.2f, 1f), Is.True);
            Assert.That(skeleton.IsHitAt(0f, 1.3f), Is.False);
        }

        /// <summary>骨の向きがどうであっても、次の骨へ向かって体を覆う。</summary>
        [Test]
        public void Attach_BonesTurned_CoversSamePlaces()
        {
            skeleton = new Skeleton(boneRotation: Quaternion.Euler(30f, 70f, 110f));
            BodyColliders.Attach(skeleton.Root, skeleton.Find);

            Assert.That(skeleton.IsHitAt(0f, 1.1f), Is.True);
            Assert.That(skeleton.IsHitAt(-0.5f, 1.3f), Is.True);
            Assert.That(skeleton.IsHitAt(0.1f, 0.3f), Is.True);
            Assert.That(skeleton.IsHitAt(0.4f, 1f), Is.False);
        }

        /// <summary>モデルの大きさが違っても、体に合った大きさになる。</summary>
        /// <param name="size">骨組みの大きさ。</param>
        [TestCase(0.3f)]
        [TestCase(3f)]
        public void Attach_OtherSize_ScalesWithBody(float size)
        {
            skeleton = new Skeleton(size);
            BodyColliders.Attach(skeleton.Root, skeleton.Find);

            Assert.That(skeleton.IsHitAt(0f, 1.5f), Is.True);
            Assert.That(skeleton.IsHitAt(0.5f, 1.3f), Is.True);
            Assert.That(skeleton.IsHitAt(0f, 2f), Is.False);
            Assert.That(skeleton.IsHitAt(0.4f, 1f), Is.False);
        }

        /// <summary>頭と胴の当たり判定は 2 つで、腕と脚には広がらない。</summary>
        [Test]
        public void Trunk_AfterAttach_IsHeadAndTorso()
        {
            skeleton = new Skeleton();

            var trunk = BodyColliders.Attach(skeleton.Root, skeleton.Find).Trunk;
            Physics.SyncTransforms();

            Assert.That(trunk, Has.Count.EqualTo(2));
            Assert.That(trunk.Max(part => part.bounds.max.y), Is.InRange(1.5f, 1.75f));
            Assert.That(trunk.Max(part => part.bounds.max.x), Is.LessThan(0.2f));
            Assert.That(trunk.Min(part => part.bounds.min.y), Is.GreaterThan(0.7f));
        }

        /// <summary>当たり判定は、物理で動くものを押し返さない。</summary>
        [Test]
        public void Attach_Colliders_AreTriggers()
        {
            skeleton = new Skeleton();
            BodyColliders.Attach(skeleton.Root, skeleton.Find);

            var colliders = skeleton.Root.GetComponentsInChildren<Collider>();

            Assert.That(colliders, Is.Not.Empty);
            Assert.That(colliders, Has.All.Property(nameof(Collider.isTrigger)).True);
        }

        /// <summary>要る骨がないときは断り、途中まで付けたものを残さない。</summary>
        [Test]
        public void Attach_MissingBone_IsRejected()
        {
            skeleton = new Skeleton();
            skeleton.Forget(HumanBodyBones.RightFoot);

            Assert.That(
                () => BodyColliders.Attach(skeleton.Root, skeleton.Find),
                Throws.ArgumentException.With.Message.Contains(nameof(HumanBodyBones.RightFoot)));
            Assert.That(skeleton.Root.GetComponentsInChildren<Collider>(), Is.Empty);
        }

        /// <summary>ルートか、骨を探す関数がないときは断る。</summary>
        [Test]
        public void Attach_Null_IsRejected()
        {
            skeleton = new Skeleton();

            Assert.That(() => BodyColliders.Attach(null, skeleton.Find), Throws.ArgumentNullException);
            Assert.That(() => BodyColliders.Attach(skeleton.Root, null), Throws.ArgumentNullException);
        }
    }
}
