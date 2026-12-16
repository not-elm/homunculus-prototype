using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using static Hmcs.PlanView.Tests.Player.PlanScenes;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>今している行動が今の予定の中に出ることと、今の予定を押すと、その場で行動の一覧が開くことを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class PlanPanelNowTests : PlanSandboxTests
    {
        /// <summary>行動しているときは、今の予定の行の中に、「いま」の札と、することの文と、時刻の範囲が出る。</summary>
        [UnityTest]
        public IEnumerator Open_Acting_ShowsCurrentStepInCurrentEntry()
        {
            Act(2);

            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.CurrentRow.Contains(Sandbox.Mark), Is.True);
            Assert.That(PlanSandbox.TextOf(Sandbox.Mark, "plan-now__label"), Is.EqualTo("いま"));
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("ソースを煮詰める"));
            Assert.That(Sandbox.MarkSpan, Is.EqualTo("13:10～13:40"));
        }

        /// <summary>開いたまま次の行動に移ると、「いま」の札の横が、次の行動と、その時刻に替わる。</summary>
        [UnityTest]
        public IEnumerator Step_MovesWhileOpen_ShowsNextStep()
        {
            Act(2);
            yield return Sandbox.OpenAndWait();

            Sandbox.Now = At(13, 13, 40);
            Sandbox.Source.CurrentStep = 3;
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.MarkDetail, Is.EqualTo("盛り付けて食べる"));
            Assert.That(Sandbox.MarkSpan, Is.EqualTo("13:40～14:30"));
        }

        /// <summary>予定を行動に分けている間は、今の予定の行の中に、「いま」の札と、次にすることを考えていることが出る。</summary>
        [UnityTest]
        public IEnumerator Open_Decomposing_ShowsThinking()
        {
            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.CurrentRow.Contains(Sandbox.Mark), Is.True);
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("次にすることを考えています…"));
            Assert.That(Sandbox.MarkSpan, Is.Null);
        }

        /// <summary>1 日を回していて、最初の予定が始まる前は、予定の並びのいちばん上に、「いま」の札と、最初の予定を待っていることが出る。</summary>
        [UnityTest]
        public IEnumerator Open_BeforeFirstEntryWhileRunning_ShowsWaitingOnTop()
        {
            Sandbox.Now = At(13, 8);

            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.List.contentContainer[0], Is.SameAs(Sandbox.WaitRow));
            Assert.That(Sandbox.WaitRow.Contains(Sandbox.Mark), Is.True);
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("最初の予定を待っています"));
            Assert.That(Sandbox.WaitRow.worldBound.yMax, Is.LessThanOrEqualTo(Sandbox.Rows[0].worldBound.yMin + 0.5f));
        }

        /// <summary>1 日が止まっているときは、今の予定は目立つが、「いま」の札も、行動も、考えていることも出ない。</summary>
        [UnityTest]
        public IEnumerator Open_DayStopped_ShowsNoMark()
        {
            Act(2);
            Sandbox.Source.CanRemake = false;

            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.CurrentRow, Is.Not.Null);
            Assert.That(Sandbox.Mark, Is.Null);
            Assert.That(Sandbox.WaitRow, Is.Null);
        }

        /// <summary>
        /// 今の予定の行を押すと、同じ行の中に行動が並ぶ。済んだ行動は控えめに出て、今している行動に「いま」の札が付き、
        /// これからの行動に始まる時刻が添えてある。印は上向きに変わり、ほかの画面は増えない。
        /// </summary>
        [UnityTest]
        public IEnumerator CurrentEntry_Clicked_OpensStepsInPlace()
        {
            Act(2);
            yield return Sandbox.OpenAndWait();
            var panels = Sandbox.PanelCount;
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.CurrentRow), Is.True);
            Assert.That(PlanSandbox.IsOpenMarkUp(Sandbox.CurrentRow), Is.False);

            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            var steps = Sandbox.StepRows;
            Assert.That(steps.Select(DetailOf), Is.EqualTo(new[]
            {
                "材料を切る", "パスタをゆでる", "ソースを煮詰める", "盛り付けて食べる", "皿を洗う"
            }));
            Assert.That(steps.Select(step => step.ClassListContains("plan-step--past")), Is.EqualTo(new[] { true, true, false, false, false }));
            Assert.That(steps[2], Is.SameAs(Sandbox.Mark));
            Assert.That(Sandbox.MarkSpan, Is.EqualTo("13:10～13:40"));
            Assert.That(steps.Select(step => PlanSandbox.TextOf(step, "plan-step__time")), Is.EqualTo(new[] { null, null, null, "13:40", "14:30" }));
            Assert.That(Sandbox.CurrentRow.Contains(steps[0]), Is.True);
            Assert.That(PlanSandbox.IsOpenMarkUp(Sandbox.CurrentRow), Is.True);
            Assert.That(Sandbox.PanelCount, Is.EqualTo(panels));
        }

        /// <summary>行動の一覧が開いているときに、もう一度押すと閉じ、今している行動 1 つだけが出る。</summary>
        [UnityTest]
        public IEnumerator CurrentEntry_ClickedAgain_ClosesSteps()
        {
            Act(2);
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            Assert.That(Sandbox.StepRows, Is.Empty);
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("ソースを煮詰める"));
            Assert.That(PlanSandbox.IsOpenMarkUp(Sandbox.CurrentRow), Is.False);
        }

        /// <summary>フォーカスを当てて決定のキーを押しても、開閉できる。</summary>
        [UnityTest]
        public IEnumerator CurrentEntry_Submitted_TogglesSteps()
        {
            Act(2);
            yield return Sandbox.OpenAndWait();
            Assert.That(Sandbox.CurrentRow.focusable, Is.True);

            yield return Sandbox.Submit(Sandbox.CurrentRow);
            Assert.That(Sandbox.StepRows.Count, Is.EqualTo(5));
            Assert.That(Sandbox.FocusedInPlan, Is.SameAs(Sandbox.CurrentRow));

            yield return Sandbox.Submit(Sandbox.CurrentRow);
            Assert.That(Sandbox.StepRows, Is.Empty);
        }

        /// <summary>行動の一覧を開いたまま画面を閉じて、開き直すと、一覧は閉じている。</summary>
        [UnityTest]
        public IEnumerator Reopen_AfterExpanding_ShowsStepsClosed()
        {
            Act(2);
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            yield return Sandbox.Click(Sandbox.CloseButton);
            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.StepRows, Is.Empty);
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("ソースを煮詰める"));
        }

        /// <summary>行動の一覧を開いたまま、今の予定が次の予定に移ると、一覧は閉じている。次の予定を分け終えても、閉じたままである。</summary>
        [UnityTest]
        public IEnumerator CurrentEntry_MovesWhileExpanded_ClosesSteps()
        {
            Act(4);
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            Sandbox.Now = At(13, 15);
            Sandbox.Source.CurrentStep = -1;
            yield return PlanSandbox.WaitFrames();
            Assert.That(Sandbox.StepRows, Is.Empty);
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.CurrentRow), Is.False);
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("次にすることを考えています…"));

            Sandbox.Source.Steps = Steps(At(14, 4), (At(13, 15), "靴を履く"), (At(13, 15, 10), "公園まで歩く"));
            Sandbox.Source.CurrentStep = 0;
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.StepRows, Is.Empty);
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("靴を履く"));
        }

        /// <summary>今の予定が行動に分けてない間は、印がなく、押しても何も起きない。</summary>
        [UnityTest]
        public IEnumerator CurrentEntry_NotDecomposed_CannotBeOpened()
        {
            yield return Sandbox.OpenAndWait();
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.CurrentRow), Is.False);
            Assert.That(Sandbox.CurrentRow.focusable, Is.False);

            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            Assert.That(Sandbox.StepRows, Is.Empty);
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("次にすることを考えています…"));
        }

        /// <summary>済んだ予定か、これからの予定の行を押しても、何も起きない。</summary>
        [UnityTest]
        public IEnumerator OtherEntries_Clicked_DoNothing()
        {
            Act(2);
            yield return Sandbox.OpenAndWait();
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.Rows[0]), Is.False);
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.Rows[2]), Is.False);

            yield return Sandbox.Click(Sandbox.Rows[0]);
            yield return Sandbox.Click(Sandbox.Rows[2]);

            Assert.That(Sandbox.StepRows, Is.Empty);
            Assert.That(Sandbox.Rows.Count, Is.EqualTo(3));
        }

        /// <summary>行動をしていないときに開くと、考えていることが、済んだ行動と、これからの行動の間に出る。</summary>
        [UnityTest]
        public IEnumerator CurrentEntry_ClickedBetweenSteps_ShowsThinkingBetweenPastAndAhead()
        {
            Sandbox.Now = At(13, 13, 10);
            Sandbox.Source.Steps = LunchSteps();
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            var steps = Sandbox.StepRows;
            Assert.That(steps.Count, Is.EqualTo(6));
            Assert.That(steps[2], Is.SameAs(Sandbox.Mark));
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("次にすることを考えています…"));
            Assert.That(steps.Take(2).All(step => step.ClassListContains("plan-step--past")), Is.True);
        }

        /// <summary>開くと高さの上限を超えるときは、画面は上限より高くならず、今している行動が見えていて、ほかは縦に送ると読める。</summary>
        [UnityTest]
        public IEnumerator CurrentEntry_OpenedWithManySteps_StaysInLimitAndShowsCurrentStep()
        {
            Sandbox.Source.Steps = Steps(
                At(13, 15), Enumerable.Range(0, 30).Select(index => (At(13, 12).AddMinutes(5 * index), $"行動 {index + 1}")).ToArray());
            Sandbox.Source.CurrentStep = 16;
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.MarkDetail, Is.EqualTo("行動 17"));
            Assert.That(Sandbox.List.layout.height, Is.EqualTo(360f).Within(0.5f));
            Assert.That(PlanSandbox.IsInView(Sandbox.List, Sandbox.Mark), Is.True);
            Assert.That(Sandbox.List.verticalScroller.highValue, Is.GreaterThan(0f));
            Assert.That(Sandbox.Plan.worldBound.yMax, Is.LessThanOrEqualTo(Sandbox.PanelSize.y + 0.5f));
        }

        /// <summary>行動の一覧を開いたまま行動が移ると、「いま」の札が次の行動に移る。</summary>
        [UnityTest]
        public IEnumerator Step_MovesWhileExpanded_MovesMark()
        {
            Act(2);
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.CurrentRow.Q(className: "plan-row__activity"));

            Sandbox.Now = At(13, 13, 40);
            Sandbox.Source.CurrentStep = 3;
            yield return PlanSandbox.WaitFrames();

            var steps = Sandbox.StepRows;
            Assert.That(steps[3], Is.SameAs(Sandbox.Mark));
            Assert.That(steps.Take(3).All(step => step.ClassListContains("plan-step--past")), Is.True);
        }

        void Act(int step)
        {
            Sandbox.Source.Steps = LunchSteps();
            Sandbox.Source.CurrentStep = step;
        }

        static string DetailOf(VisualElement step)
        {
            return PlanSandbox.TextOf(step, "plan-step__detail") ?? PlanSandbox.TextOf(step, "plan-now__detail");
        }
    }
}
