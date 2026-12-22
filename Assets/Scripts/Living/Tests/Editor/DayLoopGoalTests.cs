using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>今日の計画がないときだけ、計画を頼む前に目標の書き換えを頼み、書き換えたペルソナで計画と分解を頼むことを確かめる。</summary>
    public sealed class DayLoopGoalTests
    {
        const string OldGoal = "現在の目標: 星座を覚える";
        const string NewGoal = "月の満ち欠けを調べる";

        LivingSandbox sandbox;

        /// <summary>テストごとに、空のデータベースに、ペルソナと、前回より後の内省の記憶を 1 件保存し、目標を書き換える部品を渡した、1 日を回す役を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await LivingSandbox.CreateAsync(reviseGoal: true);
            await sandbox.SaveReflectionAsync("月を見るのが楽しい", At(12, 20));
        }

        /// <summary>回しているものを止めて、片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// 今日の計画がなければ、書き換えが終わってから計画を頼み、計画の頼みと分解の頼みの人物像に、新しい目標が入る。
        /// 保存されたペルソナの目標も替わる。
        /// </summary>
        [Test]
        public async Task RunAsync_NoPlan_RevisesGoalThenPlansWithNewGoal()
        {
            var gate = sandbox.MemoryModel.ReplyGoalLater(NewGoal, 1);
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.MemoryModel.GoalCalls.Count == 1);
            await Frames.WaitAsync(20);

            Assert.That(sandbox.Model.Calls, Is.Empty);

            gate.TrySetResult();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.Model.Calls.Select(call => call.Format.Name), Is.EqualTo(new[] { "daily_plan", "action_steps" }));
            Assert.That(sandbox.Model.Calls.Select(call => call.Material), Has.All.Contains($"現在の目標: {NewGoal}"));
            Assert.That((await sandbox.FindPersonaAsync()).CurrentGoal, Is.EqualTo(NewGoal));
        }

        /// <summary>今日の計画が保存されていれば、目標の書き換えを頼まず、記録も残さずに、今の予定を分ける。</summary>
        [Test]
        public async Task RunAsync_PlanSavedToday_DoesNotRevise()
        {
            await sandbox.SavePlanAsync();
            sandbox.Now = At(13, 10, 30);
            sandbox.Model.ReplySteps(("10:30", "read", "続きを読む"));

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.MemoryModel.GoalCalls, Is.Empty);
            Assert.That(await sandbox.FindRevisionAsync(), Is.Null);
            Assert.That(sandbox.Model.Calls.Select(call => call.Format.Name), Is.EqualTo(new[] { "action_steps" }));
        }

        /// <summary>12 月 13 日の計画で過ごしていて、12 月 14 日の午前 4 時になると、14 日の計画の頼みより前に、書き換えの頼みが 1 回される。</summary>
        [Test]
        public async Task RunAsync_DayChanges_RevisesBeforeNextPlan()
        {
            await sandbox.SavePlanAsync();
            sandbox.Now = At(14, 3);
            sandbox.Model.ReplySteps(("03:00", "sleep", "眠っている"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);
            sandbox.MemoryModel.ReplyGoal(NewGoal, 1);
            sandbox.Model.Reply(("04:00", "眠る"), ("08:00", "本を読む"));
            sandbox.Model.ReplySteps(("04:00", "sleep", "まだ眠っている"));

            sandbox.Now = At(14, 4);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 2);

            Assert.That(sandbox.MemoryModel.GoalCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.MemoryModel.GoalCalls[0].Messages[0].Text, Does.Contain("# 今日\n2026年12月14日"));
            Assert.That(
                sandbox.Model.Calls.Select(call => call.Format.Name),
                Is.EqualTo(new[] { "action_steps", "daily_plan", "action_steps" }));
            Assert.That(sandbox.Model.Calls[1].Material, Does.Contain($"現在の目標: {NewGoal}"));
        }

        /// <summary>12 月 14 日の計画がないキャラクターで、14 日の 10 時に回し始めると、14 日の計画の頼みより前に、書き換えの頼みが 1 回される。</summary>
        [Test]
        public async Task RunAsync_FirstStartOfDay_RevisesBeforePlan()
        {
            await sandbox.SavePlanAsync();
            sandbox.Now = At(14, 10);
            sandbox.MemoryModel.ReplyGoal(NewGoal, 1);
            sandbox.Model.Reply(("10:00", "本を読む"), ("23:00", "眠る"));
            sandbox.Model.ReplySteps(("10:00", "read", "図鑑を読む"));

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.MemoryModel.GoalCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Model.Calls[0].Format.Name, Is.EqualTo("daily_plan"));
            Assert.That(sandbox.Model.Calls[0].Material, Does.Contain($"現在の目標: {NewGoal}"));
        }

        /// <summary>今日の計画を作り直しても、目標の書き換えは頼まない。</summary>
        [Test]
        public async Task ReplanAsync_DoesNotRevise()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
            sandbox.Now = At(13, 10);
            sandbox.Model.Reply(("10:00", "絵を描く"), ("23:00", "眠る"));
            sandbox.Model.ReplySteps(("10:00", "stretch", "画材を並べる"));

            var remade = await sandbox.Loop.ReplanAsync("絵を描きたくなった", CancellationToken.None);

            Assert.That(remade, Is.Not.Null);
            Assert.That(sandbox.MemoryModel.GoalCalls, Is.Empty);
        }

        /// <summary>
        /// 目標の書き換えの答えを待っている間に止めると、書き換えの頼みが取り消され、取り消しとして終わる。目標も記録も変わらず、計画は頼まれない。
        /// </summary>
        [Test]
        public async Task RunAsync_StoppedWhileRevising_EndsAsCanceled()
        {
            sandbox.MemoryModel.ReplyGoalLater(NewGoal, 1);
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.MemoryModel.GoalCalls.Count == 1);

            sandbox.Stop();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That((await sandbox.FindPersonaAsync()).CurrentGoal, Is.EqualTo("星座を覚える"));
            Assert.That(await sandbox.FindRevisionAsync(), Is.Null);
        }

        /// <summary>
        /// 書き換えの頼みと計画の頼みが、どちらも待てば直る失敗で終わると、30 秒後の頼み直しで、書き換えももう一度頼み、
        /// 書き換えた目標で計画を頼む。
        /// </summary>
        [Test]
        public async Task RunAsync_RevisionAndPlanFail_RetriesBoth()
        {
            sandbox.MemoryModel.FailGoal(Busy());
            sandbox.Model.Fail(Busy());
            sandbox.MemoryModel.ReplyGoal(NewGoal, 1);
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);

            sandbox.Now = At(13, 9).AddSeconds(30);
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.MemoryModel.GoalCalls.Count, Is.EqualTo(2));
            var plans = sandbox.Model.Calls.Where(call => call.Format.Name == "daily_plan").ToArray();
            Assert.That(plans.Length, Is.EqualTo(2));
            Assert.That(plans[0].Material, Does.Contain(OldGoal));
            Assert.That(plans[1].Material, Does.Contain($"現在の目標: {NewGoal}"));
        }

        /// <summary>目標を書き換えて残したあとに、計画の頼みが失敗すると、30 秒後には、書き換えを頼まずに、新しい目標で計画を頼む。</summary>
        [Test]
        public async Task RunAsync_PlanFailsAfterRevision_KeepsNewGoalWithoutRevisingAgain()
        {
            sandbox.MemoryModel.ReplyGoal(NewGoal, 1);
            sandbox.Model.Fail(Busy());
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);

            sandbox.Now = At(13, 9).AddSeconds(30);
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.MemoryModel.GoalCalls.Count, Is.EqualTo(1));
            var plans = sandbox.Model.Calls.Where(call => call.Format.Name == "daily_plan").ToArray();
            Assert.That(plans.Select(call => call.Material), Has.All.Contains($"現在の目標: {NewGoal}"));
        }

        /// <summary>今日の計画を探すときに、計画の保存先を使えなければ、書き換えも計画も頼まずに止まり、保存先を使えなかったと知らせる。</summary>
        [Test]
        public async Task RunAsync_PlanStoreUnusable_StopsWithIOException()
        {
            await sandbox.ExecuteAsync("ALTER TABLE plan_entries RENAME TO plan_entries_moved");

            sandbox.Start();

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.Running);
            Assert.That(sandbox.MemoryModel.GoalCalls, Is.Empty);
            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        static LlmException Busy()
        {
            return new LlmException(LlmFailureKind.Temporary, "混んでいます。");
        }
    }
}
