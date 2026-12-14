using System;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>ペルソナの値の決まりを確かめる。</summary>
    public sealed class PersonaTests
    {
        /// <summary>年齢の不詳は、0 と区別して持てる。</summary>
        [Test]
        public void Constructor_UnknownAge_IsKeptAsNull()
        {
            var persona = PersonaSamples.Create(age: null);

            Assert.That(persona.Age, Is.Null);
        }

        /// <summary>年齢の 0 は受け付ける。</summary>
        [Test]
        public void Constructor_AgeZero_IsAccepted()
        {
            Assert.That(PersonaSamples.Create(age: 0).Age, Is.EqualTo(0));
        }

        /// <summary>自由文は、4 つとも空でもよい。</summary>
        [Test]
        public void Constructor_EmptyFreeTexts_AreAccepted()
        {
            Assert.DoesNotThrow(() => PersonaSamples.Create(
                innateTraits: "", currentTraits: "", lifestyle: "", currentGoal: ""));
        }

        /// <summary>名前が空か空白だけなら断る。</summary>
        /// <param name="name">空か空白だけの名前。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("　\n")]
        public void Constructor_BlankName_IsRejected(string name)
        {
            AssertRejected("name", () => PersonaSamples.Create(name: name));
        }

        /// <summary>一人称が空か空白だけなら断る。</summary>
        /// <param name="firstPerson">空か空白だけの一人称。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("　\n")]
        public void Constructor_BlankFirstPerson_IsRejected(string firstPerson)
        {
            AssertRejected("firstPerson", () => PersonaSamples.Create(firstPerson: firstPerson));
        }

        /// <summary>年齢が負なら断る。</summary>
        [Test]
        public void Constructor_NegativeAge_IsRejected()
        {
            AssertRejected("age", () => PersonaSamples.Create(age: -1));
        }

        /// <summary>ID が空なら断る。</summary>
        [Test]
        public void Constructor_EmptyId_IsRejected()
        {
            AssertRejected("id", () => PersonaSamples.Create(id: Guid.Empty));
        }

        /// <summary>4 つの値のどれでもない性別は断る。</summary>
        [Test]
        public void Constructor_UndefinedGender_IsRejected()
        {
            AssertRejected("gender", () => PersonaSamples.Create(gender: (PersonaGender)99));
        }

        /// <summary>自由文の null は、空の文と取り違えないように断る。</summary>
        [Test]
        public void Constructor_NullFreeText_IsRejected()
        {
            AssertRejected("innateTraits", () => PersonaSamples.Create(innateTraits: null));
            AssertRejected("currentTraits", () => PersonaSamples.Create(currentTraits: null));
            AssertRejected("lifestyle", () => PersonaSamples.Create(lifestyle: null));
            AssertRejected("currentGoal", () => PersonaSamples.Create(currentGoal: null));
        }

        /// <summary>データベースに正しく残せない文字（NUL と、片方だけのサロゲート）を含む文は、どの項目でも断る。</summary>
        [Test]
        public void Constructor_TextThatCannotBeStored_IsRejected()
        {
            // NOTE: 属性の引数に書くと、壊れた文字はコンパイルのときに別の文字へ変わるので、ここで並べる。
            foreach (var text in new[] { "a\0b", "a\ud83d", "\udf1fa" }) AssertRejectedInEveryText(text);
        }

        static void AssertRejectedInEveryText(string text)
        {
            AssertRejected("name", () => PersonaSamples.Create(name: text));
            AssertRejected("firstPerson", () => PersonaSamples.Create(firstPerson: text));
            AssertRejected("innateTraits", () => PersonaSamples.Create(innateTraits: text));
            AssertRejected("currentTraits", () => PersonaSamples.Create(currentTraits: text));
            AssertRejected("lifestyle", () => PersonaSamples.Create(lifestyle: text));
            AssertRejected("currentGoal", () => PersonaSamples.Create(currentGoal: text));
        }

        static void AssertRejected(string expectedParamName, TestDelegate create)
        {
            var error = Assert.Catch<ArgumentException>(create);

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
        }
    }
}
