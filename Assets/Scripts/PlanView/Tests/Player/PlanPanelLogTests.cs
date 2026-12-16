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
    /// <summary>札で「計画」と「ログ」を切り替えること、記録が起きた順に並ぶこと、詳しい中身のある記録がその場で開くこと、記録がないときを確かめる。</summary>
    [UnityPlatform(RuntimePlatform.WindowsEditor, RuntimePlatform.OSXEditor)]
    public sealed class PlanPanelLogTests : PlanSandboxTests
    {
        /// <summary>「ログ」の札を押すと、「ログ」の札が選ばれ、同じ画面の中で、予定の代わりに記録が出る。「計画」の札で戻る。</summary>
        [UnityTest]
        public IEnumerator Tabs_Clicked_SwitchContentsInPlace()
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();
            var panels = Sandbox.PanelCount;
            AssertShown(false);

            yield return Sandbox.Click(Sandbox.LogTab);
            AssertShown(true);
            Assert.That(Sandbox.PanelCount, Is.EqualTo(panels));
            Assert.That(
                Sandbox.LogTab.resolvedStyle.backgroundColor, Is.Not.EqualTo(Sandbox.PlanTab.resolvedStyle.backgroundColor));

            yield return Sandbox.Click(Sandbox.PlanTab);
            AssertShown(false);
            Assert.That(Sandbox.Rows.Count, Is.EqualTo(3));
        }

        /// <summary>札は、フォーカスを当てて決定のキーを押しても選べる。</summary>
        [UnityTest]
        public IEnumerator Tabs_Submitted_Switch()
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Submit(Sandbox.LogTab);
            AssertShown(true);

            yield return Sandbox.Submit(Sandbox.PlanTab);
            AssertShown(false);
        }

        /// <summary>「ログ」を出したまま閉じて、開き直すと、「計画」が出ている。</summary>
        [UnityTest]
        public IEnumerator Reopen_AfterLog_ShowsPlan()
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);

            yield return Sandbox.Click(Sandbox.CloseButton);
            yield return Sandbox.OpenAndWait();

            AssertShown(false);
        }

        /// <summary>記録が、起きた順に、時刻、要約、補足を並べて出る。補足のない記録は、補足を出さない。</summary>
        [UnityTest]
        public IEnumerator Log_FourRecords_ListsThemInOrder()
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.LogTab);

            Assert.That(Sandbox.LogTexts, Is.EqualTo(new[]
            {
                ("08:52", "今日の計画を作った", "予定 3 件"),
                ("09:00", "開始: ご飯を食べる", null),
                ("09:40", "終了: ご飯を食べる", "終えた・40 分"),
                ("12:45", "計画を作り直した", "会話から・残り 2 件 → 2 件")
            }));
            Assert.That(PlanSandbox.IsShown(Sandbox.Empty), Is.False);
        }

        /// <summary>行動をしているときは、その行動を始めたことの行に、していることが分かる補足が付く。同じ行動を表す行は、ほかに出ない。</summary>
        [UnityTest]
        public IEnumerator Log_Acting_MarksItsStartRow()
        {
            var start = LunchStart();
            Sandbox.Source.Records = MorningRecords().Append(start).ToArray();
            Sandbox.Source.RunningStart = start;
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.LogTab);

            Assert.That(Sandbox.LogTexts.Count(), Is.EqualTo(5));
            Assert.That(Sandbox.LogTexts.Last(), Is.EqualTo(("13:10", "開始: ご飯を食べる", "しています")));
            Assert.That(Sandbox.LogTexts.Count(texts => texts.Note == "しています"), Is.EqualTo(1));
        }

        /// <summary>
        /// 開いている間に、今している行動が終わると、始めたことの行から補足が消え、終わったことの行が足される。
        /// 補足は、記録が増えるのを待たずに、今している行動がなくなったときに消える。
        /// </summary>
        [UnityTest]
        public IEnumerator Log_ActingEnds_DropsMarkAndAddsEnd()
        {
            var start = LunchStart();
            Sandbox.Source.Records = MorningRecords().Append(start).ToArray();
            Sandbox.Source.RunningStart = start;
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);

            Sandbox.Source.RunningStart = null;
            yield return PlanSandbox.WaitFrames();
            Assert.That(Sandbox.LogTexts.Last(), Is.EqualTo(("13:10", "開始: ご飯を食べる", (string)null)));

            Sandbox.Source.Records = Sandbox.Source.Records
                .Append(Record(At(13, 13, 40), "終了: ご飯を食べる", "終えた・30 分"))
                .ToArray();
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.LogTexts.Skip(4), Is.EqualTo(new[]
            {
                ("13:10", "開始: ご飯を食べる", null), ("13:40", "終了: ご飯を食べる", "終えた・30 分")
            }));
        }

        /// <summary>終わったことの記録がない行動でも、今している行動でなければ、始めたことの行に補足は付かない。</summary>
        [UnityTest]
        public IEnumerator Log_ClosedMidAction_ShowsStartWithoutMark()
        {
            Sandbox.Source.Records = MorningRecords().Append(LunchStart()).ToArray();
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.LogTab);

            Assert.That(Sandbox.LogTexts.Last(), Is.EqualTo(("13:10", "開始: ご飯を食べる", (string)null)));
            Assert.That(Sandbox.LogTexts.Count(texts => texts.Note == "しています"), Is.Zero);
        }

        /// <summary>補足のない記録は、補足を出さない。控えめな記録と、失敗の記録は、見分けられる。</summary>
        [UnityTest]
        public IEnumerator Log_QuietAndFailedRecords_AreTold()
        {
            Sandbox.Source.Records = new[]
            {
                Record(At(13, 9), "開始: 本を読む"),
                Record(At(13, 10), "終了: パスタをゆでる", "途中でやめた・20 分", ActivityTone.Quiet),
                Record(At(13, 11), "終了: 夕食を食べる", "失敗した・1 分未満", ActivityTone.Failed)
            };
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.LogTab);

            var rows = Sandbox.LogRows;
            Assert.That(Sandbox.LogTexts.First().Note, Is.Null);
            Assert.That(rows.Select(row => row.ClassListContains("log-row--thin")), Is.EqualTo(new[] { false, true, false }));
            Assert.That(rows[2].Q(className: "log-row__sub").ClassListContains("log-row__sub--notice"), Is.True);
            Assert.That(ColorOf(rows[2], "log-row__sub"), Is.Not.EqualTo(ColorOf(rows[1], "log-row__sub")));
            Assert.That(ColorOf(rows[1], "log-row__summary"), Is.Not.EqualTo(ColorOf(rows[0], "log-row__summary")));
        }

        /// <summary>記録が多いときは、高さが上限で止まり、いちばん新しい記録が見えていて、前の記録は、縦に送ると読める。</summary>
        [UnityTest]
        public IEnumerator Log_ManyRecords_StaysInLimitAndShowsNewest()
        {
            Sandbox.Source.Records = ManyRecords(30);
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.LogTab);

            Assert.That(Sandbox.Log.layout.height, Is.EqualTo(360f).Within(0.5f));
            Assert.That(PlanSandbox.IsInView(Sandbox.Log, Sandbox.LogRows.Last()), Is.True);
            Assert.That(PlanSandbox.IsInView(Sandbox.Log, Sandbox.LogRows.First()), Is.False);
            Assert.That(Sandbox.Log.verticalScroller.highValue, Is.GreaterThan(0f));
        }

        /// <summary>いちばん新しい記録が見えているときに記録が増えると、足された記録が見えている。</summary>
        [UnityTest]
        public IEnumerator Records_GrowWhileAtEnd_KeepNewestInView()
        {
            Sandbox.Source.Records = ManyRecords(30);
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);

            Sandbox.Source.Records = ManyRecords(32);
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.LogRows.Count, Is.EqualTo(32));
            Assert.That(PlanSandbox.IsInView(Sandbox.Log, Sandbox.LogRows.Last()), Is.True);
        }

        /// <summary>上へ送って前の記録を読んでいるときに記録が増えても、見えている場所は動かない。</summary>
        [UnityTest]
        public IEnumerator Records_GrowWhileReadingOlder_KeepPlace()
        {
            Sandbox.Source.Records = ManyRecords(30);
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);
            Sandbox.Log.scrollOffset = new Vector2(0f, 100f);
            yield return PlanSandbox.WaitFrames();

            Sandbox.Source.Records = ManyRecords(32);
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.LogRows.Count, Is.EqualTo(32));
            Assert.That(Sandbox.Log.scrollOffset.y, Is.EqualTo(100f).Within(0.5f));
        }

        /// <summary>日が変わって、持ち主の記録が新しい日のものに替わると、前の日の記録は出なくなる。</summary>
        [UnityTest]
        public IEnumerator Records_ReplacedForNewDay_ShowOnlyNewDay()
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);

            Sandbox.Now = At(14, 4, 5);
            Sandbox.Source.Records = new[] { Record(At(14, 4, 2), "今日の計画を作った", "予定 2 件") };
            yield return PlanSandbox.WaitFrames();

            Assert.That(Sandbox.LogTexts, Is.EqualTo(new[] { ("04:02", "今日の計画を作った", "予定 2 件") }));
        }

        /// <summary>詳しい中身のある記録の行を押すと、同じ行の中に中身が出て、印が上向きに変わる。もう一度押すと閉じる。</summary>
        [UnityTest]
        public IEnumerator Record_WithDetailsClicked_TogglesDetailsInPlace()
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.LogRows[3]), Is.True);
            Assert.That(PlanSandbox.IsOpenMarkUp(Sandbox.LogRows[3]), Is.False);

            yield return Sandbox.Click(Sandbox.LogRows[3].Q(className: "log-row__summary"));
            AssertRemadeRecordIsOpen(Sandbox.LogRows[3]);

            yield return Sandbox.Click(Sandbox.LogRows[3].Q(className: "log-row__summary"));

            Assert.That(Sandbox.LogRows[3].ClassListContains("log-row--open"), Is.False);
            Assert.That(TextsOf(Sandbox.LogRows[3], "log-detail__text"), Is.Empty);
            Assert.That(Sandbox.LogTexts.Last(), Is.EqualTo(("12:45", "計画を作り直した", "会話から・残り 2 件 → 2 件")));
        }

        /// <summary>詳しい中身のない記録の行には、今している行動の行も含めて、印がなく、押しても何も起きない。</summary>
        [UnityTest]
        public IEnumerator Record_WithoutDetailsClicked_DoesNothing()
        {
            var start = LunchStart();
            Sandbox.Source.Records = MorningRecords().Append(start).ToArray();
            Sandbox.Source.RunningStart = start;
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.LogRows[2]), Is.False);
            Assert.That(PlanSandbox.HasOpenMark(Sandbox.LogRows[4]), Is.False);

            yield return Sandbox.Click(Sandbox.LogRows[2]);
            yield return Sandbox.Click(Sandbox.LogRows[4]);

            Assert.That(Sandbox.LogRows.Any(row => row.ClassListContains("log-row--open")), Is.False);
            Assert.That(Sandbox.LogRows.Count, Is.EqualTo(5));
        }

        /// <summary>記録の行は、フォーカスを当てて決定のキーを押しても開閉でき、開いたあとも、同じ行にフォーカスがある。</summary>
        [UnityTest]
        public IEnumerator Record_Submitted_TogglesDetails()
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);

            yield return Sandbox.Submit(Sandbox.LogRows[3]);
            Assert.That(Sandbox.LogRows[3].ClassListContains("log-row--open"), Is.True);
            Assert.That(Sandbox.FocusedInPlan, Is.SameAs(Sandbox.LogRows[3]));

            yield return Sandbox.Submit(Sandbox.LogRows[3]);
            Assert.That(Sandbox.LogRows[3].ClassListContains("log-row--open"), Is.False);
        }

        /// <summary>開いた行は、記録が増えても開いたままで、「計画」に切り替えるか、画面を閉じると、閉じる。</summary>
        /// <param name="closesPanel">画面を閉じて開き直すか。偽なら、「計画」に切り替えて戻す。</param>
        [UnityTest]
        public IEnumerator Record_Opened_ClosesOnLeavingLog([Values] bool closesPanel)
        {
            Sandbox.Source.Records = MorningRecords();
            yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);
            yield return Sandbox.Click(Sandbox.LogRows[3].Q(className: "log-row__summary"));

            Sandbox.Source.Records = Sandbox.Source.Records.Append(LunchStart()).ToArray();
            yield return PlanSandbox.WaitFrames();
            Assert.That(Sandbox.LogRows[3].ClassListContains("log-row--open"), Is.True);

            yield return Sandbox.Click(closesPanel ? Sandbox.CloseButton : Sandbox.PlanTab);
            if (closesPanel) yield return Sandbox.OpenAndWait();
            yield return Sandbox.Click(Sandbox.LogTab);

            Assert.That(Sandbox.LogRows.Count, Is.EqualTo(5));
            Assert.That(Sandbox.LogRows.Any(row => row.ClassListContains("log-row--open")), Is.False);
        }

        /// <summary>記録が 1 つもないときは、記録がまだないことが出る。記録ができると、記録が出る。</summary>
        [UnityTest]
        public IEnumerator Log_NoRecords_ShowsThatThereAreNoneUntilOneIsMade()
        {
            yield return Sandbox.OpenAndWait();

            yield return Sandbox.Click(Sandbox.LogTab);
            Assert.That(PlanSandbox.IsShown(Sandbox.Empty), Is.True);
            Assert.That(Sandbox.Empty.text, Is.EqualTo("まだ記録がありません。"));
            Assert.That(PlanSandbox.IsShown(Sandbox.Log), Is.False);

            Sandbox.Source.Records = new[] { Record(At(13, 13, 21), "今日の計画を作った", "予定 3 件") };
            yield return PlanSandbox.WaitFrames();

            Assert.That(PlanSandbox.IsShown(Sandbox.Empty), Is.False);
            Assert.That(Sandbox.LogTexts, Is.EqualTo(new[] { ("13:21", "今日の計画を作った", "予定 3 件") }));
        }

        void AssertShown(bool log)
        {
            Assert.That(Sandbox.LogTab.ClassListContains("plan-tab--selected"), Is.EqualTo(log));
            Assert.That(Sandbox.PlanTab.ClassListContains("plan-tab--selected"), Is.EqualTo(!log));
            Assert.That(PlanSandbox.IsShown(Sandbox.List), Is.EqualTo(!log));
            Assert.That(PlanSandbox.IsShown(Sandbox.Log), Is.EqualTo(log));
        }

        static void AssertRemadeRecordIsOpen(VisualElement row)
        {
            Assert.That(row.ClassListContains("log-row--open"), Is.True);
            Assert.That(PlanSandbox.IsOpenMarkUp(row), Is.True);
            Assert.That(
                TextsOf(row, "log-row__sub"), Is.EqualTo(new[] { "会話から・残り 2 件 → 2 件", "16 時に一緒に絵を描く約束をした" }));
            Assert.That(TextsOf(row, "log-detail__label"), Is.EqualTo(new[] { "15:00", "16:00" }));
            Assert.That(TextsOf(row, "log-detail__text"), Is.EqualTo(new[] { "近所を散歩する", "一緒に絵を描く" }));
        }

        static Color ColorOf(VisualElement row, string className)
        {
            return row.Q(className: className).resolvedStyle.color;
        }

        static string[] TextsOf(VisualElement row, string className)
        {
            return row.Query<Label>(className: className).ToList().Select(label => label.text).ToArray();
        }
    }
}
