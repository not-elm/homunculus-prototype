using System;
using System.Linq;
using Hmcs.Memory;
using NUnit.Framework;
using static Hmcs.PlanView.Tests.Editor.PlanSamples;

namespace Hmcs.PlanView.Tests.Editor
{
    /// <summary>「ログ」の行の並びと、今している行動の行、開けるかどうかを確かめる。</summary>
    public sealed class PlanLogRowsTests
    {
        static PlanStep[] NoSteps => Array.Empty<PlanStep>();

        /// <summary>記録が、そのままの順に、時刻の文、要約、補足、調子を持つ行になる。</summary>
        [Test]
        public void Create_ThreeRecords_MakesRowsInGivenOrder()
        {
            var records = new[]
            {
                Record(At(13, 8, 52), "今日の計画を作った", "予定 8 件", kind: ActivityKinds.Plan),
                Record(At(13, 9), "星座の本を開く", "終えた・40 分"),
                Record(At(13, 12, 25), "パスタをゆでる", "途中でやめた・20 分", ActivityTone.Quiet),
                Record(At(14, 1, 5), "夕食を食べる", "失敗した", ActivityTone.Failed)
            };

            var rows = PlanLogRows.Create(records, NoSteps, -1, true);

            Assert.That(rows.Select(row => (row.TimeText, row.Summary, row.Note, row.Tone)), Is.EqualTo(new[]
            {
                ("08:52", "今日の計画を作った", "予定 8 件", ActivityTone.Normal),
                ("09:00", "星座の本を開く", "終えた・40 分", ActivityTone.Normal),
                ("12:25", "パスタをゆでる", "途中でやめた・20 分", ActivityTone.Quiet),
                ("01:05", "夕食を食べる", "失敗した", ActivityTone.Failed)
            }));
            Assert.That(rows.Select(row => row.Record), Is.EqualTo(records));
        }

        /// <summary>行動をしているときは、並びの最後に、その行動の行が足される。この行は、記録を持たない。</summary>
        [Test]
        public void Create_Acting_AppendsCurrentStepRow()
        {
            var records = new[] { Record(At(13, 12), "材料を切る", "終えた・25 分") };

            var rows = PlanLogRows.Create(records, LunchSteps(), 1, true);

            Assert.That(rows.Count, Is.EqualTo(2));
            Assert.That(
                (rows[1].TimeText, rows[1].Summary, rows[1].Note, rows[1].Tone),
                Is.EqualTo(("13:10", "ソースを煮詰める", "しています", ActivityTone.Normal)));
            Assert.That(rows[1].Record, Is.Null);
            Assert.That(rows[1].CanExpand, Is.False);
        }

        /// <summary>1 日を回していないときと、行動をしていないときは、行動の行を足さない。</summary>
        /// <param name="canRemake">1 日を回していて、計画があるか。</param>
        /// <param name="currentStep">今している行動の番号。</param>
        [TestCase(false, 1)]
        [TestCase(true, -1)]
        [TestCase(true, 2)]
        public void Create_NotActing_AppendsNothing(bool canRemake, int currentStep)
        {
            var records = new[] { Record(At(13, 12), "材料を切る", "終えた・25 分") };

            var rows = PlanLogRows.Create(records, LunchSteps(), currentStep, canRemake);

            Assert.That(rows.Count, Is.EqualTo(1));
        }

        /// <summary>記録がなくても、行動をしていれば、その行だけが並ぶ。どちらもなければ、空である。</summary>
        [Test]
        public void Create_NoRecords_HasOnlyCurrentStepOrNothing()
        {
            Assert.That(PlanLogRows.Create(Array.Empty<ActivityRecord>(), LunchSteps(), 0, true).Count, Is.EqualTo(1));
            Assert.That(PlanLogRows.Create(Array.Empty<ActivityRecord>(), NoSteps, -1, true), Is.Empty);
        }

        /// <summary>詳しい中身が 1 つ以上ある行だけが、開ける。</summary>
        [Test]
        public void Create_RecordWithDetails_CanExpand()
        {
            var records = new[]
            {
                Record(At(13, 9), "星座の本を開く", "終えた・40 分"),
                Record(
                    At(13, 12, 45), "計画を作り直した", "会話から・残り 6 件 → 5 件", kind: ActivityKinds.Plan,
                    details: new[] { ("", "16 時に一緒に絵を描く約束をした"), ("15:00", "近所を散歩する") })
            };

            var rows = PlanLogRows.Create(records, NoSteps, -1, true);

            Assert.That(rows.Select(row => row.CanExpand), Is.EqualTo(new[] { false, true }));
            Assert.That(
                rows[1].Details.Select(detail => (detail.Label, detail.Text)),
                Is.EqualTo(new[] { ("", "16 時に一緒に絵を描く約束をした"), ("15:00", "近所を散歩する") }));
        }

        /// <summary>13 時 10 分から 13 時 40 分までの「ソースを煮詰める」を 2 つ目に持つ、2 つの行動。</summary>
        static PlanStep[] LunchSteps()
        {
            return Steps(At(13, 13, 40), (At(13, 12, 25), "パスタをゆでる"), (At(13, 13, 10), "ソースを煮詰める"));
        }
    }
}
