using System;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>ビルドの前に、宣言の間違いを、文で知らせることを確かめる。</summary>
    public sealed class ModBuilderProblemsTests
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

        /// <summary>間違いのない宣言には、何も知らせない。</summary>
        [Test]
        public void FindProblems_ValidMod_IsEmpty()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());

            Assert.That(ModBuilder.FindProblems(mod), Is.Empty);
        }

        /// <summary>識別子が決まりに合わないことを、その識別子と一緒に知らせる。</summary>
        [Test]
        public void FindProblems_IdAgainstRule_NamesId()
        {
            var mod = project.CreateMod("Sample", "My Mod", ModProject.ExistingAssembly());

            var problems = ModBuilder.FindProblems(mod);

            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain("My Mod"));
        }

        /// <summary>アセンブリの並びに、何も選んでいない欄があることを知らせる。</summary>
        [Test]
        public void FindProblems_EmptyAssemblySlot_SaysSlotIsEmpty()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly(), null);

            var problems = ModBuilder.FindProblems(mod);

            Assert.That(problems, Has.Count.EqualTo(1));
            Assert.That(problems[0], Does.Contain("何も選んでいない欄"));
        }

        /// <summary>間違いが 2 つあれば、2 つとも知らせる。</summary>
        [Test]
        public void FindProblems_IdAndSlotBothWrong_ReportsBoth()
        {
            var mod = project.CreateMod("Sample", "My Mod", new UnityEditorInternal.AssemblyDefinitionAsset[] { null });

            Assert.That(ModBuilder.FindProblems(mod), Has.Count.EqualTo(2));
        }

        /// <summary>アセットとして保存していない宣言には、保存するよう知らせる。</summary>
        [Test]
        public void FindProblems_ModNotSavedAsAsset_SaysToSave()
        {
            var mod = ScriptableObject.CreateInstance<ModDefinition>();
            try
            {
                Assert.That(ModBuilder.FindProblems(mod), Has.Some.Contains("アセットとして保存"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(mod);
            }
        }

        /// <summary>宣言を渡さなければ、断る。</summary>
        [Test]
        public void FindProblems_NoMod_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => ModBuilder.FindProblems(null));
        }
    }
}
