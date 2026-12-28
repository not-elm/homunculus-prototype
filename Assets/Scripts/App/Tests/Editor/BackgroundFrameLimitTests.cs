using NUnit.Framework;
using UnityEngine;

namespace Hmcs.App.Tests.Editor
{
    /// <summary>アプリが後ろにある間だけ、画面を描く回数を抑えることを確かめる。</summary>
    public sealed class BackgroundFrameLimitTests
    {
        int originalFrameRate;
        BackgroundFrameLimit limit;

        /// <summary>今の描く回数を覚えて、抑える部品を作る。</summary>
        [SetUp]
        public void SetUp()
        {
            originalFrameRate = Application.targetFrameRate;
            limit = new BackgroundFrameLimit();
        }

        /// <summary>描く回数を、テストの前に戻す。</summary>
        [TearDown]
        public void TearDown()
        {
            limit.Dispose();
            Application.targetFrameRate = originalFrameRate;
        }

        /// <summary>前、後ろ、前と切り替えると、後ろにある間だけ 30 回になり、前に戻ると、元の回数に戻る。</summary>
        /// <param name="front">前にある間の、描く回数の決まり。-1 は、上限なしである。</param>
        [TestCase(-1)]
        [TestCase(60)]
        public void UseFocus_BackAndFront_LimitsOnlyInBack(int front)
        {
            Application.targetFrameRate = front;

            limit.UseFocus(true);
            Assert.That(Application.targetFrameRate, Is.EqualTo(front));

            limit.UseFocus(false);
            Assert.That(Application.targetFrameRate, Is.EqualTo(30));

            limit.UseFocus(true);
            Assert.That(Application.targetFrameRate, Is.EqualTo(front));
        }

        /// <summary>後ろにあるという知らせが続けて届いても、前に戻ると、元の回数に戻る。</summary>
        [Test]
        public void UseFocus_BackTwice_RestoresOriginal()
        {
            Application.targetFrameRate = 120;

            limit.UseFocus(false);
            limit.UseFocus(false);
            limit.UseFocus(true);

            Assert.That(Application.targetFrameRate, Is.EqualTo(120));
        }

        /// <summary>前にある間の決まりが、もう 30 回より少なければ、後ろにある間も増やさない。</summary>
        [Test]
        public void UseFocus_AlreadyLower_KeepsLower()
        {
            Application.targetFrameRate = 15;

            limit.UseFocus(false);

            Assert.That(Application.targetFrameRate, Is.EqualTo(15));
        }

        /// <summary>後ろにある間に片付けると、元の回数に戻る。</summary>
        [Test]
        public void Dispose_InBack_RestoresOriginal()
        {
            Application.targetFrameRate = -1;
            limit.UseFocus(false);

            limit.Dispose();

            Assert.That(Application.targetFrameRate, Is.EqualTo(-1));
        }
    }
}
