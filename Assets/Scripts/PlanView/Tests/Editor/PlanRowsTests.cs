using System;
using System.Linq;
using Hmcs.Memory;
using NUnit.Framework;
using static Hmcs.PlanView.Tests.Editor.PlanSamples;

namespace Hmcs.PlanView.Tests.Editor
{
    /// <summary>「計画」の行の並び、時刻の文、済んだ・今・これからの見分け、行の広さを確かめる。</summary>
    public sealed class PlanRowsTests
    {
        static PlanStep[] NoSteps => Array.Empty<PlanStep>();

        /// <summary>すべての予定が、始まる時刻の早い順に、時刻の文とすることの文を持つ行になる。</summary>
        [Test]
        public void Create_ThreeEntries_MakesRowsInOrder()
        {
            var table = PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(13, 13, 20));

            Assert.That(
                table.Rows.Select(row => (row.TimeText, row.Activity)),
                Is.EqualTo(new[] { ("09:00", "本を読む"), ("12:00", "昼食を作る"), ("15:00", "散歩する") }));
        }

        /// <summary>計画の日付の次の日に始まる予定は、時刻の文に「翌」が付く。</summary>
        [Test]
        public void Create_EntryOnNextDay_MarksTimeAsNextDay()
        {
            var plan = Plan((At(13, 9), "本を読む"), (At(13, 23), "夜更かしする"), (At(14, 1), "眠る"));

            var table = PlanRows.Create(plan, NoSteps, -1, true, At(13, 10));

            Assert.That(table.Rows.Select(row => row.TimeText), Is.EqualTo(new[] { "09:00", "23:00", "翌 01:00" }));
        }

        /// <summary>今の時刻を含む予定が今の予定に、それより前が済んだものに、後がこれからのものになる。</summary>
        [Test]
        public void Create_AtNoon_TellsPastNowAndAhead()
        {
            var table = PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(13, 13, 20));

