using System.Linq;
using Hmcs.Actions.BuiltIn;
using Hmcs.Actions.Host;
using NUnit.Framework;
using UnityEditor;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>最初から入っている行動のアセットが、そろっていて、登録できることを確かめる。</summary>
    public sealed class BuiltInActionAssetsTests
    {
        const string Folder = "Assets/Actions/BuiltIn";

        /// <summary>フォルダーの行動をすべて登録でき、登録簿に、何もせずに過ごす、考えごとをする、眠る、の 3 つが入る。</summary>
        [Test]
        public void Assets_AllInFolder_RegisterAsIdleThinkSleep()
        {
            var registry = new ActionRegistry();

            foreach (var action in LoadAll()) registry.Register(action);

            Assert.That(registry.All.Select(action => action.Id), Is.EquivalentTo(new[] { "idle", "think", "sleep" }));
            Assert.That(registry.All, Is.All.InstanceOf<PassTimeAction>());
        }

        /// <summary>説明は、どれも 1 つの文である。</summary>
        [Test]
        public void Assets_Descriptions_AreSingleSentences()
        {
            foreach (var action in LoadAll())
            {
                Assert.That(action.Description, Does.EndWith("。").And.Not.Contain("\n"), action.Id);
                Assert.That(action.Description.Count(letter => letter == '。'), Is.EqualTo(1), action.Id);
            }
        }

        static ActionDefinition[] LoadAll()
        {
            Assert.That(AssetDatabase.IsValidFolder(Folder), Is.True, $"フォルダー {Folder} がありません。");

            return AssetDatabase.FindAssets("t:" + nameof(ActionDefinition), new[] { Folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(AssetDatabase.LoadAssetAtPath<ActionDefinition>)
                .ToArray();
        }
    }
}
