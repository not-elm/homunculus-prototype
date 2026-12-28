using System;
using System.Collections;
using System.Linq;
using Hmcs.Memory;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using static Hmcs.PlanView.Tests.Player.PlanScenes;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>「作り直す」で作り直しを頼むこと、作り直している間と作り直せないときは押せないこと、失敗の知らせ、閉じても続くことを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class PlanPanelRemakeTests : PlanSandboxTests
    {
        const string RetryNotice = "計画を作り直せませんでした。少し待ってから、もう一度試してください。";
        const string ConnectionNotice = "AI に接続できません。メニューから、ChatGPT とのつながりを確かめてください。";

        /// <summary>
        /// 「作り直す」を押すと、作り直しが 1 回だけ頼まれ、終わるまでは前の計画の予定と今している行動が出たままで、
        /// 終わると、予定が作り直した計画のものに替わり、また押せる。
        /// </summary>
        [UnityTest]
        public IEnumerator Remake_Clicked_AsksOnceAndShowsRemadePlan()
        {
            Sandbox.Source.Steps = LunchSteps();
            Sandbox.Source.CurrentStep = 2;
            yield return Sandbox.OpenAndWait();
            AssertCanRemake();

            yield return Sandbox.Click(Sandbox.RemakeButton);

            Assert.That(Sandbox.Source.RemakeCount, Is.EqualTo(1));
            AssertRemaking();
            Assert.That(Sandbox.RowTexts.Last(), Is.EqualTo(("15:00", "散歩する")));
            Assert.That(Sandbox.MarkDetail, Is.EqualTo("ソースを煮詰める"));

            Sandbox.Source.Complete(Remade());
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.RowTexts.Last(), Is.EqualTo(("16:00", "一緒に絵を描く")));
            AssertCanRemake();
            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.False);
        }

        /// <summary>「ログ」を出しているときは、「作り直す」は出ていない。</summary>
        [UnityTest]
        public IEnumerator Log_Shown_HidesRemake()
        {
            yield return Sandbox.OpenAndWait();
            Assert.That(PlanSandbox.IsShown(Sandbox.RemakeButton), Is.True);

            yield return Sandbox.Click(Sandbox.LogTab);

            Assert.That(PlanSandbox.IsShown(Sandbox.RemakeButton), Is.False);
        }

        /// <summary>作り直している間に「ログ」に切り替えても、作り直しは続き、「計画」に戻すと、作り直した計画の予定が出ていて、また押せる。</summary>
        [UnityTest]
        public IEnumerator Remake_ThenSwitchToLog_KeepsRemaking()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            yield return Sandbox.Click(Sandbox.LogTab);
            Sandbox.Source.Complete(Remade());
            yield return PlanSandbox.WaitFrames();
            yield return Sandbox.Click(Sandbox.PlanTab);

            Assert.That(Sandbox.Source.CancelledCount, Is.EqualTo(0));
            Assert.That(Sandbox.RowTexts.Last(), Is.EqualTo(("16:00", "一緒に絵を描く")));
            AssertCanRemake();
        }

        /// <summary>作り直しの答えが届いていない間に、もう一度押そうとしても、作り直しは 1 回しか頼まれない。</summary>
        [UnityTest]
        public IEnumerator Remake_ClickedTwice_AsksOnce()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            yield return Sandbox.Click(Sandbox.RemakeButton);
            yield return Sandbox.Submit(Sandbox.RemakeButton);

            Assert.That(Sandbox.Source.RemakeCount, Is.EqualTo(1));
            AssertRemaking();
        }

        /// <summary>
        /// 会話から始まった作り直しの答えを待っている間に開くと、押せず、作り直していることが出ている。
        /// 失敗で終わっても、知らせは出ず、押せるように戻る。
        /// </summary>
        [UnityTest]
        public IEnumerator Open_RemakingElsewhere_DisablesRemakeUntilItEnds()
        {
            Sandbox.Source.IsRemakingElsewhere = true;
            yield return Sandbox.OpenAndWait();
            AssertRemaking();

            yield return Sandbox.Click(Sandbox.RemakeButton);
            Assert.That(Sandbox.Source.RemakeCount, Is.EqualTo(0));

            Sandbox.Source.IsRemakingElsewhere = false;
            yield return PlanSandbox.WaitFrames();

            AssertCanRemake();
            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.False);
        }

        /// <summary>1 日が失敗で止まっているときは、止まる前の計画の予定は出ているが、「作り直す」は押せない。</summary>
        [UnityTest]
        public IEnumerator Open_DayStopped_DisablesRemake()
        {
            Sandbox.Source.CanRemake = false;

            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            Assert.That(Sandbox.Rows.Count, Is.EqualTo(3));
            Assert.That(Sandbox.RemakeButton.enabledSelf, Is.False);
            Assert.That(Sandbox.RemakeButton.text, Is.EqualTo("作り直す"));
            Assert.That(Sandbox.Source.RemakeCount, Is.EqualTo(0));
        }

        /// <summary>計画がまだないときは、「作り直す」は押せない。計画の日が終わったあとも、同じである。</summary>
        /// <param name="hasEndedPlan">日の終わった計画が残っているか。</param>
        [UnityTest]
        public IEnumerator Open_NoPlan_DisablesRemake([Values] bool hasEndedPlan)
        {
            if (hasEndedPlan) Sandbox.Now = At(14, 4, 5);
            else Sandbox.Source.Plan = null;

            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            Assert.That(Sandbox.RemakeButton.enabledSelf, Is.False);
            Assert.That(Sandbox.Source.RemakeCount, Is.EqualTo(0));
        }

        /// <summary>作り直しが失敗すると、失敗の種類に合った知らせが出て、予定は前の計画のままで、また押せる。</summary>
        /// <param name="notice">持ち主が決めた、知らせの文。</param>
        [UnityTest]
        public IEnumerator Remake_Fails_ShowsNoticeAndKeepsPlan([Values(RetryNotice, ConnectionNotice)] string notice)
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            Sandbox.Source.Fail(new PlanRemakeFailedException(notice, new InvalidOperationException()));
            yield return PlanSandbox.WaitFrames();

            var entryColor = Sandbox.Rows[2].Q(className: "plan-row__activity").resolvedStyle.color;
            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.True);
            Assert.That(Sandbox.Notice.text, Is.EqualTo(notice));
            Assert.That(Sandbox.Notice.resolvedStyle.color, Is.Not.EqualTo(entryColor));
            Assert.That(Sandbox.RowTexts.Last(), Is.EqualTo(("15:00", "散歩する")));
            AssertCanRemake();
        }

        /// <summary>知らせが出ているときに「作り直す」を押すと、知らせは消え、作り直していることが出る。</summary>
        [UnityTest]
        public IEnumerator Remake_ClickedAfterNotice_HidesNotice()
        {
            yield return FailRemake();

            yield return Sandbox.Click(Sandbox.RemakeButton);

            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.False);
            AssertRemaking();
            Assert.That(Sandbox.Source.RemakeCount, Is.EqualTo(2));
        }

        /// <summary>知らせは、「ログ」を出している間は出ず、画面を閉じると消える。</summary>
        [UnityTest]
        public IEnumerator Notice_ShownOnlyOnPlanUntilClosed()
        {
            yield return FailRemake();

            yield return Sandbox.Click(Sandbox.LogTab);
            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.False);
            yield return Sandbox.Click(Sandbox.PlanTab);
            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.True);

            yield return Sandbox.Click(Sandbox.CloseButton);
            yield return Sandbox.OpenAndWait();

            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.False);
        }

        /// <summary>途中で閉じても、作り直しは取り消されず、終わったあとで開き直すと、作り直した計画の予定が出ている。</summary>
        [UnityTest]
        public IEnumerator Close_WhileRemaking_KeepsRemaking()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            yield return Sandbox.Click(Sandbox.CloseButton);
            Assert.That(Sandbox.Source.CancelledCount, Is.EqualTo(0));
            yield return Sandbox.OpenAndWait();
            AssertRemaking();
            yield return Sandbox.Click(Sandbox.CloseButton);
            Sandbox.Source.Complete(Remade());
            yield return Sandbox.OpenAndWait();

            Assert.That(Sandbox.Source.CancelledCount, Is.EqualTo(0));
            Assert.That(Sandbox.RowTexts.Last(), Is.EqualTo(("16:00", "一緒に絵を描く")));
            AssertCanRemake();
        }

        /// <summary>途中で閉じた作り直しが失敗しても、開き直した画面に、知らせは出ない。</summary>
        [UnityTest]
        public IEnumerator Remake_FailsAfterReopen_ShowsNoNotice()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);
            yield return Sandbox.Click(Sandbox.CloseButton);
            yield return Sandbox.OpenAndWait();

            Sandbox.Source.Fail(new PlanRemakeFailedException(RetryNotice, new InvalidOperationException()));
            yield return PlanSandbox.WaitFrames();

            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.False);
            AssertCanRemake();
        }

        /// <summary>思わぬ失敗では、決まった知らせを出し、失敗の種類だけを開発用のログに残す。失敗の文は出さない。</summary>
        [UnityTest]
        public IEnumerator Remake_FailsUnexpectedly_ShowsDefaultNoticeAndLogs()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            LogAssert.Expect(LogType.Error, "[PlanView] 計画を作り直せなかった（NotSupportedException）。");
            Sandbox.Source.Fail(new NotSupportedException("思わぬ失敗"));
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.Notice.text, Is.EqualTo("計画を作り直せませんでした。"));
            AssertCanRemake();
        }

        /// <summary>取り消しで終わった作り直しでは、知らせを出さない。</summary>
        [UnityTest]
        public IEnumerator Remake_Cancelled_ShowsNoNotice()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);

            Sandbox.Source.Fail(new OperationCanceledException());
            yield return PlanSandbox.WaitFrames();

            Assert.That(PlanSandbox.IsShown(Sandbox.Notice), Is.False);
            AssertCanRemake();
        }

        IEnumerator FailRemake()
        {
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.RemakeButton);
            Sandbox.Source.Fail(new PlanRemakeFailedException(RetryNotice, new InvalidOperationException()));
            yield return PlanSandbox.WaitFrames();
        }

        void AssertCanRemake()
        {
            Assert.That(Sandbox.RemakeButton.enabledSelf, Is.True);
            Assert.That(Sandbox.RemakeButton.text, Is.EqualTo("作り直す"));
        }

        void AssertRemaking()
        {
            Assert.That(Sandbox.RemakeButton.enabledSelf, Is.False);
            Assert.That(Sandbox.RemakeButton.text, Is.EqualTo("作り直しています…"));
        }

        static DailyPlan Remade()
        {
            return Plan((At(13, 9), "本を読む"), (At(13, 12), "昼食にパスタを作る"), (At(13, 16), "一緒に絵を描く"));
        }
    }
}
