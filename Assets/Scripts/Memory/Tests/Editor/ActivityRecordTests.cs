using System;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>記録と、その詳しい中身の、値の決まりを確かめる。</summary>
    public sealed class ActivityRecordTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        static DateTime Noon => new DateTime(2026, 12, 16, 12, 45, 0);

        /// <summary>渡した 7 つの項目を、そのまま持つ。</summary>
        [Test]
        public void Constructor_Values_AreKept()
        {
            var details = new[] { new ActivityDetail("", "絵を描く約束をした"), new ActivityDetail("15:00", "散歩する🌟") };

            var record = new ActivityRecord(
                PersonaId, Noon, ActivityKinds.Plan, ActivityTone.Quiet, "計画を作り直した", "会話から・残り 6 件 → 5 件", details);

            Assert.That(record.PersonaId, Is.EqualTo(PersonaId));
            Assert.That(record.Time, Is.EqualTo(Noon));
            Assert.That(record.Kind, Is.EqualTo("plan"));
            Assert.That(record.Tone, Is.EqualTo(ActivityTone.Quiet));
            Assert.That(record.Summary, Is.EqualTo("計画を作り直した"));
            Assert.That(record.Note, Is.EqualTo("会話から・残り 6 件 → 5 件"));
            Assert.That(ActivitySamples.ToText(record.Details), Is.EqualTo("=絵を描く約束をした|15:00=散歩する🌟"));
        }

        /// <summary>補足は、空でもよい。</summary>
        [Test]
        public void Constructor_EmptyNote_IsAccepted()
        {
            Assert.That(Create(note: "").Note, Is.Empty);
        }

        /// <summary>補足と詳しい中身は、null なら、空として扱う。</summary>
        [Test]
        public void Constructor_NullNoteAndDetails_AreEmpty()
        {
            var record = Create(note: null, details: null);

            Assert.That(record.Note, Is.Empty);
            Assert.That(record.Details, Is.Empty);
        }

        /// <summary>要約が空か空白だけなら断る。</summary>
        /// <param name="summary">空か空白だけの要約。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("　\n")]
        public void Constructor_BlankSummary_IsRejected(string summary)
        {
            AssertRejected("summary", () => Create(summary: summary));
        }

        /// <summary>種類の名前が決まりに合わなければ断る。</summary>
        /// <param name="kind">決まりに合わない名前。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("Plan Made")]
        [TestCase("Plan")]
        [TestCase("plan made")]
        [TestCase("1plan")]
        [TestCase("-plan")]
        [TestCase("_plan")]
        [TestCase("plan!")]
        [TestCase("plan.made")]
        [TestCase("計画")]
        [TestCase("plan\n")]
        [TestCase("a12345678901234567890123456789012")]
        public void Constructor_KindAgainstRule_IsRejected(string kind)
        {
            AssertRejected("kind", () => Create(kind: kind));
        }

        /// <summary>種類の名前が決まりに合えば、アプリが決めていない名前でも受け付ける。</summary>
        /// <param name="kind">決まりに合う名前。</param>
        [TestCase("a")]
        [TestCase("action")]
        [TestCase("plan")]
        [TestCase("reflection")]
        [TestCase("persona-change")]
        [TestCase("note_2")]
        [TestCase("a1234567890123456789012345678901")]
        public void Constructor_KindWithinRule_IsAccepted(string kind)
        {
            Assert.That(Create(kind: kind).Kind, Is.EqualTo(kind));
        }

        /// <summary>協定世界時だと示された時刻は断る。</summary>
        [Test]
        public void Constructor_UtcTime_IsRejected()
        {
            AssertRejected("time", () => Create(DateTime.SpecifyKind(Noon, DateTimeKind.Utc)));
        }

        /// <summary>時刻の種類は、渡したものによらずにそろう。保存して読み戻したものと、食い違わないようにする。</summary>
        [Test]
        public void Constructor_LocalTime_IsKeptWithoutKind()
        {
            var record = Create(DateTime.SpecifyKind(Noon, DateTimeKind.Local));

            Assert.That(record.Time, Is.EqualTo(Noon));
            Assert.That(record.Time.Kind, Is.EqualTo(DateTimeKind.Unspecified));
        }

        /// <summary>秒より細かい時刻は、切り捨てる。</summary>
        [Test]
        public void Constructor_FinerThanSecond_IsCutOff()
        {
            Assert.That(Create(Noon.AddSeconds(5.7)).Time, Is.EqualTo(Noon.AddSeconds(5)));
            Assert.That(Create(Noon.AddTicks(1)).Time.Ticks, Is.EqualTo(Noon.Ticks));
        }

        /// <summary>キャラクターの ID が空なら断る。</summary>
        [Test]
        public void Constructor_EmptyPersonaId_IsRejected()
        {
            AssertRejected("personaId", () => new ActivityRecord(
                Guid.Empty, Noon, ActivityKinds.Action, ActivityTone.Normal, "本を読む", "", null));
        }

        /// <summary>決まっていない調子は断る。</summary>
        [Test]
        public void Constructor_UndefinedTone_IsRejected()
        {
            AssertRejected("tone", () => Create(tone: (ActivityTone)99));
        }

        /// <summary>データベースに正しく残せない文字を含む要約と補足は断る。</summary>
        [Test]
        public void Constructor_TextThatCannotBeStored_IsRejected()
        {
            AssertRejected("summary", () => Create(summary: "本\0を読む"));
            AssertRejected("note", () => Create(note: "終えた\ud83c"));
        }

        /// <summary>詳しい中身に null が混じっていたら断る。</summary>
        [Test]
        public void Constructor_NullDetail_IsRejected()
        {
            AssertRejected("details", () => Create(details: new ActivityDetail[] { null }));
        }

        /// <summary>渡した並びをあとから変えても、記録は変わらない。</summary>
        [Test]
        public void Constructor_DetailsChangedLater_AreNotAffected()
        {
            var details = new[] { new ActivityDetail("15:00", "散歩する") };
            var record = Create(details: details);

            details[0] = new ActivityDetail("16:00", "絵を描く");

            Assert.That(ActivitySamples.ToText(record.Details), Is.EqualTo("15:00=散歩する"));
        }

        /// <summary>詳しい中身の見出しは、空でもよい。null は、空として扱う。</summary>
        /// <param name="label">見出しのないことを表す値。</param>
        [TestCase(null)]
        [TestCase("")]
        public void Detail_NoLabel_IsEmpty(string label)
        {
            var detail = new ActivityDetail(label, "絵を描く約束をした");

            Assert.That(detail.Label, Is.Empty);
            Assert.That(detail.Text, Is.EqualTo("絵を描く約束をした"));
        }

        /// <summary>詳しい中身の文が空か空白だけなら断る。</summary>
        /// <param name="text">空か空白だけの文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("　\n")]
        public void Detail_BlankText_IsRejected(string text)
        {
            AssertRejected("text", () => new ActivityDetail("15:00", text));
        }

        /// <summary>データベースに正しく残せない文字を含む見出しと文は断る。</summary>
        [Test]
        public void Detail_TextThatCannotBeStored_IsRejected()
        {
            AssertRejected("label", () => new ActivityDetail("15\0:00", "散歩する"));
            AssertRejected("text", () => new ActivityDetail("15:00", "散歩\0する"));
        }

        static ActivityRecord Create(
            DateTime? time = null,
            string kind = ActivityKinds.Action,
            ActivityTone tone = ActivityTone.Normal,
            string summary = "本を読む",
            string note = "終えた・40 分",
            ActivityDetail[] details = null)
        {
            return new ActivityRecord(PersonaId, time ?? Noon, kind, tone, summary, note, details);
        }

        static void AssertRejected(string expectedParamName, TestDelegate create)
        {
            var error = Assert.Catch<ArgumentException>(create);

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
        }
    }
}
