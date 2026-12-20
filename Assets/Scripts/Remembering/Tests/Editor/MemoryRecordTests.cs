using System;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>記憶の項目と、決まりに合わない記憶を断ることを確かめる。</summary>
    public sealed class MemoryRecordTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        /// <summary>作ったばかりの記憶は、最後に使った時刻が作った時刻で、番号、重要度、埋め込み、発言の範囲を持たない。</summary>
        [Test]
        public void Constructor_NewMemory_StartsWithCreatedTimeAndNothingAttached()
        {
            var memory = new MemoryRecord(PersonaId, MemoryKind.Observation, MemorySource.Action, "星座の本を開く", At(16, 9));

            Assert.That(
                (memory.Seq, memory.PersonaId, memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed),
                Is.EqualTo((0L, PersonaId, MemoryKind.Observation, MemorySource.Action, "星座の本を開く", At(16, 9), At(16, 9))));
            Assert.That(memory.Importance, Is.Null);
            Assert.That(memory.Embedding, Is.Null);
            Assert.That(memory.Utterances, Is.Null);
        }

        /// <summary>作った時刻は、秒より細かい部分を切り捨て、種類を決めない時刻にする。</summary>
        [Test]
        public void Constructor_TimeWithMilliseconds_KeepsWholeSeconds()
        {
            var created = new DateTime(2026, 12, 16, 9, 0, 7, 450, DateTimeKind.Local);

            var memory = new MemoryRecord(PersonaId, MemoryKind.Observation, MemorySource.Action, "本を読む", created);

            Assert.That(memory.Created, Is.EqualTo(new DateTime(2026, 12, 16, 9, 0, 7)));
            Assert.That(memory.Created.Kind, Is.EqualTo(DateTimeKind.Unspecified));
            Assert.That(memory.LastUsed, Is.EqualTo(memory.Created));
        }

        /// <summary>文が null、空、空白だけの記憶は、引数の誤りとして断る。</summary>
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

        /// <summary>片方だけのサロゲートを含む文は、引数の誤りとして断る。</summary>
        /// <remarks>属性の文字列は UTF-8 で持たれ、片方だけのサロゲートが置き換わるので、<c>TestCase</c> にせず、ここで書く。</remarks>
        [Test]
        public void Constructor_LoneSurrogate_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => New("星座の\ud83c本"));
            Assert.Throws<ArgumentException>(() => New("星座の本\udf1f"));
        }

        /// <summary>NUL を含む文は、引数の誤りとして断る。</summary>
        [Test]
        public void Constructor_Nul_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => New("星座の\0本"));
        }

        /// <summary>対になったサロゲート（絵文字）は、そのまま持つ。</summary>
        [Test]
        public void Constructor_Emoji_IsKept()
        {
            Assert.That(New("星座の本を開く🌟").Text, Is.EqualTo("星座の本を開く🌟"));
        }

        /// <summary>キャラクターの ID が空の記憶は、引数の誤りとして断る。</summary>
        [Test]
        public void Constructor_EmptyPersonaId_IsRefused()
        {
            Assert.Throws<ArgumentException>(
                () => new MemoryRecord(Guid.Empty, MemoryKind.Observation, MemorySource.Action, "本を読む", At(16, 9)));
        }

        /// <summary>決まっていない種類と出どころの記憶は、引数の誤りとして断る。</summary>
        [Test]
        public void Constructor_UndefinedKindOrSource_IsRefused()
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(),
                () => new MemoryRecord(PersonaId, (MemoryKind)99, MemorySource.Action, "本を読む", At(16, 9)));
            Assert.Throws(Is.InstanceOf<ArgumentException>(),
                () => new MemoryRecord(PersonaId, MemoryKind.Observation, (MemorySource)99, "本を読む", At(16, 9)));
        }

        /// <summary>UTC の時刻は、現地の時刻と取り違えるので断る。</summary>
        [Test]
        public void Constructor_UtcTime_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => new MemoryRecord(
                PersonaId, MemoryKind.Observation, MemorySource.Action, "本を読む", DateTime.SpecifyKind(At(16, 9), DateTimeKind.Utc)));
        }

        /// <summary>重要度が 1〜10 の外の記憶は、引数の誤りとして断り、元の記憶の重要度は変わらない。</summary>
        /// <param name="importance">範囲の外の重要度。</param>
        [TestCase(0)]
        [TestCase(11)]
        [TestCase(-1)]
        public void WithImportance_OutOfRange_IsRefused(int importance)
        {
            var memory = New("本を読む");

            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => memory.WithImportance(importance));
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => Stored(importance));
            Assert.That(memory.Importance, Is.Null);
        }

        /// <summary>1 と 10 の重要度は付けられ、ほかの項目は変わらない。</summary>
        /// <param name="importance">範囲の端の重要度。</param>
        [TestCase(1)]
        [TestCase(10)]
        public void WithImportance_InRange_KeepsOtherValues(int importance)
        {
            var memory = Stored(null);

            var scored = memory.WithImportance(importance);

            Assert.That(scored.Importance, Is.EqualTo(importance));
            Assert.That(
                (scored.Seq, scored.PersonaId, scored.Kind, scored.Source, scored.Text, scored.Created, scored.LastUsed),
                Is.EqualTo((memory.Seq, memory.PersonaId, memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed)));
            Assert.That(memory.Importance, Is.Null);
        }

        /// <summary>埋め込みを付けると、そのモデルの名前と数値の列を持ち、ほかの項目は変わらない。渡した配列を書き換えても、変わらない。</summary>
        [Test]
        public void WithEmbedding_KeepsCopyOfVector()
        {
            var vector = new[] { 0.25f, -1.5f, 3f };
            var memory = Stored(4);

            var embedded = memory.WithEmbedding(new MemoryEmbedding(vector, "text-embedding-3-small"));
            vector[0] = 9f;

            Assert.That(embedded.Embedding.Vector, Is.EqualTo(new[] { 0.25f, -1.5f, 3f }));
            Assert.That(embedded.Embedding.ModelName, Is.EqualTo("text-embedding-3-small"));
            Assert.That(embedded.Importance, Is.EqualTo(4));
            Assert.That(memory.Embedding, Is.Null);
        }

        /// <summary>空の数値の列と、空のモデルの名前の埋め込みは、引数の誤りとして断る。</summary>
        [Test]
        public void MemoryEmbedding_EmptyVectorOrModelName_IsRefused()
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => new MemoryEmbedding(Array.Empty<float>(), "model"));
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => new MemoryEmbedding(null, "model"));
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => new MemoryEmbedding(new[] { 1f }, " "));
        }

        /// <summary>会話の記憶は、まとめた発言の範囲を持つ。</summary>
        [Test]
        public void Constructor_ConversationWithUtterances_KeepsRange()
        {
            var memory = new MemoryRecord(
                PersonaId, MemoryKind.Observation, MemorySource.Conversation, "星の話をした。", At(16, 14, 5), new UtteranceRange(3, 6));

            Assert.That((memory.Utterances.First, memory.Utterances.Last), Is.EqualTo((3L, 6L)));
        }

        /// <summary>行動の記憶は、発言の範囲を持てない。</summary>
        [Test]
        public void Constructor_ActionWithUtterances_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => new MemoryRecord(
                PersonaId, MemoryKind.Observation, MemorySource.Action, "本を読む", At(16, 9), new UtteranceRange(1, 2)));
        }

        /// <summary>番号が 1 より小さいか、終わりが始まりより前の範囲は、引数の誤りとして断る。</summary>
        /// <param name="first">範囲の始まり。</param>
        /// <param name="last">範囲の終わり。</param>
        [TestCase(0L, 3L)]
        [TestCase(5L, 4L)]
        public void UtteranceRange_Invalid_IsRefused(long first, long last)
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => new UtteranceRange(first, last));
        }

        /// <summary>種類も出どころも内省の記憶は作れ、その種類と出どころを持つ。</summary>
        [Test]
        public void Constructor_Reflection_KeepsKindAndSource()
        {
            var memory = new MemoryRecord(PersonaId, MemoryKind.Reflection, MemorySource.Reflection, "利用者は星が好きだ。", At(16, 14));

            Assert.That((memory.Kind, memory.Source), Is.EqualTo((MemoryKind.Reflection, MemorySource.Reflection)));
        }

        /// <summary>種類と出どころの片方だけが内省の記憶は、引数の誤りとして断る。</summary>
        /// <param name="kind">記憶の種類。</param>
        /// <param name="source">記憶の出どころ。</param>
        [TestCase(MemoryKind.Reflection, MemorySource.Action)]
        [TestCase(MemoryKind.Reflection, MemorySource.Conversation)]
        [TestCase(MemoryKind.Observation, MemorySource.Reflection)]
        [TestCase(MemoryKind.Thought, MemorySource.Reflection)]
        public void Constructor_ReflectionOnOneSide_IsRefused(MemoryKind kind, MemorySource source)
        {
            Assert.Throws<ArgumentException>(() => new MemoryRecord(PersonaId, kind, source, "考え", At(16, 14)));
        }

        /// <summary>内省の記憶は、発言の範囲を持てない。</summary>
        [Test]
        public void Constructor_ReflectionWithUtterances_IsRefused()
        {
            Assert.Throws<ArgumentException>(() => new MemoryRecord(
                PersonaId, MemoryKind.Reflection, MemorySource.Reflection, "考え", At(16, 14), new UtteranceRange(1, 2)));
        }

        /// <summary>保存してある記憶の番号は、0 より小さくできない。</summary>
        [Test]
        public void Constructor_NegativeSeq_IsRefused()
        {
            Assert.Throws(Is.InstanceOf<ArgumentException>(), () => new MemoryRecord(
                -1, PersonaId, MemoryKind.Observation, MemorySource.Action, "本を読む", At(16, 9), At(16, 9), null, null, null));
        }

        static MemoryRecord New(string text)
        {
            return new MemoryRecord(PersonaId, MemoryKind.Observation, MemorySource.Action, text, At(16, 9));
        }

        /// <summary>保存してあるものとして、番号 7 の行動の観察を作る。</summary>
        /// <param name="importance">重要度。付いていなければ null。</param>
        static MemoryRecord Stored(int? importance)
        {
            return new MemoryRecord(
                7, PersonaId, MemoryKind.Observation, MemorySource.Action, "本を読む", At(16, 9), At(16, 10), importance, null, null);
        }
    }
}
