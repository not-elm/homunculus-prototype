using System;
using NUnit.Framework;

namespace Hmcs.Llm.Tests.Editor
{
    /// <summary>JSON の答えの形が、使えない名前では作れないことを確かめる。</summary>
    public sealed class JsonAnswerFormatTests
    {
        const string AnySchema = "{}";

        /// <summary>空、使えない文字を含む、末尾に改行がある名前では、作れない。</summary>
        /// <param name="name">決まりに合わない名前。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("計画")]
        [TestCase("day plan")]
        [TestCase("plan\n")]
        public void Constructor_InvalidName_Throws(string name)
        {
            var error = Assert.Throws<ArgumentException>(() => _ = new JsonAnswerFormat(name, AnySchema));

            Assert.That(error.ParamName, Is.EqualTo("name"));
        }

        /// <summary>64 文字の名前は使え、65 文字の名前は使えない。</summary>
        [Test]
        public void Constructor_NameLength_AcceptsUpTo64()
        {
            Assert.That(new JsonAnswerFormat(new string('a', 64), AnySchema).Name, Has.Length.EqualTo(64));
            Assert.Throws<ArgumentException>(() => _ = new JsonAnswerFormat(new string('a', 65), AnySchema));
        }

        /// <summary>英数字と「_」と「-」の名前は使える。</summary>
        [Test]
        public void Constructor_ValidName_KeepsValues()
        {
            var format = new JsonAnswerFormat("day_plan-2", AnySchema);

            Assert.That(format.Name, Is.EqualTo("day_plan-2"));
            Assert.That(format.Schema, Is.EqualTo(AnySchema));
        }

        /// <summary>JSON Schema が null なら、作れない。</summary>
        [Test]
        public void Constructor_NullSchema_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _ = new JsonAnswerFormat("plan", null));
        }
    }
}
