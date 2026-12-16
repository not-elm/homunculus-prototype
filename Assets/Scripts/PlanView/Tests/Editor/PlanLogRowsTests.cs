using System;
using System.Linq;
using Hmcs.Memory;
using NUnit.Framework;
using static Hmcs.PlanView.Tests.Editor.PlanSamples;

namespace Hmcs.PlanView.Tests.Editor
{
    /// <summary>「ログ」の行の並びと、今している行動の印、開けるかどうかを確かめる。</summary>
    public sealed class PlanLogRowsTests
    {
        /// <summary>記録が、そのままの順に、時刻の文、要約、補足、調子を持つ行になる。</summary>
        [Test]
        public void Create_FourRecords_MakesRowsInGivenOrder()
        {
            var records = new[]
            {
                Record(At(13, 8, 52), "今日の計画を作った", "予定 8 件", kind: ActivityKinds.Plan),
                Record(At(13, 9), "開始: 本を読む"),
                Record(At(13, 12, 25), "終了: パスタをゆでる", "途中でやめた・20 分", ActivityTone.Quiet),
                Record(At(14, 1, 5), "終了: 夕食を食べる", "失敗した", ActivityTone.Failed)
            };

            var rows = PlanLogRows.Create(records, null);

            Assert.That(rows.Select(row => (row.TimeText, row.Summary, row.Note, row.Tone)), Is.EqualTo(new[]
            {
                ("08:52", "今日の計画を作った", "予定 8 件", ActivityTone.Normal),
                ("09:00", "開始: 本を読む", "", ActivityTone.Normal),
                ("12:25", "終了: パスタをゆでる", "途中でやめた・20 分", ActivityTone.Quiet),
                ("01:05", "終了: 夕食を食べる", "失敗した", ActivityTone.Failed)
            }));
            Assert.That(rows.Select(row => row.Record), Is.EqualTo(records));
        }

        /// <summary>今している行動の <c>開始</c> の行にだけ、「しています」が付く。並びの最後に、行は足さない。</summary>
        [Test]
        public void Create_Acting_MarksOnlyItsStartRow()
        {
            var running = Record(At(13, 13, 10), "開始: ソースを煮詰める");
            var records = new[]
            {
                Record(At(13, 12, 25), "開始: パスタをゆでる"),
                Record(At(13, 13, 10), "終了: パスタをゆでる", "終えた・45 分"),
                running,
                Record(At(13, 13, 15), "鍋の火を弱めた", kind: ActivityKinds.ActionNote)
            };

            var rows = PlanLogRows.Create(records, running);

            Assert.That(rows.Select(row => (row.Summary, row.Note)), Is.EqualTo(new[]
            {
                ("開始: パスタをゆでる", ""),
                ("終了: パスタをゆでる", "終えた・45 分"),
                ("開始: ソースを煮詰める", PlanLogRows.ActingNote),
                ("鍋の火を弱めた", "")
            }));
            Assert.That(rows.Select(row => row.Record), Is.EqualTo(records));
        }

        /// <summary>今している行動の記録と、中身が同じでも、別のオブジェクトの記録には、印を付けない。</summary>
        [Test]
        public void Create_SameContentButOtherObject_MarksNothing()
        {
            var records = new[] { Record(At(13, 13, 10), "開始: ソースを煮詰める") };
            var running = Record(At(13, 13, 10), "開始: ソースを煮詰める");

            var rows = PlanLogRows.Create(records, running);

            Assert.That(rows.Single().Note, Is.Empty);
        }

        /// <summary>今している行動がなければ、終わりの記録がない <c>開始</c> の行にも、印は付かない。</summary>
        [Test]
        public void Create_NotActing_MarksNothing()
        {
            var records = new[]
            {
                Record(At(13, 12, 25), "開始: パスタをゆでる"),
                Record(At(13, 12, 30), "鍋に塩を入れた", kind: ActivityKinds.ActionNote)
            };

            var rows = PlanLogRows.Create(records, null);

            Assert.That(rows.Select(row => row.Note), Is.EqualTo(new[] { "", "" }));
        }

        /// <summary>記録がなければ、今している行動があっても、行は 0 である。</summary>
        [Test]
        public void Create_NoRecords_HasNoRows()
        {
            var running = Record(At(13, 13, 10), "開始: ソースを煮詰める");

            Assert.That(PlanLogRows.Create(Array.Empty<ActivityRecord>(), running), Is.Empty);
            Assert.That(PlanLogRows.Create(Array.Empty<ActivityRecord>(), null), Is.Empty);
        }

        /// <summary>詳しい中身が 1 つ以上ある行だけが、開ける。</summary>
        [Test]
        public void Create_RecordWithDetails_CanExpand()
        {
            var records = new[]
            {
                Record(At(13, 9), "終了: 本を読む", "終えた・40 分"),
                Record(
                    At(13, 12, 45), "計画を作り直した", "会話から・残り 6 件 → 5 件", kind: ActivityKinds.Plan,
                    details: new[] { ("", "16 時に一緒に絵を描く約束をした"), ("15:00", "近所を散歩する") })
            };

            var rows = PlanLogRows.Create(records, null);

            Assert.That(rows.Select(row => row.CanExpand), Is.EqualTo(new[] { false, true }));
            Assert.That(
                rows[1].Details.Select(detail => (detail.Label, detail.Text)),
                Is.EqualTo(new[] { ("", "16 時に一緒に絵を描く約束をした"), ("15:00", "近所を散歩する") }));
        }
    }
}
