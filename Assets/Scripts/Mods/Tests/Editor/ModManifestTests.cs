using System;
using NUnit.Framework;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>MOD の宣言を、ファイルに書く形にして、読み戻せることを確かめる。</summary>
    public sealed class ModManifestTests
    {
        const string ExampleFromDesign = @"{
  ""id"": ""builtin"",
  ""assemblies"": [""Hmcs.Mods.BuiltIn.dll""],
  ""sdkVersion"": ""0.4.0"",
  ""unityVersion"": ""6000.7.0f1""
}";

        /// <summary>JSON にして読み戻すと、同じ値になる。</summary>
        [Test]
        public void ToJson_ThenFromJson_KeepsValues()
        {
            var manifest = new ModManifest("sample", new[] { "Sample.Mod.dll", "Sample.Extra.dll" }, "0.4.0", "6000.7.0f1");

            var read = ModManifest.FromJson(manifest.ToJson());

            Assert.That(read.Id, Is.EqualTo("sample"));
            Assert.That(read.Assemblies, Is.EqualTo(new[] { "Sample.Mod.dll", "Sample.Extra.dll" }));
            Assert.That(read.SdkVersion, Is.EqualTo("0.4.0"));
            Assert.That(read.UnityVersion, Is.EqualTo("6000.7.0f1"));
        }

        /// <summary>設計に書いた形の JSON を読める。</summary>
        [Test]
        public void FromJson_ExampleFromDesign_IsRead()
        {
            var read = ModManifest.FromJson(ExampleFromDesign);

            Assert.That(read.Id, Is.EqualTo("builtin"));
            Assert.That(read.Assemblies, Is.EqualTo(new[] { "Hmcs.Mods.BuiltIn.dll" }));
            Assert.That(read.SdkVersion, Is.EqualTo("0.4.0"));
            Assert.That(read.UnityVersion, Is.EqualTo("6000.7.0f1"));
        }

        /// <summary>DLL の欄がない宣言は、DLL が 0 個のものとして読む。</summary>
        [Test]
        public void FromJson_NoAssemblies_ReadsAsEmpty()
        {
            var read = ModManifest.FromJson(@"{""id"":""sample""}");

            Assert.That(read.Assemblies, Is.Empty);
        }

        /// <summary>JSON として読めないものと、識別子のないものは、読めないものとして断る。</summary>
        /// <param name="json">宣言のファイルの中身。</param>
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("{")]
        [TestCase("mod")]
        [TestCase(@"{""assemblies"":[""Sample.Mod.dll""]}")]
        [TestCase(@"{""id"":""My Mod""}")]
        public void FromJson_Unreadable_IsRefused(string json)
        {
            Assert.Throws<FormatException>(() => ModManifest.FromJson(json));
        }

        /// <summary>DLL の名前が、フォルダーを含むか、DLL のファイルの名前でなければ、断る。</summary>
        /// <param name="assembly">DLL の欄に書いた名前。</param>
        [TestCase("../Other.dll")]
        [TestCase("sub/Sample.Mod.dll")]
        [TestCase(@"..\\Other.dll")]
        [TestCase("Sample.Mod")]
        [TestCase("")]
        public void FromJson_AssemblyNameIsNotPlainDllName_IsRefused(string assembly)
        {
            var json = @"{""id"":""sample"",""assemblies"":[""" + assembly + @"""]}";

            Assert.Throws<FormatException>(() => ModManifest.FromJson(json));
        }

        /// <summary>識別子の決まりは、行動の識別子と同じである。</summary>
        /// <param name="id">調べる識別子。</param>
        /// <param name="expected">決まりに合うか。</param>
        [TestCase("builtin", true)]
        [TestCase("my-mod_1.0", true)]
        [TestCase("0", true)]
        [TestCase("My Mod", false)]
        [TestCase("mymod ", false)]
        [TestCase("-mod", false)]
        [TestCase("モッド", false)]
        [TestCase("mod/sub", false)]
        [TestCase("mod\n", false)]
        [TestCase("", false)]
        [TestCase(null, false)]
        public void IsValidId_ByRule_Answers(string id, bool expected)
        {
            Assert.That(ModManifest.IsValidId(id), Is.EqualTo(expected));
        }

        /// <summary>識別子は 64 文字まで。</summary>
        [Test]
        public void IsValidId_Length_IsLimitedTo64()
        {
            Assert.That(ModManifest.IsValidId(new string('a', 64)), Is.True);
            Assert.That(ModManifest.IsValidId(new string('a', 65)), Is.False);
        }

        /// <summary>決まりに合わない識別子では作れない。</summary>
        [Test]
        public void Constructor_IdAgainstRule_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => _ = new ModManifest("My Mod", new[] { "Sample.Mod.dll" }, "0.4.0", "6000.7.0f1"));
        }
    }
}