            Assert.That(table.CurrentIndex, Is.EqualTo(1));
            Assert.That(
                table.Rows.Select(row => row.Phase), Is.EqualTo(new[] { PlanPhase.Past, PlanPhase.Now, PlanPhase.Ahead }));
        }

        /// <summary>予定が始まる時刻ちょうどに、その予定が今の予定になる。</summary>
        [Test]
        public void Create_AtStartOfEntry_MakesItCurrent()
        {
            Assert.That(PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(13, 15)).CurrentIndex, Is.EqualTo(2));
            Assert.That(PlanRows.CurrentIndexOf(ThreeEntries(), At(13, 14, 59)), Is.EqualTo(1));
        }

        /// <summary>最初の予定が始まる前は、今の予定がなく、どの予定もこれからのものになる。</summary>
        [Test]
        public void Create_BeforeFirstEntry_HasNoCurrentEntry()
        {
            var table = PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(13, 8));

            Assert.That(table.CurrentIndex, Is.EqualTo(-1));
            Assert.That(table.Rows.Select(row => row.Phase), Is.All.EqualTo(PlanPhase.Ahead));
        }

        /// <summary>計画がないときと、計画の日が終わっているときは、行が 1 つもない。</summary>
        [Test]
        public void Create_NoPlanOrDayEnded_HasNoRows()
        {
            var none = PlanRows.Create(null, NoSteps, -1, true, At(13, 10));
            var ended = PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(14, 4));
            var lastMinute = PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(14, 3, 59));

            Assert.That(none.Rows, Is.Empty);
            Assert.That(ended.Rows, Is.Empty);
            Assert.That(ended.CurrentIndex, Is.EqualTo(-1));
            Assert.That(ended.NowKind, Is.EqualTo(PlanNowKind.None));
            Assert.That(PlanRows.CurrentIndexOf(null, At(13, 10)), Is.EqualTo(-1));
            Assert.That(PlanRows.CurrentIndexOf(ThreeEntries(), At(14, 4)), Is.EqualTo(-1));
            Assert.That(lastMinute.Rows.Count, Is.EqualTo(3));
        }

        /// <summary>
        /// 行の広さの下の限りは、次の予定までの 1 時間を 16px として、24px から 56px の間で決まる。
        /// 最後の予定は 24px で、今の予定は決めない。
        /// </summary>
        [Test]
        public void Create_EntriesOfDifferentLengths_DecidesMinHeights()
        {
            var plan = Plan(
                (At(13, 8), "朝食を食べる"),
                (At(13, 9), "本を読む"),
                (At(13, 9, 30), "体を伸ばす"),
                (At(13, 12), "昼食を作る"),
                (At(13, 17), "買い物に行く"),
                (At(14, 1), "眠る"));

            var table = PlanRows.Create(plan, NoSteps, -1, true, At(13, 8, 30));

            Assert.That(table.Rows.Select(row => row.MinHeight), Is.EqualTo(new[] { 0f, 24f, 40f, 56f, 56f, 24f }));
        }

        /// <summary>1 日を回していないときは、「いま」に何も出さず、開けもしない。今の予定は、今の予定のままである。</summary>
        [Test]
        public void Create_CannotRemake_ShowsNothingAsNow()
        {
            var table = PlanRows.Create(ThreeEntries(), LunchSteps(), 2, false, At(13, 13, 20));

            Assert.That(table.NowKind, Is.EqualTo(PlanNowKind.None));
            Assert.That(table.NowDetail, Is.Null);
            Assert.That(table.CurrentIndex, Is.EqualTo(1));
            Assert.That(table.CanExpand, Is.False);
        }

        /// <summary>最初の予定が始まる前は、最初の予定を待っていることを出す。</summary>
        [Test]
        public void Create_BeforeFirstEntryWhileRunning_ShowsWaiting()
        {
            var table = PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(13, 8));

            Assert.That(table.NowKind, Is.EqualTo(PlanNowKind.WaitingForFirstEntry));
            Assert.That(table.NowDetail, Is.EqualTo("最初の予定を待っています"));
            Assert.That(table.NowSpan, Is.Null);
        }

        /// <summary>今の予定を分けた行動をしているときは、その行動のすることの文と、始まりから終わりまでの時刻を出す。</summary>
        [Test]
        public void Create_Acting_ShowsCurrentStepWithSpan()
        {
            var table = PlanRows.Create(ThreeEntries(), LunchSteps(), 2, true, At(13, 13, 20));

            Assert.That(table.NowKind, Is.EqualTo(PlanNowKind.Acting));
            Assert.That(table.NowDetail, Is.EqualTo("ソースを煮詰める"));
            Assert.That(table.NowSpan, Is.EqualTo("13:10～13:40"));
        }

        /// <summary>行動をしていない間は、次にすることを考えていることを出す。</summary>
        /// <param name="hasSteps">今の予定を分けた行動の並びがあるか。</param>
        [TestCase(false)]
        [TestCase(true)]
        public void Create_NotActing_ShowsThinking(bool hasSteps)
        {
            var table = PlanRows.Create(ThreeEntries(), hasSteps ? LunchSteps() : NoSteps, -1, true, At(13, 13, 20));

            Assert.That(table.NowKind, Is.EqualTo(PlanNowKind.Thinking));
            Assert.That(table.NowDetail, Is.EqualTo("次にすることを考えています…"));
            Assert.That(table.NowSpan, Is.Null);
        }

        /// <summary>
        /// 予定が移ってから、次の並びが届くまでの間は、前の予定の行動の並びを、今の予定のものとして扱わない。開けもしない。
        /// </summary>
        [Test]
        public void Create_StepsOfPreviousEntry_AreNotTreatedAsCurrent()
        {
            var table = PlanRows.Create(ThreeEntries(), LunchSteps(), 4, true, At(13, 15, 1));

            Assert.That(table.CurrentIndex, Is.EqualTo(2));
            Assert.That(table.NowKind, Is.EqualTo(PlanNowKind.Thinking));
            Assert.That(table.CanExpand, Is.False);
            Assert.That(table.Steps, Is.Empty);
        }

        /// <summary>今の予定が行動に分けてあるときだけ、開ける。</summary>
        [Test]
        public void Create_CurrentEntryDecomposed_CanExpand()
        {
            Assert.That(PlanRows.Create(ThreeEntries(), LunchSteps(), 2, true, At(13, 13, 20)).CanExpand, Is.True);
            Assert.That(PlanRows.Create(ThreeEntries(), NoSteps, -1, true, At(13, 13, 20)).CanExpand, Is.False);
            Assert.That(PlanRows.Create(ThreeEntries(), LunchSteps(), -1, true, At(13, 8)).CanExpand, Is.False);
        }

        /// <summary>最後の予定を分けた行動の並びも、計画の終わりまでは、今の予定のものとして扱う。</summary>
        [Test]
        public void Create_StepsOfLastEntry_BelongToIt()
        {
            var steps = Steps(At(14, 4), (At(13, 23, 30), "布団に入る"));

            var table = PlanRows.Create(ThreeEntries(), steps, 0, true, At(13, 23, 40));

            Assert.That(table.NowKind, Is.EqualTo(PlanNowKind.Acting));
            Assert.That(table.NowSpan, Is.EqualTo("23:30～04:00"));
        }

        /// <summary>
        /// 開いたときの行動の並びは、今している行動より前が済んだもの、後がこれからのものになる。
        /// これからの行動には始まる時刻が、今している行動には始まりから終わりまでの時刻が付く。
        /// </summary>
        [Test]
        public void Create_ActingOnThirdStep_TellsStepPhases()
        {
            var table = PlanRows.Create(ThreeEntries(), LunchSteps(), 2, true, At(13, 13, 20));

            Assert.That(table.Steps.Select(step => (step.Detail, step.Phase)), Is.EqualTo(new[]
            {
                ("材料を切る", PlanPhase.Past),
                ("パスタをゆでる", PlanPhase.Past),
                ("ソースを煮詰める", PlanPhase.Now),
                ("盛り付けて食べる", PlanPhase.Ahead),
                ("皿を洗う", PlanPhase.Ahead)
            }));
            Assert.That(table.Steps[2].SpanText, Is.EqualTo("13:10～13:40"));
            Assert.That(table.Steps.Skip(3).Select(step => step.StartText), Is.EqualTo(new[] { "13:40", "14:30" }));
        }

        /// <summary>行動をしていないときに開くと、終わりの時刻が今より前の行動が、済んだものになり、今のものはない。</summary>
        [Test]
        public void Create_BetweenSteps_TellsPastByEndTime()
        {
            var table = PlanRows.Create(ThreeEntries(), LunchSteps(), -1, true, At(13, 13, 10));

            Assert.That(table.Steps.Select(step => step.Phase), Is.EqualTo(new[]
            {
                PlanPhase.Past, PlanPhase.Past, PlanPhase.Ahead, PlanPhase.Ahead, PlanPhase.Ahead
            }));
        }

        /// <summary>行動の並びより大きい番号は、行動をしていないものとして扱う。</summary>
        [Test]
        public void Create_CurrentStepOutOfRange_ShowsThinking()
        {
            var table = PlanRows.Create(ThreeEntries(), LunchSteps(), 9, true, At(13, 13, 20));

            Assert.That(table.NowKind, Is.EqualTo(PlanNowKind.Thinking));
            Assert.That(table.Steps.Select(step => step.Phase), Has.None.EqualTo(PlanPhase.Now));
        }

        /// <summary>9 時「本を読む」、12 時「昼食を作る」、15 時「散歩する」の計画。</summary>
        static DailyPlan ThreeEntries()
        {
            return Plan((At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する"));
        }

        /// <summary>12 時の予定を分けた、5 つの行動。3 つ目が、13 時 10 分から 13 時 40 分までである。</summary>
        static PlanStep[] LunchSteps()
        {
            return Steps(
                At(13, 15),
                (At(13, 12), "材料を切る"),
                (At(13, 12, 25), "パスタをゆでる"),
                (At(13, 13, 10), "ソースを煮詰める"),
                (At(13, 13, 40), "盛り付けて食べる"),
                (At(13, 14, 30), "皿を洗う"));
        }
    }
}
