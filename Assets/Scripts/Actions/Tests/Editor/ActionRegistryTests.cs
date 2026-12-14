using System.Linq;
using NUnit.Framework;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>行動を登録し、識別子で探し、登録した順に一覧できることを確かめる。</summary>
    public sealed class ActionRegistryTests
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

        /// <summary>登録した行動が、識別子で見つかる。</summary>
        [Test]
        public void TryFind_RegisteredId_FindsAction()
        {
            var stretch = sandbox.Create("stretch");
            sandbox.Registry.Register(stretch);

            var found = sandbox.Registry.TryFind("stretch", out var action);

            Assert.That(found, Is.True);
            Assert.That(action, Is.SameAs(stretch));
        }

        /// <summary>登録のない識別子は、エラーにならず、見つからないと分かる。</summary>
        /// <param name="id">登録のない識別子。</param>
        [TestCase("read")]
        [TestCase("STRETCH")]
        [TestCase("")]
        [TestCase(null)]
        public void TryFind_UnknownId_ReturnsFalse(string id)
        {
            sandbox.Registry.Register(sandbox.Create("stretch"));

            var found = sandbox.Registry.TryFind(id, out var action);

            Assert.That(found, Is.False);
            Assert.That(action, Is.Null);
        }

        /// <summary>一覧は、登録した順に並ぶ。</summary>
        [Test]
        public void All_AfterRegistering_KeepsOrder()
        {
            sandbox.Registry.Register(sandbox.Create("sleep"));
            sandbox.Registry.Register(sandbox.Create("stretch"));
            sandbox.Registry.Register(sandbox.Create("read"));

            Assert.That(sandbox.Registry.All.Select(action => action.Id), Is.EqualTo(new[] { "sleep", "stretch", "read" }));
        }

        /// <summary>何も登録していない一覧は、空である。</summary>
        [Test]
        public void All_NothingRegistered_IsEmpty()
        {
            Assert.That(sandbox.Registry.All, Is.Empty);
        }

        /// <summary>決まりに合う識別子は、記号や数字を含んでいても登録できる。</summary>
        /// <param name="id">決まりに合う識別子。</param>
        [TestCase("a.b_c-1")]
        [TestCase("7")]
        [TestCase("a")]
        public void Register_AllowedId_IsAccepted(string id)
        {
            sandbox.Registry.Register(sandbox.Create(id));

            Assert.That(sandbox.Registry.TryFind(id, out _), Is.True);
        }

        /// <summary>64 文字の識別子は登録できる。</summary>
        [Test]
        public void Register_IdOf64Characters_IsAccepted()
        {
            var id = new string('a', 64);

            sandbox.Registry.Register(sandbox.Create(id));

            Assert.That(sandbox.Registry.TryFind(id, out _), Is.True);
        }
    }
}
