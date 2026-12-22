using System;
using Hmcs.Remembering;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>目標の書き換えの記録が、決まりに合う値だけを受け取ることを確かめる。</summary>
    public sealed class GoalRevisionTests
    {
        static readonly Guid PersonaId = new Guid("6a7b8c90-0000-4000-8000-000000000001");

        /// <summary>渡した値を持ち、見直した時刻の秒より細かい部分を切り捨てる。前とあとの目標が違えば、書き換えたものとする。</summary>
        [Test]
        public void Constructor_ValidValues_KeepsThem()
        {
            var revision = new GoalRevision(
                3, PersonaId, At(14, 0), At(14, 4).AddSeconds(5).AddMilliseconds(700), "星座を覚える", "月の満ち欠けを調べる", 12);

            Assert.That(
                (revision.Seq, revision.PersonaId, revision.PlanDate, revision.RevisedAt, revision.PreviousGoal, revision.Goal,
                    revision.MemorySeq, revision.Changed),
                Is.EqualTo((3L, PersonaId, At(14, 0), At(14, 4).AddSeconds(5), "星座を覚える", "月の満ち欠けを調べる", 12L, true)));
        }

        /// <summary>番号を渡さずに作ると、番号は 0 になる。前とあとの目標が同じなら、そのままにしたものとする。空の目標も受け取る。</summary>
        [Test]
        public void Constructor_SameEmptyGoals_IsNotChanged()
        {
            var revision = new GoalRevision(PersonaId, At(14, 0), At(14, 4), "", "", 0);

            Assert.That((revision.Seq, revision.PreviousGoal, revision.Goal, revision.Changed), Is.EqualTo((0L, "", "", false)));
        }

        /// <summary>決まりに合わない値は、合わない項目の名前を付けて断る。</summary>
        [Test]
        public void Constructor_InvalidValues_AreRefused()
        {
            AssertRefused("seq", () => new GoalRevision(-1, PersonaId, At(14, 0), At(14, 4), "a", "b", 0));
            AssertRefused("personaId", () => new GoalRevision(Guid.Empty, At(14, 0), At(14, 4), "a", "b", 0));
            AssertRefused("planDate", () => new GoalRevision(PersonaId, At(14, 4), At(14, 4), "a", "b", 0));
            AssertRefused("planDate", () => new GoalRevision(PersonaId, DateTime.SpecifyKind(At(14, 0), DateTimeKind.Utc), At(14, 4), "a", "b", 0));
            AssertRefused("revisedAt", () => new GoalRevision(PersonaId, At(14, 0), DateTime.SpecifyKind(At(14, 4), DateTimeKind.Utc), "a", "b", 0));
            AssertRefused("previousGoal", () => new GoalRevision(PersonaId, At(14, 0), At(14, 4), null, "b", 0));
            AssertRefused("goal", () => new GoalRevision(PersonaId, At(14, 0), At(14, 4), "a", null, 0));
            AssertRefused("goal", () => new GoalRevision(PersonaId, At(14, 0), At(14, 4), "a", "星\0座", 0));
            AssertRefused("previousGoal", () => new GoalRevision(PersonaId, At(14, 0), At(14, 4), "\ud83c", "b", 0));
            AssertRefused("memorySeq", () => new GoalRevision(PersonaId, At(14, 0), At(14, 4), "a", "b", -1));
        }

        static void AssertRefused(string paramName, TestDelegate create)
        {
            var error = Assert.Catch<ArgumentException>(create);
            Assert.That(error.ParamName, Is.EqualTo(paramName));
        }
    }
}
