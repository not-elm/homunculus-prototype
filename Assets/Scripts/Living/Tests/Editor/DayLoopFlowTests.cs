using System;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>計画に沿って行動を続けることと、行動を、決められた時刻まで 1 つずつ実行することを確かめる。</summary>
    public sealed class DayLoopFlowTests
    {
        LivingSandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、3 つの行動を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await LivingSandbox.CreateAsync();
        }

        /// <summary>回しているものを止めて、片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>計画がなければ、作って保存し、今の予定を分けて、最初の行動を実行する。</summary>
        [Test]
        public async Task RunAsync_NoPlan_CreatesPlanAndStartsFirstStep()
        {
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(
                ToPairs(await sandbox.FindPlanAsync(13)),
                Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 12), "昼食を作る"), (At(13, 23), "眠る") }));
            Assert.That(
                sandbox.Model.Calls.Select(call => call.Format.Name), Is.EqualTo(new[] { "daily_plan", "action_steps" }));
            Assert.That(
                sandbox.Events, Is.EqualTo(new[] { "plan 12/13", "schedule 09:00-12:00", "start read 09:00-09:20" }));
            Assert.That(sandbox.Read.EndsAt, Is.EqualTo(At(13, 9, 20)));
        }

        /// <summary>今日の計画が保存されていれば、作り直さずに、今の時刻を含む予定を、今の時刻から分ける。</summary>
        [Test]
        public async Task RunAsync_PlanSavedToday_DecomposesFromNowWithoutPlanning()
        {
            await sandbox.SavePlanAsync();
            sandbox.Now = At(13, 10, 30);
            sandbox.Model.ReplySteps(("10:30", "read", "続きを読む"));

            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.Model.Calls.Select(call => call.Format.Name), Is.EqualTo(new[] { "action_steps" }));
            Assert.That(
                sandbox.Events, Is.EqualTo(new[] { "plan 12/13", "schedule 10:30-12:00", "start read 10:30-12:00" }));
        }

        /// <summary>次の予定が始まる時刻になったら、その予定を分けて、その最初の行動を実行する。</summary>
        [Test]
        public async Task RunAsync_NextEntryStarts_DecomposesIt()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Model.ReplySteps(("12:00", "stretch", "台所に立つ"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Now = At(13, 12);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(2));
            Assert.That(sandbox.Events.Skip(3), Is.EqualTo(new[]
            {
                "end read TimeLimitReached", "schedule 12:00-23:00", "start stretch 12:00-23:00"
            }));
        }

        /// <summary>終わりの時刻が来たら、行動に止まるよう伝え、それが終わってから、次の行動を始める。</summary>
        [Test]
        public async Task RunAsync_StepEndComes_StopsItThenStartsNext()
        {
            await StartTwoStepsAsync();
            sandbox.Read.HoldAfterStop();

            sandbox.Now = At(13, 9, 20);
            await Frames.UntilAsync(() => sandbox.Read.StopRequested);
            await Frames.WaitAsync();
            Assert.That(sandbox.Stretch.Starts, Is.Zero);

            sandbox.Read.ReleaseAfterStop();
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Stretch.EndsAt, Is.EqualTo(At(13, 12)));
        }

        /// <summary>行動が早く終わったら、その終わりの時刻までは何も実行せず、その時刻に次を始める。</summary>
        [Test]
        public async Task RunAsync_StepFinishesEarly_WaitsUntilItsEnd()
        {
            await StartTwoStepsAsync();

            sandbox.Now = At(13, 9, 5);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Events.Contains("end read Completed"));
            sandbox.Now = At(13, 9, 19);
            await Frames.WaitAsync();
            Assert.That(sandbox.Stretch.Starts, Is.Zero);
            Assert.That(sandbox.Runner.IsRunning, Is.False);

            sandbox.Now = At(13, 9, 20);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Read.Starts, Is.EqualTo(1));
        }

        /// <summary>行動が例外で終わっても、回すのは止まらず、その行動はやり直されず、終わりの時刻に次が始まる。</summary>
        [Test]
        public async Task RunAsync_StepFails_KeepsGoingWithoutRerunning()
        {
            await StartTwoStepsAsync();

            sandbox.Now = At(13, 9, 5);
            sandbox.Read.Fail(new InvalidOperationException("椅子がありません。"));
            await Frames.UntilAsync(() => sandbox.Events.Contains("end read Failed"));
            sandbox.Now = At(13, 9, 19);
            await Frames.WaitAsync();
            Assert.That(sandbox.Read.Starts, Is.EqualTo(1));
            Assert.That(sandbox.Stretch.Starts, Is.Zero);
            Assert.That(sandbox.Loop.IsRunning, Is.True);

            sandbox.Now = At(13, 9, 20);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);
        }

        /// <summary>計画を保存しておき、9 時 0 分から 9 時 20 分までの read と、12 時までの stretch を、回し始める。</summary>
        async Task StartTwoStepsAsync()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }
    }
}
