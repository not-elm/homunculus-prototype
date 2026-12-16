using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Hmcs.PlanView.Tests.Player.PlanScenes;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>計画の画面が、キャラクターの横に出て、付いていき、画面からはみ出さないことと、長い計画を中で読めることを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class PlanPanelPlaceTests : PlanSandboxTests
    {
        const float Gap = 12f;

        /// <summary>左に空きがあれば、頭と胴の左に、上の端をそろえて出る。</summary>
        [UnityTest]
        public IEnumerator Open_RoomOnLeft_PutsLeftOfTrunkAlignedToTop()
        {
            yield return Sandbox.OpenAndWait();

            var trunk = Sandbox.PanelRectOfTrunk();
            Assert.That(Sandbox.Plan.layout.width, Is.EqualTo(320f).Within(0.5f));
            Assert.That(Sandbox.Plan.worldBound.xMax, Is.EqualTo(trunk.xMin - Gap).Within(1f));
            Assert.That(Sandbox.Plan.worldBound.yMin, Is.EqualTo(trunk.yMin).Within(1f));
        }

        /// <summary>左に空きがなければ、頭と胴の右に出る。</summary>
        [UnityTest]
        public IEnumerator Open_NoRoomOnLeft_PutsRightOfTrunk()
        {
            Sandbox.MoveCharacterTo(0.1f);

            yield return Sandbox.OpenAndWait();

            var trunk = Sandbox.PanelRectOfTrunk();
            Assert.That(Sandbox.Plan.worldBound.xMin, Is.EqualTo(trunk.xMax + Gap).Within(1f));
        }

        /// <summary>開いたまま、キャラクターが動くと、付いていく。</summary>
        [UnityTest]
        public IEnumerator Character_MovesWhileOpen_IsFollowed()
        {
            yield return Sandbox.OpenAndWait();
            var before = Sandbox.Plan.worldBound.position;

            Sandbox.MoveCharacterTo(0.8f, 0.6f);
            yield return PlanSandbox.WaitFrames();

            var trunk = Sandbox.PanelRectOfTrunk();
            Assert.That(Sandbox.Plan.worldBound.x, Is.GreaterThan(before.x + 50f));
            Assert.That(Sandbox.Plan.worldBound.xMax, Is.EqualTo(trunk.xMin - Gap).Within(1f));
            Assert.That(Sandbox.Plan.worldBound.yMin, Is.EqualTo(trunk.yMin).Within(1f));
        }

        /// <summary>頭と胴が画面の下の端に映っているときは、下の端が画面の下の端を超えない位置に出る。</summary>
        [UnityTest]
        public IEnumerator Open_TrunkAtBottom_StaysInsideScreen()
        {
            Sandbox.MoveCharacterTo(0.6f, 0.02f);

            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.PanelRectOfTrunk().yMin + Sandbox.Plan.layout.height, Is.GreaterThan(Sandbox.PanelSize.y));
            Assert.That(Sandbox.Plan.worldBound.yMax, Is.LessThanOrEqualTo(Sandbox.PanelSize.y + 0.5f));
            Assert.That(Sandbox.Plan.worldBound.yMin, Is.GreaterThanOrEqualTo(-0.5f));
        }

        /// <summary>頭と胴が画面の幅いっぱいに映っているときは、画面の左右の端を超えない位置に出る。</summary>
        [UnityTest]
        public IEnumerator Open_TrunkAcrossScreen_StaysInsideScreen()
        {
            Sandbox.MoveCharacterTo(0.5f);
            Sandbox.ScaleTrunk(new Vector3(12f, 1f, 1f));

            yield return Sandbox.OpenAndWait();

            var trunk = Sandbox.PanelRectOfTrunk();
            Assert.That(trunk.xMin - Gap - 320f, Is.LessThan(0f));
            Assert.That(trunk.xMax + Gap + 320f, Is.GreaterThan(Sandbox.PanelSize.x));
            Assert.That(Sandbox.Plan.worldBound.xMin, Is.GreaterThanOrEqualTo(-0.5f));
            Assert.That(Sandbox.Plan.worldBound.xMax, Is.LessThanOrEqualTo(Sandbox.PanelSize.x + 0.5f));
        }

        /// <summary>予定が多いときは、高さが上限で止まり、今の予定が見えていて、ほかの予定は、縦に送ると読める。</summary>
        [UnityTest]
        public IEnumerator Open_TwentyEntries_StaysInLimitAndShowsCurrentEntry()
        {
            Sandbox.Source.Plan = Hourly(20);
            Sandbox.Now = At(13, 19, 20);

            yield return Sandbox.OpenAndWait();

            Assert.That(PlanSandbox.TextOf(Sandbox.CurrentRow, "plan-row__activity"), Is.EqualTo("予定 16"));
            Assert.That(Sandbox.List.layout.height, Is.EqualTo(360f).Within(0.5f));
            Assert.That(PlanSandbox.IsInView(Sandbox.List, Sandbox.CurrentRow), Is.True);
            Assert.That(PlanSandbox.IsInView(Sandbox.List, Sandbox.Rows[0]), Is.False);
            Assert.That(Sandbox.List.verticalScroller.highValue, Is.GreaterThan(0f));
        }
    }
}
