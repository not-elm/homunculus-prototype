using NUnit.Framework;
using UnityEngine;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>行動が、識別子、表示名、説明を持つことを確かめる。</summary>
    public sealed class ActionDefinitionTests
    {
        /// <summary>入れた識別子、表示名、説明を、そのまま読める。</summary>
        [Test]
        public void IdDisplayNameAndDescription_AfterCreation_ReturnGivenValues()
        {
            var action = FakeAction.Create("stretch", "立ち上がって、体を伸ばす。", "体を伸ばす");

            try
            {
                ActionDefinition definition = action;
                Assert.That(definition.Id, Is.EqualTo("stretch"));
                Assert.That(definition.DisplayName, Is.EqualTo("体を伸ばす"));
                Assert.That(definition.Description, Is.EqualTo("立ち上がって、体を伸ばす。"));
            }
            finally
            {
                Object.DestroyImmediate(action);
            }
        }
    }
}
