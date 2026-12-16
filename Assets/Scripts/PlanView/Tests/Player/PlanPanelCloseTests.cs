using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using static Hmcs.PlanView.Tests.Player.PlanScenes;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>閉じるボタンと Esc で閉じること、外を押しても閉じないこと、キャラクターがいなくなったら閉じることを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class PlanPanelCloseTests : PlanSandboxTests
    {
        /// <summary>閉じるボタンを押すと閉じる。</summary>
        [UnityTest]
        public IEnumerator CloseButton_Clicked_Closes()
        {
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.CloseButton);

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
            Assert.That(PlanSandbox.IsShown(Sandbox.Plan), Is.False);
        }

        /// <summary>開いた直後に、画面にフォーカスがあり、Esc を押すと閉じる。</summary>
        [UnityTest]
        public IEnumerator Escape_RightAfterOpen_Closes()
        {
            yield return Sandbox.OpenAndWait();
            Assert.That(Sandbox.FocusedInPlan, Is.SameAs(Sandbox.Plan));

            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
            Assert.That(Sandbox.FocusedInPlan, Is.Null);
        }

        /// <summary>フォーカスが札にあるときも、Esc で閉じる。</summary>
        [UnityTest]
        public IEnumerator Escape_WhileTabFocused_Closes()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);
            Assert.That(Sandbox.FocusedInPlan, Is.SameAs(Sandbox.LogTab));

            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
        }

        /// <summary>フォーカスが、開いた今の予定の行にあるときも、Esc で閉じる。</summary>
        [UnityTest]
        public IEnumerator Escape_WhileRowFocused_Closes()
        {
            Sandbox.Source.Steps = LunchSteps();
            Sandbox.Source.CurrentStep = 2;
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));
            Assert.That(Sandbox.FocusedInPlan, Is.SameAs(Sandbox.CurrentRow));

            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
        }

        /// <summary>フォーカスのあった行が、今の予定が移ってなくなっても、Esc で閉じられる。</summary>
        [UnityTest]
        public IEnumerator Escape_AfterFocusedRowIsGone_Closes()
        {
            Sandbox.Source.Steps = LunchSteps();
            Sandbox.Source.CurrentStep = 2;
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            Sandbox.Now = At(13, 15);
            Sandbox.Source.CurrentStep = -1;
            yield return PlanSandbox.WaitFrames();
            Assert.That(Sandbox.FocusedInPlan, Is.SameAs(Sandbox.Plan));
            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
        }

        /// <summary>キャラクターを右クリックしても、計画の画面は開いたままで、メニューが開く。</summary>
        [UnityTest]
        public IEnumerator RightClick_OnCharacter_KeepsOpenAndOpensMenu()
        {
            Sandbox.Menu.AddItem("アプリを終了", () => { });
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOfTrunk());

            Assert.That(Sandbox.Panel.IsOpen, Is.True);
            Assert.That(Sandbox.IsMenuOpen, Is.True);
            Assert.That(Sandbox.Rows.Count, Is.EqualTo(3));
        }

        /// <summary>キャラクターか、何もない所を左クリックしても閉じない。キャラクターのクリックは、当たり判定に届く。</summary>
        [UnityTest]
        public IEnumerator LeftClick_OutsidePlan_KeepsOpenAndReachesCharacter()
        {
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.LeftClickAt(Sandbox.ScreenPlaceOfTrunk());
            yield return Sandbox.LeftClickAt(PlanSandbox.EmptyPlace);

            Assert.That(Sandbox.Panel.IsOpen, Is.True);
            Assert.That(Sandbox.Clicks.LeftClicks, Is.EqualTo(1));
        }

        /// <summary>開いたまま、キャラクターが消されると、閉じる。</summary>
        [UnityTest]
        public IEnumerator Character_Destroyed_Closes()
        {
            yield return Sandbox.OpenAndWait();

            Object.Destroy(Sandbox.Character);
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
            Assert.That(PlanSandbox.IsShown(Sandbox.Plan), Is.False);
        }

        /// <summary>開いたまま、キャラクターが隠されると、閉じる。</summary>
        [UnityTest]
        public IEnumerator Character_Hidden_Closes()
        {
            yield return Sandbox.OpenAndWait();

            Sandbox.Character.SetActive(false);
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
        }
    }
}
