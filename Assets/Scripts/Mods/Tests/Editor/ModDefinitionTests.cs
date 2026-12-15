using System.IO;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEditor;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>MOD を、アセットで宣言できることを確かめる。</summary>
    public sealed class ModDefinitionTests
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

        /// <summary>識別子とアセンブリを入れて作ったアセットから、同じ識別子とアセンブリを読める。ファイルにも書かれている。</summary>
        [Test]
        public void Asset_CreatedWithIdAndAssembly_ReturnsThem()
        {
            var assembly = ModProject.ExistingAssembly();
            var created = project.CreateMod("Sample", "sample", assembly);
            AssetDatabase.SaveAssets();
            var path = AssetDatabase.GetAssetPath(created);

            var loaded = AssetDatabase.LoadAssetAtPath<ModDefinition>(path);

            Assert.That(loaded.Id, Is.EqualTo("sample"));
            Assert.That(loaded.Assemblies, Is.EqualTo(new[] { assembly }));
            Assert.That(File.ReadAllText(path), Does.Contain("id: sample").And.Contain(AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(assembly))));
        }

        /// <summary>何も入れていない宣言のアセンブリは、空の並びである。</summary>
        [Test]
        public void Assemblies_NothingSet_IsEmpty()
        {
            var created = project.CreateMod("Sample", "sample");

            Assert.That(created.Assemblies, Is.Empty);
        }
    }
}