using System;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>関係のまとめの項目と、決まりに合わないまとめを断ることを確かめる。</summary>
    public sealed class RelationshipSummaryTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        /// <summary>渡した値を持ち、作った時刻は、秒より細かい部分を切り捨て、種類を決めない時刻にする。</summary>
        [Test]
        public void Constructor_Values_AreKeptWithWholeSeconds()
        {
            var summary = new RelationshipSummary(
                PersonaId, "利用者は星が好きだ🌟", new DateTime(2026, 12, 16, 9, 0, 7, 450, DateTimeKind.Local), 4);

            Assert.That(
                (summary.PersonaId, summary.Text, summary.Created, summary.LastConversationSeq),
                Is.EqualTo((PersonaId, "利用者は星が好きだ🌟", new DateTime(2026, 12, 16, 9, 0, 7), 4L)));
            Assert.That(summary.Created.Kind, Is.EqualTo(DateTimeKind.Unspecified));
        }

        /// <summary>文が null、空、空白だけのまとめは、引数の誤りとして断る。</summary>
        /// <param name="text">決まりに合わない文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\n\t")]
        [TestCase("　")]
        public void Constructor_BlankText_IsRefused(string text)
        {
            var error = Assert.Throws(Is.InstanceOf<ArgumentException>(), () => New(text));

            Assert.That(((ArgumentException)error).ParamName, Is.EqualTo("text"));
        }

        /// <summary>NUL か、片方だけのサロゲートを含む文は、引数の誤りとして断る。</summary>
        /// <remarks>属性の文字列は UTF-8 で持たれ、片方だけのサロゲートが置き換わるので、<c>TestCase</c> にせず、ここで書く。</remarks>
        [Test]
        public void Constructor_UnstorableText_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => New("星座の\0本"));
            Assert.Throws<ArgumentException>(() => New("星座の\ud83c本"));
            Assert.Throws<ArgumentException>(() => New("星座の本\udf1f"));
        }

        /// <summary>空の ID、UTC の時刻、負の番号は、引数の誤りとして断る。</summary>
        [Test]
        public void Constructor_OtherValuesAgainstRule_AreRefused()
        {
            Assert.Throws<ArgumentException>(() => new RelationshipSummary(Guid.Empty, "まとめ", At(16, 9), 0));
            Assert.Throws<ArgumentException>(
                () => new RelationshipSummary(PersonaId, "まとめ", new DateTime(2026, 12, 16, 9, 0, 0, DateTimeKind.Utc), 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new RelationshipSummary(PersonaId, "まとめ", At(16, 9), -1));
        }

        static RelationshipSummary New(string text)
        {
            return new RelationshipSummary(PersonaId, text, At(16, 9), 0);
        }
    }
}
