using System.Threading.Tasks;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>今の時刻から、今の予定と、分ける範囲が決まることを確かめる。</summary>
    public sealed class PlanDecomposerRangeTests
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

        /// <summary>予定の途中なら、今の時刻から、次の予定が始まるまでを分ける。</summary>
        [Test]
        public async Task DecomposeAsync_MidEntry_CoversFromNowToNextEntry()
        {
            sandbox.Model.ReplySteps(("10:20", "read", "物語の続きを読む。"));

            var schedule = await sandbox.AskAsync(At(13, 10, 20));

            Assert.That(schedule.Entry, Is.SameAs(sandbox.Plan.Entries[0]));
            Assert.That(schedule.Start, Is.EqualTo(At(13, 10, 20)));
            Assert.That(schedule.End, Is.EqualTo(At(13, 12)));
        }

        /// <summary>予定が始まる時刻ちょうどなら、その予定を分ける。</summary>
        [Test]
        public async Task DecomposeAsync_AtEntryStart_TakesThatEntry()
        {
            sandbox.Model.ReplySteps(("12:00", "stretch", "台所に立つ。"));

            var schedule = await sandbox.AskAsync(At(13, 12));

            Assert.That(schedule.Entry.Activity, Is.EqualTo("昼食を作る"));
            Assert.That(schedule.Start, Is.EqualTo(At(13, 12)));
            Assert.That(schedule.End, Is.EqualTo(At(13, 23)));
        }

        /// <summary>次の予定が始まる 1 分前は、まだ前の予定である。</summary>
        [Test]
        public async Task DecomposeAsync_MinuteBeforeNextEntry_TakesCurrentEntry()
        {
            sandbox.Model.ReplySteps(("11:59", "read", "しおりをはさむ。"));

            var schedule = await sandbox.AskAsync(At(13, 11, 59));

            Assert.That(schedule.Entry.Activity, Is.EqualTo("本を読む"));
            Assert.That(schedule.End, Is.EqualTo(At(13, 12)));
        }

        /// <summary>最後の予定は、計画の終わり（次の日の午前 4 時）までを分ける。</summary>
        [Test]
        public async Task DecomposeAsync_LastEntry_CoversToEndOfPlan()
        {
            sandbox.Model.ReplySteps(("23:30", "sleep", "ぐっすり眠る。"));

            var schedule = await sandbox.AskAsync(At(13, 23, 30));

            Assert.That(schedule.Entry.Activity, Is.EqualTo("眠る"));
            Assert.That(schedule.Start, Is.EqualTo(At(13, 23, 30)));
            Assert.That(schedule.End, Is.EqualTo(At(14, 4)));
        }

        /// <summary>0 時を過ぎても、午前 4 時までは同じ計画の最後の予定である。</summary>
        [Test]
        public async Task DecomposeAsync_AfterMidnight_StaysInLastEntry()
        {
            sandbox.Model.ReplySteps(("01:30", "sleep", "眠り続ける。"));

            var schedule = await sandbox.AskAsync(At(14, 1, 30));

            Assert.That(schedule.Entry.Activity, Is.EqualTo("眠る"));
            Assert.That(schedule.Start, Is.EqualTo(At(14, 1, 30)));
            Assert.That(schedule.Steps[0].Start, Is.EqualTo(At(14, 1, 30)));
            Assert.That(schedule.End, Is.EqualTo(At(14, 4)));
        }

        /// <summary>秒のある時刻は、秒以下を切り捨てた時刻から分ける。</summary>
        [Test]
        public async Task DecomposeAsync_TimeWithSeconds_StartsAtWholeMinute()
        {
            sandbox.Model.ReplySteps(("10:20", "read", "物語の続きを読む。"));

            var schedule = await sandbox.AskAsync(At(13, 10, 20).AddSeconds(45.5));

            Assert.That(schedule.Start, Is.EqualTo(At(13, 10, 20)));
            Assert.That(schedule.Steps[0].Start, Is.EqualTo(At(13, 10, 20)));
        }
    }
}
