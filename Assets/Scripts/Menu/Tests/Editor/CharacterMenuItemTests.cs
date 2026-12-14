using System;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Menu.Tests.Editor
{
    /// <summary>メニューに足せない項目を断ることを確かめる。</summary>
    public sealed class CharacterMenuItemTests
    {
        GameObject owner;
        CharacterMenu menu;

        /// <summary>テストごとに、項目のないメニューを作る。</summary>
        [SetUp]
        public void SetUp()
        {
            owner = new GameObject("Menu");
            menu = owner.AddComponent<CharacterMenu>();
        }

        /// <summary>メニューを取り除く。</summary>
        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(owner);
        }

        /// <summary>名前がないか、空白だけの項目は断る。</summary>
        /// <param name="label">項目の名前。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" 　\n")]
        public void AddItem_BlankLabel_IsRejected(string label)
        {
            Assert.That(() => menu.AddItem(label, () => { }), Throws.InstanceOf<ArgumentException>());
        }

        /// <summary>選ばれたときの処理がない項目は断る。</summary>
        [Test]
        public void AddItem_NoHandler_IsRejected()
        {
            Assert.That(() => menu.AddItem("A", null), Throws.ArgumentNullException);
        }
    }
}
