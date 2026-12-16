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

        /// <summary>MOD の行動をすべて登録でき、登録簿に、ご飯を食べる、の 1 つが入る。</summary>
        [Test]
        public void Actions_AllInMod_RegisterAsEat()
        {
            var registry = new ActionRegistry();

            foreach (var action in LoadActions()) registry.Register(action);

            Assert.That(registry.All.Select(action => action.Id), Is.EqualTo(new[] { "eat" }));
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

        /// <summary>ご飯を食べる行動の表示名は、「ご飯を食べる」である。</summary>
        [Test]
        public void Eat_DisplayName_IsEatAMeal()
        {
            var eat = LoadActions().Single(action => action.Id == "eat");

            Assert.That(eat.DisplayName, Is.EqualTo("ご飯を食べる"));
        }

        /// <summary>ご飯を食べる行動に、人型の、くり返すクリップがつながっている。</summary>
        [Test]
        public void Eat_Clip_IsLoopingHumanoidClip()
        {
            var eat = LoadActions().Single(action => action.Id == "eat");

            var clip = new SerializedObject(eat).FindProperty("clip").objectReferenceValue as AnimationClip;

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
