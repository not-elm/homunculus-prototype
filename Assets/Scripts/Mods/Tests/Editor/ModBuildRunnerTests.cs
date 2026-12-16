using System;
using System.IO;
using System.Text.RegularExpressions;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>MOD の宣言を探すことと、まとめてのビルドが、1 つの失敗で止まらないことを確かめる。</summary>
    /// <remarks>ビルドは、スクリプトをコンパイルする前に断られる MOD だけで試す。</remarks>
    public sealed class ModBuildRunnerTests
    {
        const string BuiltInModPath = "Assets/Mods/BuiltIn/builtin.asset";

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

        /// <summary>渡したフォルダーの下の宣言だけを、パスの順に返す。</summary>
        [Test]
        public void FindModPaths_FolderGiven_ReturnsOnlyModsUnderItInPathOrder()
        {
            var second = PathOf(project.CreateMod("A/Second", "second", ModProject.ExistingAssembly()));
            var first = PathOf(project.CreateMod("A/First", "first", ModProject.ExistingAssembly()));
            project.CreateMod("B", "other", ModProject.ExistingAssembly());

            var found = ModBuildRunner.FindModPaths(project.Root + "/A");

            Assert.That(found, Is.EqualTo(new[] { first, second }));
        }

        /// <summary>フォルダーを渡さなければ、プロジェクトのアセットのすべてから探す。</summary>
        [Test]
        public void FindModPaths_NoFolder_SearchesAllAssets()
        {
            var created = PathOf(project.CreateMod("A", "sample", ModProject.ExistingAssembly()));

            var found = ModBuildRunner.FindModPaths();

            Assert.That(found, Does.Contain(created));
            Assert.That(found, Does.Contain(BuiltInModPath));
            Assert.That(found, Is.Ordered.Using((System.Collections.IComparer)StringComparer.Ordinal));
        }

        /// <summary>ないフォルダーを渡すと、何も返さず、エラーにもならない。</summary>
        [Test]
        public void FindModPaths_FolderMissing_IsEmpty()
        {
            Assert.That(ModBuildRunner.FindModPaths(project.Root + "/NoSuchFolder"), Is.Empty);
        }

        /// <summary>間違った MOD を 2 つ渡すと、1 つ目で止まらず、2 つとも理由を知らせて、失敗を返す。</summary>
        [Test]
        public void TryBuildAll_TwoWrongMods_ReportsBothAndFails()
        {
            var first = PathOf(project.CreateMod("A", "My Mod", ModProject.ExistingAssembly()));
            var second = PathOf(project.CreateMod("B", "sample", ModProject.ExistingAssembly(), null));
            LogAssert.Expect(LogType.Error, new Regex("My Mod"));
            LogAssert.Expect(LogType.Error, new Regex("何も選んでいない欄"));

            var built = ModBuildRunner.TryBuildAll(new[] { first, second }, project.OutputRoot, BuildTarget.StandaloneWindows64);

            Assert.That(built, Is.False);
            Assert.That(Directory.Exists(Path.Combine(project.OutputRoot, "sample")), Is.False);
        }

        /// <summary>宣言のアセットがないパスは、理由を知らせて、失敗を返す。</summary>
        [Test]
        public void TryBuild_NoAssetAtPath_ReportsAndFails()
        {
            LogAssert.Expect(LogType.Error, new Regex("NoSuch.asset"));

            var built = ModBuildRunner.TryBuild(project.Root + "/NoSuch.asset", project.OutputRoot, BuildTarget.StandaloneWindows64);

            Assert.That(built, Is.False);
        }

        /// <summary>パスの並びを渡さない、または、出力先を渡さないビルドは断る。</summary>
        [Test]
        public void TryBuildAll_NoPathsOrNoOutputRoot_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => ModBuildRunner.TryBuildAll(null, project.OutputRoot, BuildTarget.StandaloneWindows64));
            Assert.Throws<ArgumentException>(() => ModBuildRunner.TryBuildAll(Array.Empty<string>(), "", BuildTarget.StandaloneWindows64));
        }

        /// <summary>Windows のエディターでは、エディターの OS 向けの対象は、Windows である。</summary>
        [Test]
        public void EditorTarget_OnWindowsEditor_IsWindows()
        {
            Assume.That(Application.platform, Is.EqualTo(RuntimePlatform.WindowsEditor));

            Assert.That(ModBuildRunner.EditorTarget, Is.EqualTo(BuildTarget.StandaloneWindows64));
        }

        static string PathOf(ModDefinition mod)
        {
            return AssetDatabase.GetAssetPath(mod);
        }
    }
}
