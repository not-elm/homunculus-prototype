using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>計画の画面を、会話の画面とメニューが開いている間も、開いて使えることを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class PlanPanelWithOthersTests : PlanSandboxTests
    {
        List<string> selected;

        /// <summary>テストごとに、メニューに項目を足しておく。</summary>
        [UnitySetUp]
        public IEnumerator AddMenuItems()
        {
            selected = new List<string>();
            Sandbox.Menu.AddItem("話しかける", Sandbox.OpenTalk);
            Sandbox.Menu.AddItem("計画を見る", Sandbox.Open);
            Sandbox.Menu.AddItem("A", () => selected.Add("A"));
            Sandbox.Menu.AddItem("B", () => selected.Add("B"));
            yield return null;
        }

        /// <summary>会話の画面を開いたまま、メニューから計画の画面を開くと、どちらも開いていて、会話の画面で文を打って送れる。</summary>
        [UnityTest]
        public IEnumerator Plan_OpenedBesideTalk_KeepsTalkUsable()
        {
            Sandbox.OpenTalk();
            yield return PlanSandbox.WaitFrames();

            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOfTrunk());
            yield return Sandbox.Click(Sandbox.MenuItems.Single(item => item.text == "計画を見る"));
            Assert.That(Sandbox.Panel.IsOpen, Is.True);
            Assert.That(Sandbox.IsTalkOpen, Is.True);

            yield return Sandbox.Click(Sandbox.TalkInput);
            Sandbox.TalkInput.value = "おはよう";
            yield return Sandbox.Click(Sandbox.TalkSendButton);

            Assert.That(Sandbox.Sent, Is.EqualTo(new[] { "おはよう" }));
            Assert.That(Sandbox.Panel.IsOpen, Is.True);
            Assert.That(Sandbox.Rows.Count, Is.EqualTo(3));
        }

        /// <summary>会話の画面が開いていても、計画の画面の札とボタンにクリックが届き、Esc は計画の画面だけを閉じる。</summary>
        [UnityTest]
        public IEnumerator Plan_BesideTalk_ReceivesClicksAndEscape()
        {
            Sandbox.OpenTalk();
            yield return PlanSandbox.WaitFrames();
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.LogTab);
            Assert.That(Sandbox.LogTab.ClassListContains("plan-tab--selected"), Is.True);
            yield return Sandbox.Click(Sandbox.PlanTab);
            yield return Sandbox.Click(Sandbox.RemakeButton);
            Assert.That(Sandbox.Source.RemakeCount, Is.EqualTo(1));

            yield return Sandbox.PressEscape();

            Assert.That(Sandbox.Panel.IsOpen, Is.False);
            Assert.That(Sandbox.IsTalkOpen, Is.True);
        }

        /// <summary>計画の画面が開いているときにキャラクターを右クリックすると、メニューが計画の画面の上に開き、重なる所の項目を選べる。</summary>
        [UnityTest]
        public IEnumerator Menu_OpenedOverPlan_IsAboveAndSelectable()
        {
            Sandbox.MoveCharacterTo(0.05f);
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.RightClickAt(Sandbox.ScreenPlaceOfTrunk());

            Assert.That(Sandbox.IsMenuOpen, Is.True);
            Assert.That(Sandbox.IsStackedInOrder, Is.True);
            var item = Sandbox.MenuItems.Single(button => button.text == "B");
            Assert.That(Sandbox.Plan.worldBound.Contains(item.worldBound.center), Is.True);

            yield return Sandbox.Click(item);

            Assert.That(selected, Is.EqualTo(new[] { "B" }));
            Assert.That(Sandbox.IsMenuOpen, Is.False);
            Assert.That(Sandbox.Panel.IsOpen, Is.True);
            Assert.That(Sandbox.Rows.Count, Is.EqualTo(3));
        }
    }
}
