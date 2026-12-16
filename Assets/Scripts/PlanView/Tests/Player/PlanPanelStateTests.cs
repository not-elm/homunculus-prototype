using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using static Hmcs.PlanView.Tests.Player.PlanScenes;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>重ねたとき、フォーカスのとき、押せないときの色が、決めたとおりに出て、テーマの既定の色に負けていないことを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class PlanPanelStateTests : PlanSandboxTests
    {
        static readonly Color32 Clear = new Color32(0, 0, 0, 0);
        static readonly Color32 Lifted = new Color32(58, 61, 67, 255);
        static readonly Color32 LiftedHover = new Color32(68, 71, 78, 255);
        static readonly Color32 Sunken = new Color32(42, 44, 48, 255);
        static readonly Color32 Text = new Color32(240, 241, 243, 255);
        static readonly Color32 TextMuted = new Color32(168, 171, 179, 255);
        static readonly Color32 TextPressed = new Color32(255, 255, 255, 255);
        static readonly Color32 Disabled = new Color32(108, 110, 113, 255);

        /// <summary>開ける今の予定の行は、重ねたときとフォーカスのときに、地が明るくなる。開けない行は、変わらない。</summary>
        /// <param name="canOpen">今の予定が、行動に分けてあるか。</param>
        [UnityTest]
        public IEnumerator CurrentEntry_HoveredOrFocused_LiftsOnlyWhenOpenable([Values] bool canOpen)
        {
            if (canOpen) Act();
            yield return Sandbox.OpenAndWait();
            AssertColor(Sandbox.CurrentRow.resolvedStyle.backgroundColor, Lifted);

            yield return Sandbox.Hover(Sandbox.CurrentRow.Q(className: "plan-row__activity"));
            AssertColor(Sandbox.CurrentRow.resolvedStyle.backgroundColor, canOpen ? LiftedHover : Lifted);

            yield return Sandbox.Hover(Sandbox.Rows[0]);
            Sandbox.CurrentRow.Focus();
            yield return PlanSandbox.WaitFrames();
            AssertColor(Sandbox.CurrentRow.resolvedStyle.backgroundColor, canOpen ? LiftedHover : Lifted);
        }

        /// <summary>選んでいる札は、明るい地に白い文字で出る。選んでいない札は、地がなく、重ねると、文字が明るくなる。</summary>
        [UnityTest]
        public IEnumerator Tabs_SelectedAndHovered_ShowTheirColours()
        {
            yield return Sandbox.OpenAndWait();
            AssertColor(Sandbox.PlanTab.resolvedStyle.backgroundColor, Lifted);
            AssertColor(Sandbox.PlanTab.resolvedStyle.color, TextPressed);
            AssertColor(Sandbox.LogTab.resolvedStyle.backgroundColor, Clear);
            AssertColor(Sandbox.LogTab.resolvedStyle.color, TextMuted);

            yield return Sandbox.Hover(Sandbox.LogTab);
            AssertColor(Sandbox.LogTab.resolvedStyle.backgroundColor, Clear);
            AssertColor(Sandbox.LogTab.resolvedStyle.color, Text);

            yield return Sandbox.Hover(Sandbox.PlanTab);
            AssertColor(Sandbox.PlanTab.resolvedStyle.backgroundColor, Lifted);
            AssertColor(Sandbox.PlanTab.resolvedStyle.color, TextPressed);
        }

        /// <summary>作り直すボタンは、重ねると地が明るくなる。作り直している間は、沈んだ地に引いた色の文字で、薄くはならない。</summary>
        [UnityTest]
        public IEnumerator Remake_HoveredThenRemaking_ShowsItsColours()
        {
            yield return Sandbox.OpenAndWait();
            AssertColor(Sandbox.RemakeButton.resolvedStyle.backgroundColor, Lifted);
            AssertColor(Sandbox.RemakeButton.resolvedStyle.color, Text);

            yield return Sandbox.Hover(Sandbox.RemakeButton);
            AssertColor(Sandbox.RemakeButton.resolvedStyle.backgroundColor, LiftedHover);

            yield return Sandbox.Click(Sandbox.RemakeButton);
            AssertColor(Sandbox.RemakeButton.resolvedStyle.backgroundColor, Sunken);
            AssertColor(Sandbox.RemakeButton.resolvedStyle.color, TextMuted);
            Assert.That(Sandbox.RemakeButton.resolvedStyle.opacity, Is.EqualTo(1f));
        }

        /// <summary>作り直せないときのボタンは、沈んだ地に、押せない色の文字で出て、重ねても変わらない。</summary>
        [UnityTest]
        public IEnumerator Remake_Disabled_ShowsDisabledColours()
        {
            Sandbox.Source.CanRemake = false;
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Hover(Sandbox.RemakeButton);

            AssertColor(Sandbox.RemakeButton.resolvedStyle.backgroundColor, Sunken);
            AssertColor(Sandbox.RemakeButton.resolvedStyle.color, Disabled);
            Assert.That(Sandbox.RemakeButton.resolvedStyle.opacity, Is.EqualTo(1f));
        }

        /// <summary>面は幅 320px で、文字は 14px である。</summary>
        [UnityTest]
        public IEnumerator Surface_Open_HasDecidedSizes()
        {
            Act();
            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.Plan.layout.width, Is.EqualTo(320f).Within(0.5f));
            Assert.That(Sandbox.PlanTab.layout.height, Is.EqualTo(28f).Within(0.5f));
            Assert.That(Sandbox.CloseButton.layout.size, Is.EqualTo(new Vector2(28f, 28f)));
            Assert.That(Sandbox.RemakeButton.layout.height, Is.EqualTo(32f).Within(0.5f));
            Assert.That(Sandbox.RemakeButton.layout.width, Is.EqualTo(288f).Within(0.5f));
            Assert.That(Sandbox.List.layout.width, Is.EqualTo(304f).Within(0.5f));
            Assert.That(Sandbox.CurrentRow.layout.width, Is.EqualTo(304f).Within(0.5f));
            Assert.That(Sandbox.CurrentRow.Q<Label>(className: "plan-row__activity").resolvedStyle.fontSize, Is.EqualTo(14f));
            Assert.That(Sandbox.RemakeButton.resolvedStyle.fontSize, Is.EqualTo(14f));
        }

        void Act()
        {
            Sandbox.Source.Steps = LunchSteps();
            Sandbox.Source.CurrentStep = 2;
        }

        static void AssertColor(Color actual, Color32 expected)
        {
            Assert.That((Color32)actual, Is.EqualTo(expected));
        }
    }
}
