using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.Menu.Tests.Player
{
    /// <summary>メニューがキャラクターの横に出て、動いても付いていくことを、画面に置いて確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class CharacterMenuPlaceTests : MenuSandboxTests
    {
        /// <summary>テストごとに、メニューに項目を 1 つ足す。</summary>
        [SetUp]
        public void AddItem()
        {
            Sandbox.Menu.AddItem("A", () => { });
        }

        /// <summary>右に空きがあれば、頭と胴の右に、重ならずに出る。</summary>
        [UnityTest]
        public IEnumerator Open_RoomOnRight_IsRightOfTrunk()
        {
            Sandbox.MoveCharacterAcross(0.3f);

            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));

            Assert.That(Sandbox.List.worldBound.xMin, Is.GreaterThan(Sandbox.PanelPlaceOfTrunk().x));
            AssertVisibleInsidePanel();
        }

        /// <summary>キャラクターが右の端にいれば、頭と胴の左に、重ならずに出る。</summary>
        [UnityTest]
        public IEnumerator Open_AtRightEdge_IsLeftOfTrunk()
        {
            Sandbox.MoveCharacterAcross(0.95f);

            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));

            Assert.That(Sandbox.List.worldBound.xMax, Is.LessThan(Sandbox.PanelPlaceOfTrunk().x));
            AssertVisibleInsidePanel();
        }

        /// <summary>開いている間にキャラクターが動いたら、同じだけ付いていく。</summary>
        [UnityTest]
        public IEnumerator Character_MovesWhileOpen_MenuFollows()
        {
            Sandbox.MoveCharacterAcross(0.2f);
            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOf(Sandbox.Trunk));
            var menuBefore = Sandbox.List.worldBound.xMin;
            var trunkBefore = Sandbox.PanelPlaceOfTrunk().x;

            Sandbox.MoveCharacterAcross(0.35f);
            Physics.SyncTransforms();
            yield return MenuSandbox.WaitFrames();

            var moved = Sandbox.PanelPlaceOfTrunk().x - trunkBefore;
            Assert.That(moved, Is.GreaterThan(50f));
            Assert.That(Sandbox.List.worldBound.xMin - menuBefore, Is.EqualTo(moved).Within(moved * 0.1f));
        }

        /// <summary>開いた直後の、場所が決まっていないフレームでは、メニューは見えない。</summary>
        [UnityTest]
        public IEnumerator Open_BeforePlaced_IsInvisible()
        {
            Sandbox.MoveCharacterAcross(0.3f);
            yield return null;
            Sandbox.Menu.Open(new[] { Sandbox.Trunk }, Object.FindAnyObjectByType<Camera>());

            var visibleFrames = 0;
            for (var i = 0; i < 5; i++)
            {
                yield return new WaitForEndOfFrame();
                if (Sandbox.List.resolvedStyle.opacity < 1f) continue;

                visibleFrames++;
                Assert.That(Sandbox.List.worldBound.xMin, Is.GreaterThan(Sandbox.PanelPlaceOfTrunk().x));
            }

            Assert.That(visibleFrames, Is.GreaterThan(0));
        }

        void AssertVisibleInsidePanel()
        {
            var bounds = Sandbox.List.worldBound;
            Assert.That(Sandbox.List.resolvedStyle.opacity, Is.EqualTo(1f));
            Assert.That(bounds.width, Is.GreaterThanOrEqualTo(160f));
            Assert.That(bounds.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(bounds.yMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(bounds.xMax, Is.LessThanOrEqualTo(Sandbox.PanelSize.x));
            Assert.That(bounds.yMax, Is.LessThanOrEqualTo(Sandbox.PanelSize.y));
        }
    }
}
