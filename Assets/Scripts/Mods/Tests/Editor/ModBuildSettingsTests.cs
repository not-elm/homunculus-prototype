using System;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>ビルドの設定の判断（既定の値、選べる OS、断る出力先）を確かめる。</summary>
    /// <remarks>判断のメソッドだけを呼ぶ。作者の設定のファイルは、読みも書きもしない。</remarks>
    public sealed class ModBuildSettingsTests
    {
        const string ProjectFolder = "C:/work/project";

        static readonly BuildTarget[] WindowsOnly = { BuildTarget.StandaloneWindows64 };
        static readonly BuildTarget[] WindowsAndMac = { BuildTarget.StandaloneWindows64, BuildTarget.StandaloneOSX };

        /// <summary>出力先を選んでいなければ、プロジェクトの <c>Builds/Mods</c> を使う。</summary>
        [TestCase(null)]
        [TestCase("")]
        public void ResolveOutputRoot_NothingStored_IsDefault(string stored)
        {
            Assert.That(ModBuildSettings.ResolveOutputRoot(stored), Is.EqualTo("Builds/Mods"));
        }

        /// <summary>選んだ出力先は、そのまま使う。</summary>
        [Test]
        public void ResolveOutputRoot_Stored_IsKept()
        {
            Assert.That(ModBuildSettings.ResolveOutputRoot("D:/out/mods"), Is.EqualTo("D:/out/mods"));
        }

        /// <summary>対象の OS を選んでいなければ、エディターの OS 向けにする。</summary>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("NoSuchTarget")]
        public void ResolveTarget_NothingUsableStored_IsEditorTarget(string stored)
        {
            var target = ModBuildSettings.ResolveTarget(stored, WindowsAndMac, BuildTarget.StandaloneWindows64);

            Assert.That(target, Is.EqualTo(BuildTarget.StandaloneWindows64));
        }

        /// <summary>覚えていた OS が選べるなら、それを使う。</summary>
        [Test]
        public void ResolveTarget_StoredIsSelectable_IsKept()
        {
            var target = ModBuildSettings.ResolveTarget("StandaloneOSX", WindowsAndMac, BuildTarget.StandaloneWindows64);

            Assert.That(target, Is.EqualTo(BuildTarget.StandaloneOSX));
        }

        /// <summary>覚えていた OS が、今のエディターで選べなければ、エディターの OS に戻す。</summary>
        [Test]
        public void ResolveTarget_StoredIsNotSelectable_FallsBackToEditorTarget()
        {
            var target = ModBuildSettings.ResolveTarget("StandaloneOSX", WindowsOnly, BuildTarget.StandaloneWindows64);

            Assert.That(target, Is.EqualTo(BuildTarget.StandaloneWindows64));
        }

        /// <summary>選べるのは、Windows と macOS のうち、このエディターでビルドできるものだけである。</summary>
        [Test]
        public void SelectableTargets_OnlyWindowsSupported_IsWindowsOnly()
        {
            var targets = ModBuildSettings.SelectableTargets(target => target == BuildTarget.StandaloneWindows64);

            Assert.That(targets, Is.EqualTo(WindowsOnly));
        }

        /// <summary>どちらもビルドできれば、Windows、macOS の順に選べる。</summary>
        [Test]
        public void SelectableTargets_BothSupported_IsWindowsThenMac()
        {
            Assert.That(ModBuildSettings.SelectableTargets(_ => true), Is.EqualTo(WindowsAndMac));
        }

        /// <summary>プロジェクトの中のフォルダーは、プロジェクトから見たパスで覚える。</summary>
        [TestCase("C:/work/project/Builds/Mods", "Builds/Mods")]
        [TestCase("C:\\work\\project\\Out", "Out")]
        [TestCase("C:/work/project/Assets/StreamingAssets/Mods", "Assets/StreamingAssets/Mods")]
        public void NormalizeOutputRoot_InsideProject_IsRelative(string folder, string expected)
        {
            Assert.That(ModBuildSettings.NormalizeOutputRoot(folder, ProjectFolder), Is.EqualTo(expected));
        }

        /// <summary>プロジェクトの外のフォルダーは、絶対のパスで覚える。</summary>
        [TestCase("D:/out/mods", "D:/out/mods")]
        [TestCase("C:\\work\\project2\\Out", "C:/work/project2/Out")]
        public void NormalizeOutputRoot_OutsideProject_IsAbsolute(string folder, string expected)
        {
            Assert.That(ModBuildSettings.NormalizeOutputRoot(folder, ProjectFolder), Is.EqualTo(expected));
        }

        /// <summary>エディターが成果物のコードを読んでしまう場所は、出力先にできない。</summary>
        [TestCase("Assets")]
        [TestCase("Assets/Out")]
        [TestCase("assets/out")]
        [TestCase("Packages/com.example/Out")]
        [TestCase("Assets/StreamingAssetsOther")]
        public void FindOutputRootProblem_WhereEditorLoadsCode_IsRefused(string outputRoot)
        {
            Assert.That(ModBuildSettings.FindOutputRootProblem(outputRoot), Is.Not.Null.And.Not.Empty);
        }

        /// <summary>エディターがコードを読まない場所は、出力先にできる。</summary>
        [TestCase("Builds/Mods")]
        [TestCase("Assets/StreamingAssets")]
        [TestCase("Assets/StreamingAssets/Mods")]
        [TestCase("AssetsOther/Out")]
        [TestCase("D:/out/mods")]
        public void FindOutputRootProblem_WhereEditorDoesNotLoadCode_IsAccepted(string outputRoot)
        {
            Assert.That(ModBuildSettings.FindOutputRootProblem(outputRoot), Is.Null);
        }

        /// <summary>何も渡さない判断は断る。</summary>
        [Test]
        public void SelectableTargets_NoPredicate_IsRefused()
        {
            Assert.Throws<ArgumentNullException>(() => ModBuildSettings.SelectableTargets(null));
        }
    }
}
