using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Characters.Tests.Player
{
    /// <summary>テスト用のヒューマノイドが、体のテストに使える形であることを確かめる。</summary>
    public sealed class TestHumanoidTests
    {
        /// <summary>アバターが有効で、ヒューマノイドである。</summary>
        [Test]
        public void Animator_AfterCreation_HasValidHumanAvatar()
        {
            using var humanoid = new TestHumanoid();

            Assert.That(humanoid.Animator.avatar.isValid, Is.True);
            Assert.That(humanoid.Animator.avatar.isHuman, Is.True);
            Assert.That(humanoid.Animator.isHuman, Is.True);
        }

        /// <summary>ヒューマノイドの骨を、<see cref="Animator"/> からたどれる。</summary>
        [Test]
        public void Animator_AfterCreation_FindsBones()
        {
            using var humanoid = new TestHumanoid();

            Assert.That(
                humanoid.Animator.GetBoneTransform(HumanBodyBones.RightHand),
                Is.SameAs(humanoid.Find(HumanBodyBones.RightHand)));
        }
    }
}
