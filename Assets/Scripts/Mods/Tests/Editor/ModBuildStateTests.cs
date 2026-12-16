using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>インスペクターと一覧が出す、宣言の状態（間違い、行動の数、ビルドできるかどうか）を確かめる。</summary>
    public sealed class ModBuildStateTests
    {
        ModProject project;

        /// <summary>テストごとに、一時のフォルダーを用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            project = new ModProject();
        }

        /// <summary>一時のフォルダーを消す。</summary>
        [TearDown]
        public void TearDown()
        {
            project.Dispose();
        }

        /// <summary>間違いのない MOD は、入る行動のアセットの数を知らせ、ビルドできる。</summary>
        [Test]
        public void Of_ValidModWithTwoActions_TellsCountAndCanBuild()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());
            project.CreateAction("Sample/eat");
            project.CreateAction("Sample/Actions/walk");

            var state = ModBuildState.Of(mod);

            Assert.That(state.Level, Is.EqualTo(MessageType.Info));
            Assert.That(state.Message, Does.Contain("2 個"));
            Assert.That(state.CanBuild, Is.True);
        }

        /// <summary>識別子が決まりに合わない MOD は、それをエラーとして知らせ、ビルドできない。</summary>
        [Test]
        public void Of_IdAgainstRule_IsErrorAndCannotBuild()
        {
            var mod = project.CreateMod("Sample", "My Mod", ModProject.ExistingAssembly());
            project.CreateAction("Sample/eat");

            var state = ModBuildState.Of(mod);

            Assert.That(state.Level, Is.EqualTo(MessageType.Error));
            Assert.That(state.Message, Does.Contain("My Mod"));
            Assert.That(state.CanBuild, Is.False);
        }

        /// <summary>アセンブリの欄が空いている MOD は、それをエラーとして知らせ、ビルドできない。</summary>
        [Test]
        public void Of_EmptyAssemblySlot_IsErrorAndCannotBuild()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly(), null);

            var state = ModBuildState.Of(mod);

            Assert.That(state.Level, Is.EqualTo(MessageType.Error));
            Assert.That(state.Message, Does.Contain("何も選んでいない欄"));
            Assert.That(state.CanBuild, Is.False);
        }

        /// <summary>間違いが 2 つあれば、2 つとも文に入れる。</summary>
        [Test]
        public void Of_TwoProblems_TellsBoth()
        {
            var mod = project.CreateMod("Sample", "My Mod", new UnityEditorInternal.AssemblyDefinitionAsset[] { null });

            var state = ModBuildState.Of(mod);

            Assert.That(state.Message, Does.Contain("My Mod").And.Contain("何も選んでいない欄"));
        }

        /// <summary>行動のアセットが 1 つもない MOD は、注意として知らせるが、ビルドはできる。</summary>
        [Test]
        public void Of_NoActions_IsWarningButCanBuild()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());

            var state = ModBuildState.Of(mod);

            Assert.That(state.Level, Is.EqualTo(MessageType.Warning));
            Assert.That(state.CanBuild, Is.True);
        }
    }
}
