using System;
using System.IO;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>決まりに合わない MOD のビルドを、出力先に何も残さずに断ることを確かめる。</summary>
    /// <remarks>どれも、スクリプトをコンパイルする前に断られる。</remarks>
    public sealed class ModBuilderRefusalTests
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

        /// <summary>識別子が決まりに合わない MOD は、識別子が分かるエラーで断り、出力先にフォルダーを作らない。</summary>
        [Test]
        public void Build_IdAgainstRule_IsRefusedAndLeavesNothing()
        {
            var mod = project.CreateMod("Sample", "My Mod", ModProject.ExistingAssembly());

            var error = Assert.Throws<ArgumentException>(
                () => ModBuilder.Build(mod, project.OutputRoot, BuildTarget.StandaloneWindows64));

            Assert.That(error.Message, Does.Contain("My Mod"));
            Assert.That(Directory.Exists(Path.Combine(project.OutputRoot, "My Mod")), Is.False);
        }

        /// <summary>アセンブリの並びに、何も選んでいない欄がある MOD は断り、出力先に成果物を作らない。</summary>
        [Test]
        public void Build_EmptyAssemblySlot_IsRefusedAndLeavesNothing()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly(), null);

            Assert.Throws<ArgumentException>(() => ModBuilder.Build(mod, project.OutputRoot, BuildTarget.StandaloneWindows64));

            Assert.That(Directory.Exists(Path.Combine(project.OutputRoot, "sample")), Is.False);
        }

        /// <summary>断ったとき、前にビルドした成果物は、そのまま残る。</summary>
        [Test]
        public void Build_Refused_KeepsEarlierOutput()
        {
            var mod = project.CreateMod("Sample", "sample", new UnityEditorInternal.AssemblyDefinitionAsset[] { null });
            var earlier = project.PlaceEarlierOutput("sample");

            Assert.Throws<ArgumentException>(() => ModBuilder.Build(mod, project.OutputRoot, BuildTarget.StandaloneWindows64));

            Assert.That(File.ReadAllText(earlier), Is.EqualTo("earlier"));
        }

        /// <summary>Windows でも macOS でもない OS 向けには、ビルドしない。</summary>
        [Test]
        public void Build_UnsupportedTarget_IsRefused()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());

            Assert.Throws<ArgumentException>(() => ModBuilder.Build(mod, project.OutputRoot, BuildTarget.Android));

            Assert.That(Directory.Exists(Path.Combine(project.OutputRoot, "sample")), Is.False);
        }

        /// <summary>宣言を渡さないビルドと、出力先を渡さないビルドは断る。</summary>
        [Test]
        public void Build_NoModOrNoOutputRoot_IsRefused()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());

            Assert.Throws<ArgumentNullException>(() => ModBuilder.Build(null, project.OutputRoot, BuildTarget.StandaloneWindows64));
            Assert.Throws<ArgumentException>(() => ModBuilder.Build(mod, "", BuildTarget.StandaloneWindows64));
        }
    }
}