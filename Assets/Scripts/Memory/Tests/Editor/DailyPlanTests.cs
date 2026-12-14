using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>1 日の区切りと、計画の値の決まりを確かめる。</summary>
    public sealed class DailyPlanTests
    {
        static DateTime Date => new DateTime(2026, 12, 13);

        /// <summary>午前 4 時より前は前の日に、午前 4 時からはその日に入る。</summary>
        /// <param name="localTime">調べる時刻。</param>
        /// <param name="expected">その時刻が入るはずの日付。</param>
        [TestCase("2026-12-14T03:59:59", "2026-12-13")]
        [TestCase("2026-12-14T04:00:00", "2026-12-14")]
        [TestCase("2026-12-14T23:59:59", "2026-12-14")]
        [TestCase("2027-01-01T00:00:00", "2026-12-31")]
        public void DateAt_AroundDayBoundary_ReturnsDateOfTheDay(string localTime, string expected)
        {
            Assert.That(DailyPlan.DateAt(Parse(localTime)), Is.EqualTo(Parse(expected)));
        }

        /// <summary>計画は、次の日の午前 4 時に終わる。</summary>
        [Test]
        public void End_IsNextDayBoundary()
        {
            Assert.That(Create(At(13, 9)).End, Is.EqualTo(At(14, 4)));
        }

        /// <summary>1 日の始まりから、終わりの直前までに始まる予定を受け付ける。</summary>
        [Test]
        public void Constructor_EntriesWithinDay_AreAccepted()
        {
            var starts = new[] { At(13, 4), At(13, 23, 59), At(14, 0), At(14, 3, 59) };

            Assert.That(Create(starts).Entries.Select(entry => entry.Start), Is.EqualTo(starts));
        }

        /// <summary>1 日の外に始まる予定は断る。</summary>
        [Test]
        public void Constructor_EntryOutsideDay_IsRejected()
        {
            AssertRejected("entries", () => Create(At(13, 3, 59), At(13, 9)));
            AssertRejected("entries", () => Create(At(13, 9), At(14, 4)));
        }

        /// <summary>順番が乱れた予定と、同じ時刻に始まる予定は断る。</summary>
        [Test]
        public void Constructor_EntriesNotInOrder_AreRejected()
        {
            AssertRejected("entries", () => Create(At(13, 12), At(13, 9)));
            AssertRejected("entries", () => Create(At(13, 9), At(13, 9)));
        }

        /// <summary>予定がない計画は断る。</summary>
        [Test]
        public void Constructor_NoEntries_IsRejected()
        {
            AssertRejected("entries", () => Create());
            AssertRejected("entries", () => new DailyPlan(Guid.NewGuid(), Date, null));
            AssertRejected("entries", () => new DailyPlan(Guid.NewGuid(), Date, new PlanEntry[] { null }));
        }

        /// <summary>ペルソナの ID が空なら断る。</summary>
        [Test]
        public void Constructor_EmptyPersonaId_IsRejected()
        {
            AssertRejected("personaId", () => new DailyPlan(Guid.Empty, Date, new[] { new PlanEntry(At(13, 9), "本を読む") }));
        }

        /// <summary>日付に時刻が混じっていたら断る。</summary>
        [Test]
        public void Constructor_DateWithTime_IsRejected()
        {
            AssertRejected("date", () => new DailyPlan(Guid.NewGuid(), At(13, 9), new[] { new PlanEntry(At(13, 9), "本を読む") }));
        }

        /// <summary>渡した並びをあとから変えても、計画は変わらない。</summary>
        [Test]
        public void Entries_SourceChangedLater_AreNotAffected()
        {
            var source = new List<PlanEntry> { new PlanEntry(At(13, 9), "本を読む") };
            var plan = new DailyPlan(Guid.NewGuid(), Date, source);

            source.Clear();

            Assert.That(plan.Entries, Has.Count.EqualTo(1));
        }

        static DailyPlan Create(params DateTime[] starts)
        {
            return new DailyPlan(Guid.NewGuid(), Date, starts.Select(start => new PlanEntry(start, "本を読む")).ToArray());
        }

        static DateTime Parse(string text)
        {
            return DateTime.Parse(text, CultureInfo.InvariantCulture);
        }

        static DateTime At(int day, int hour, int minute = 0)
        {
            return new DateTime(2026, 12, day, hour, minute, 0);
        }

        static void AssertRejected(string expectedParamName, TestDelegate create)
        {
            var error = Assert.Catch<ArgumentException>(create);

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
        }
    }
}
