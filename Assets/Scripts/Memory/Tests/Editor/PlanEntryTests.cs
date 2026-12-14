using System;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>予定の値の決まりを確かめる。</summary>
    public sealed class PlanEntryTests
    {
        static DateTime Morning => new DateTime(2026, 12, 13, 9, 0, 0);

        /// <summary>時刻の種類は、渡したものによらずにそろう。保存して読み戻したものと、食い違わないようにする。</summary>
        [Test]
        public void Constructor_LocalTime_IsKeptWithoutKind()
        {
            var entry = new PlanEntry(DateTime.SpecifyKind(Morning, DateTimeKind.Local), "本を読む");

            Assert.That(entry.Start, Is.EqualTo(Morning));
            Assert.That(entry.Start.Kind, Is.EqualTo(DateTimeKind.Unspecified));
            Assert.That(entry.Activity, Is.EqualTo("本を読む"));
        }

        /// <summary>保存すると消える、分より細かい時刻は断る。</summary>
        [Test]
        public void Constructor_FinerThanMinute_IsRejected()
        {
            AssertRejected("start", () => new PlanEntry(Morning.AddSeconds(1), "本を読む"));
            AssertRejected("start", () => new PlanEntry(Morning.AddTicks(1), "本を読む"));
        }

        /// <summary>することが空か空白だけなら断る。</summary>
        /// <param name="activity">空か空白だけの、することの文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("　\n")]
        public void Constructor_BlankActivity_IsRejected(string activity)
        {
            AssertRejected("activity", () => new PlanEntry(Morning, activity));
        }

        /// <summary>データベースに正しく残せない文字を含む文は断る。</summary>
        [Test]
        public void Constructor_ActivityThatCannotBeStored_IsRejected()
        {
            // NOTE: 属性の引数に書くと、壊れた文字はコンパイルのときに別の文字へ変わるので、ここで並べる。
            foreach (var activity in new[] { "a\0b", "a\ud83d", "\udf1fa" })
            {
                AssertRejected("activity", () => new PlanEntry(Morning, activity));
            }
        }

        static void AssertRejected(string expectedParamName, TestDelegate create)
        {
            var error = Assert.Catch<ArgumentException>(create);

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
        }
    }
}
