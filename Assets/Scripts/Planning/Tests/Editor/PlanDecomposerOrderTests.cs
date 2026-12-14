using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using static Hmcs.Planning.Tests.Editor.DecompositionSandbox;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>行動の並びが、範囲の始まりから終わりまで、隙間も重なりもなく続くことを確かめる。</summary>
    public sealed class PlanDecomposerOrderTests
    {
        DecompositionSandbox sandbox;

        /// <summary>テストごとに、計画と行動を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new DecompositionSandbox();
        }

        /// <summary>作った行動を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox.Dispose();
        }

        /// <summary>順番どおりでない答えは、始まる時刻の順に並べ、次が始まるまで続くようにする。</summary>
        [Test]
        public async Task DecomposeAsync_StepsOutOfOrder_AreSortedAndJoined()
        {
            sandbox.Model.ReplySteps(("11:00", "read", "あとがきを読む。"), ("10:00", "stretch", "肩を回す。"), ("10:30", "read", "第 2 章を読む。"));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[]
            {
                (At(13, 10), At(13, 10, 30), "stretch", "肩を回す。"),
                (At(13, 10, 30), At(13, 11), "read", "第 2 章を読む。"),
                (At(13, 11), At(13, 12), "read", "あとがきを読む。")
            }));
            AssertJoined(schedule);
        }

        /// <summary>最後の行動は、範囲の終わりまで続く。</summary>
        [Test]
        public async Task DecomposeAsync_LastStep_EndsAtRangeEnd()
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"), ("11:00", "stretch", "背伸びをする。"));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(schedule.Steps.Last().End, Is.EqualTo(At(13, 12)));
            AssertJoined(schedule);
        }

        /// <summary>最初の行動が遅く始まる答えでも、最初の行動は範囲の始まりに始まる。</summary>
        [Test]
        public async Task DecomposeAsync_FirstStepStartsLate_IsMovedToRangeStart()
        {
            sandbox.Model.ReplySteps(("10:30", "read", "第 1 章を読む。"), ("11:00", "stretch", "背伸びをする。"));

            var schedule = await sandbox.AskAsync(At(13, 10, 20));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[]
            {
                (At(13, 10, 20), At(13, 11), "read", "第 1 章を読む。"),
                (At(13, 11), At(13, 12), "stretch", "背伸びをする。")
            }));
        }

        /// <summary>範囲の始まりより前の行動は、最後の 1 つだけが、範囲の始まりから続く。</summary>
        [Test]
        public async Task DecomposeAsync_StepsBeforeRangeStart_KeepsOnlyOngoingOne()
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"), ("10:10", "stretch", "背伸びをする。"), ("11:00", "read", "第 2 章を読む。"));

            var schedule = await sandbox.AskAsync(At(13, 10, 20));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[]
            {
                (At(13, 10, 20), At(13, 11), "stretch", "背伸びをする。"),
                (At(13, 11), At(13, 12), "read", "第 2 章を読む。")
            }));
            AssertJoined(schedule);
        }

        /// <summary>同じ時刻に始まる行動は、あとに答えたものだけが残る。</summary>
        [Test]
        public async Task DecomposeAsync_StepsWithSameStart_KeepsLastOne()
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"), ("10:30", "read", "先に答えた。"), ("10:30", "stretch", "あとに答えた。"));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(ToTuples(schedule), Is.EqualTo(new[]
            {
                (At(13, 10), At(13, 10, 30), "read", "第 1 章を読む。"),
                (At(13, 10, 30), At(13, 12), "stretch", "あとに答えた。")
            }));
        }

        /// <summary>同じ行動を繰り返す答えは、すべて残り、同じ行動を指す。</summary>
        [Test]
        public async Task DecomposeAsync_SameActionRepeated_KeepsEveryStep()
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"), ("10:50", "stretch", "背伸びをする。"), ("11:00", "read", "第 2 章を読む。"));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(schedule.Steps.Count, Is.EqualTo(3));
            Assert.That(schedule.Steps[0].Action, Is.SameAs(sandbox.Actions[0]));
            Assert.That(schedule.Steps[1].Action, Is.SameAs(sandbox.Actions[1]));
            Assert.That(schedule.Steps[2].Action, Is.SameAs(sandbox.Actions[0]));
            AssertJoined(schedule);
        }

        /// <summary>時を 1 桁で書いた時刻も読む。</summary>
        [Test]
        public async Task DecomposeAsync_SingleDigitHour_IsRead()
        {
            sandbox.Model.ReplySteps(("9:00", "read", "第 1 章を読む。"), ("9:30", "stretch", "背伸びをする。"));

            var schedule = await sandbox.AskAsync(At(13, 9));

            Assert.That(schedule.Steps.Select(step => step.Start), Is.EqualTo(new[] { At(13, 9), At(13, 9, 30) }));
        }

        /// <summary>並びが、範囲の始まりから終わりまで、隙間も重なりもなく続いていることを確かめる。</summary>
        /// <param name="schedule">確かめる行動の並び。</param>
        static void AssertJoined(ActionSchedule schedule)
        {
            Assert.That(schedule.Steps.First().Start, Is.EqualTo(schedule.Start));
            Assert.That(schedule.Steps.Last().End, Is.EqualTo(schedule.End));
            Assert.That(
                schedule.Steps.Take(schedule.Steps.Count - 1).Select(step => step.End),
                Is.EqualTo(schedule.Steps.Skip(1).Select(step => step.Start)));
            Assert.That(schedule.Steps.All(step => step.Start < step.End), Is.True);
        }
    }
}
