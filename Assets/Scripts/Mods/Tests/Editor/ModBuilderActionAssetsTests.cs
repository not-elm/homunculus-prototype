using System;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>ビルドが、MOD のフォルダーとその下にある行動のアセットだけを集めることを確かめる。</summary>
    public sealed class ModBuilderActionAssetsTests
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

        /// <summary>フォルダーの中と、その下のフォルダーの行動は集め、フォルダーの外の行動は集めない。</summary>
        [Test]
        public void FindActionAssets_InsideAndOutsideFolder_ReturnsOnlyInside()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());
            var first = project.CreateAction("Sample/eat");
            var second = project.CreateAction("Sample/Actions/walk");
            project.CreateAction("Other/sing");

            var found = ModBuilder.FindActionAssets(mod);

            Assert.That(found, Is.EquivalentTo(new[] { first, second }));
        }

        /// <summary><c>Editor</c> という名前のフォルダーの下の行動は、集めない。</summary>
        [Test]
        public void FindActionAssets_UnderEditorFolder_IsLeftOut()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());
            var kept = project.CreateAction("Sample/eat");
            project.CreateAction("Sample/Editor/draft");
            project.CreateAction("Sample/Actions/Editor/Deep/draft");

            var found = ModBuilder.FindActionAssets(mod);

            Assert.That(found, Is.EqualTo(new[] { kept }));
        }

        /// <summary>行動のない MOD は、空の並びになる。</summary>
        [Test]
        public void FindActionAssets_NoActions_IsEmpty()
        {
            var mod = project.CreateMod("Sample", "sample", ModProject.ExistingAssembly());

            Assert.That(ModBuilder.FindActionAssets(mod), Is.Empty);
        }

        /// <summary>アセットとして保存していない宣言は、フォルダーが決まらないので断る。</summary>
        [Test]
        public void FindActionAssets_ModNotSavedAsAsset_IsRefused()
        {
            var unsaved = ScriptableObject.CreateInstance<ModDefinition>();

            Assert.Throws<ArgumentException>(() => ModBuilder.FindActionAssets(unsaved));

            UnityEngine.Object.DestroyImmediate(unsaved);
        }
    }
}