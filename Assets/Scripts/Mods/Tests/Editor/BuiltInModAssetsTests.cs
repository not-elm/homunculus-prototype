using System.Linq;
using Hmcs.Actions;
using Hmcs.Actions.Host;
using Hmcs.Mods.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>組み込みの MOD のソースが、そろっていて、行動を登録できることを確かめる。</summary>
    public sealed class BuiltInModAssetsTests
    {
        const string ModPath = "Assets/Mods/BuiltIn/builtin.asset";
        const string AssemblyName = "Hmcs.Mods.BuiltIn";

        /// <summary>MOD の行動をすべて登録でき、登録簿に、ご飯を食べる、考えごとをする、の 2 つが入る。</summary>
        [Test]
        public void Actions_AllInMod_RegisterAsEatAndThink()
        {
            var registry = new ActionRegistry();

            foreach (var action in LoadActions()) registry.Register(action);

            Assert.That(registry.All.Select(action => action.Id), Is.EquivalentTo(new[] { "eat", "think" }));
        }

        /// <summary>説明は、どれも 1 つの文である。</summary>
        [Test]
        public void Actions_Descriptions_AreSingleSentences()
        {
            foreach (var action in LoadActions())
            {
                Assert.That(action.Description, Does.EndWith("。").And.Not.Contain("\n"), action.Id);
                Assert.That(action.Description.Count(letter => letter == '。'), Is.EqualTo(1), action.Id);
            }
        }

        /// <summary>表示名は、ご飯を食べるが「ご飯を食べる」、考えごとをするが「考えごとをする」である。</summary>
        /// <param name="id">行動の識別子。</param>
        /// <param name="displayName">表示名。</param>
        [TestCase("eat", "ご飯を食べる")]
        [TestCase("think", "考えごとをする")]
        public void Actions_DisplayNames_AreAsDecided(string id, string displayName)
        {
            Assert.That(LoadAction(id).DisplayName, Is.EqualTo(displayName));
        }

        /// <summary>どの行動にも、人型の、くり返すクリップがつながっている。</summary>
        /// <param name="id">行動の識別子。</param>
        [TestCase("eat")]
        [TestCase("think")]
        public void Actions_Clips_AreLoopingHumanoidClips(string id)
        {
            var clip = new SerializedObject(LoadAction(id)).FindProperty("clip").objectReferenceValue as AnimationClip;

            Assert.That(clip, Is.Not.Null, "クリップがつながっていません。");
            Assert.That(clip.humanMotion, Is.True);
            Assert.That(clip.isLooping, Is.True);
            Assert.That(clip.length, Is.GreaterThan(0f));
        }

        /// <summary>MOD の宣言は、識別子が <c>builtin</c> で、行動のコードのアセンブリを 1 つ持つ。</summary>
        [Test]
        public void Mod_Definition_IsBuiltinWithActionAssembly()
        {
            var mod = LoadMod();

            Assert.That(mod.Id, Is.EqualTo("builtin"));
            Assert.That(mod.Assemblies.Select(assembly => assembly.name), Is.EqualTo(new[] { AssemblyName }));
        }

        static ActionDefinition LoadAction(string id)
        {
            return LoadActions().Single(action => action.Id == id);
        }

        static ActionDefinition[] LoadActions()
        {
            return ModBuilder.FindActionAssets(LoadMod())
                .Select(AssetDatabase.LoadAssetAtPath<ActionDefinition>)
                .ToArray();
        }

        static ModDefinition LoadMod()
        {
            var mod = AssetDatabase.LoadAssetAtPath<ModDefinition>(ModPath);
            Assert.That(mod, Is.Not.Null, $"MOD の宣言のアセット {ModPath} がありません。");
            return mod;
        }
    }
}
