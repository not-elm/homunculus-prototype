using System;
using System.Linq;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>決まりに合わない行動、同じ識別子の 2 つ目、間違った頼みを、登録簿が断ることを確かめる。</summary>
    public sealed class ActionRegistryRefusalTests
    {
        ActionSandbox sandbox;

        /// <summary>テストごとに、空の登録簿を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new ActionSandbox();
        }

        /// <summary>作った行動を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox.Dispose();
        }

        /// <summary>識別子が空の行動は断り、一覧を変えない。</summary>
        [Test]
        public void Register_EmptyId_IsRefused()
        {
            var error = Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(sandbox.Create("")));

            Assert.That(error.ParamName, Is.EqualTo("action"));
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>値を入れていないアセットは断る。</summary>
        [Test]
        public void Register_UnfilledAsset_IsRefused()
        {
            var unfilled = ScriptableObject.CreateInstance<FakeAction>();

            try
            {
                Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(unfilled));
                Assert.That(sandbox.Registry.All, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(unfilled);
            }
        }

        /// <summary>使えない文字のある識別子と、記号で始まる識別子は断る。</summary>
        /// <param name="id">決まりに合わない識別子。</param>
        [TestCase("Stretch")]
        [TestCase("stretch now")]
        [TestCase("ストレッチ")]
        [TestCase("-stretch")]
        [TestCase(".stretch")]
        [TestCase("stretch\n")]
        [TestCase("ｓｔｒｅｔｃｈ")]
        public void Register_IdAgainstRule_IsRefused(string id)
        {
            var error = Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(sandbox.Create(id)));

            Assert.That(error.ParamName, Is.EqualTo("action"));
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>65 文字の識別子は断る。</summary>
        [Test]
        public void Register_IdOf65Characters_IsRefused()
        {
            var action = sandbox.Create(new string('a', 65));

            Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(action));
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>説明が空か空白だけの行動は断り、一覧を変えない。</summary>
        /// <param name="description">空か空白だけの説明。</param>
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\n\t")]
        [TestCase("　")]
        public void Register_BlankDescription_IsRefused(string description)
        {
            var action = sandbox.Create("stretch", description);

            var error = Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(action));

            Assert.That(error.ParamName, Is.EqualTo("action"));
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>表示名が空か空白だけの行動は断り、一覧を変えない。</summary>
        /// <param name="displayName">空か空白だけの表示名。</param>
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\n\t")]
        [TestCase("　")]
        public void Register_BlankDisplayName_IsRefused(string displayName)
        {
            var action = sandbox.Create("stretch", "立ち上がって、体を伸ばす。", displayName);

            var error = Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(action));

            Assert.That(error.ParamName, Is.EqualTo("action"));
            Assert.That(error.Message, Does.Contain("stretch").And.Contain("表示名"));
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>同じ識別子の 2 つ目は断り、1 つ目を残す。</summary>
        [Test]
        public void Register_SameIdTwice_KeepsFirst()
        {
            var first = sandbox.Create("sleep", "ベッドで眠る。");
            var second = sandbox.Create("sleep", "床で眠る。");
            sandbox.Registry.Register(first);

            Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(second));

            sandbox.Registry.TryFind("sleep", out var found);
            Assert.That(found, Is.SameAs(first));
            Assert.That(sandbox.Registry.All.Single(), Is.SameAs(first));
        }

        /// <summary>同じ行動を 2 回登録しても、1 つしか入らない。</summary>
        [Test]
        public void Register_SameActionTwice_IsRefused()
        {
            var action = sandbox.Create("sleep");
            sandbox.Registry.Register(action);

            Assert.Throws<ArgumentException>(() => sandbox.Registry.Register(action));

            Assert.That(sandbox.Registry.All, Has.Count.EqualTo(1));
        }

        /// <summary>行動を渡さない登録は断る。</summary>
        [Test]
        public void Register_NoAction_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => sandbox.Registry.Register(null));
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>破棄したアセットの登録は、行動がないものとして断る。</summary>
        [Test]
        public void Register_DestroyedAsset_IsRefused()
        {
            var action = sandbox.Create("stretch");
            Object.DestroyImmediate(action);

            Assert.Throws<ArgumentNullException>(() => sandbox.Registry.Register(action));
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>メインスレッドの外からは、どのメンバーも使えない。</summary>
        [Test]
        public async Task AnyMember_OutsideMainThread_IsRefused()
        {
            var action = sandbox.Create("stretch");
            var registry = sandbox.Registry;

            await UniTask.RunOnThreadPool(() =>
            {
                Assert.Throws<InvalidOperationException>(() => registry.Register(action));
                Assert.Throws<InvalidOperationException>(() => registry.TryFind("stretch", out _));
                Assert.Throws<InvalidOperationException>(() => _ = registry.All);
            });

            Assert.That(registry.All, Is.Empty);
        }
    }
}
