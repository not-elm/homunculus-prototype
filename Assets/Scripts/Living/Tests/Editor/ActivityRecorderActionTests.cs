using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>行動を始めたことと終えたことを、表示名で記録することと、今している行動の開始の記録を確かめる。</summary>
    public sealed class ActivityRecorderActionTests
    {
        const string ReadName = "本を読む";
        const string StretchName = "体を伸ばす";
        const string SleepName = "眠る";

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

        /// <summary>
        /// 行動を始めたら、始めた時刻に、「開始: 」と表示名を要約にした、補足のない、ふつうの調子の記録を足す。
        /// することの文は、どこにも入れない。
        /// </summary>
        [Test]
        public async Task StepStarted_RecordsStartWithDisplayNameOnly()
        {
            await StartStepsAsync(("09:00", "read", "星座の本を開く"));

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[] { Started(At(13, 9), ReadName) }));
            Assert.That(
                ToTuples(sandbox.Records).Select(record => record.Summary + record.Note + record.Details),
                Has.None.Contains("星座の本を開く"));
        }

        /// <summary>
        /// 自分で終わった行動は、終わった時刻に、「終了: 」と表示名、終えたこととかかった時間を、ふつうの調子で記録する。
        /// かかった時間は、分を切り捨て、60 分以上は時間と分で、1 分に満たないときは「1 分未満」と書く。
        /// </summary>
        /// <param name="seconds">行動を始めてから終わるまでの秒数。</param>
        /// <param name="expectedNote">記録の補足のはずの文。</param>
        [TestCase(40 * 60, "終えた・40 分")]
        [TestCase(40 * 60 + 59, "終えた・40 分")]
        [TestCase(20, "終えた・1 分未満")]
        [TestCase(60 * 60, "終えた・1 時間")]
        [TestCase(110 * 60, "終えた・1 時間 50 分")]
        [TestCase(120 * 60, "終えた・2 時間")]
        public async Task StepEnded_FinishesItself_RecordsEndWithTimeTaken(int seconds, string expectedNote)
        {
            await StartStepsAsync(("09:00", "read", "星座の本を開く"));

            sandbox.Now = At(13, 9).AddSeconds(seconds);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 2);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                Started(At(13, 9), ReadName), Ended(At(13, 9).AddMinutes(seconds / 60), ReadName, expectedNote)
            }));
        }

        /// <summary>持ち時間が来て終わった行動も、終えたものとして、終わった時刻に、ふつうの調子で記録する。</summary>
        [Test]
        public async Task StepEnded_TimeLimitReached_RecordsFinished()
        {
            sandbox.Now = At(13, 9, 40);
            await sandbox.SavePlanAsync(Create(sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 11, 30), "昼食を作る")));
            sandbox.Model.ReplySteps(("09:40", "read", "図鑑を読む"));
            sandbox.Model.Hold();
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Now = At(13, 11, 30);
            await Frames.UntilAsync(() => sandbox.Records.Count == 2);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                Started(At(13, 9, 40), ReadName), Ended(At(13, 11, 30), ReadName, "終えた・1 時間 50 分")
            }));
        }

        /// <summary>例外で終わった行動は、失敗の調子で記録し、補足にかかった時間を書かない。</summary>
        [Test]
        public async Task StepEnded_Fails_RecordsFailureWithoutTimeTaken()
        {
            sandbox.Now = At(13, 18, 30);
            await sandbox.SavePlanAsync(Create(sandbox.Persona.Id, (At(13, 9), "本を読む"), (At(13, 18), "夕食にする")));
            sandbox.Model.ReplySteps(("18:30", "read", "夕食を食べる"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Now = At(13, 18, 50);
            sandbox.Read.Fail(new InvalidOperationException("皿がありません。"));
            await Frames.UntilAsync(() => sandbox.Records.Count == 2);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                Started(At(13, 18, 30), ReadName), Ended(At(13, 18, 50), ReadName, "失敗した", ActivityTone.Failed)
            }));
        }

        /// <summary>終わりの時刻が過ぎていて、始めずに飛ばした行動は、始めたことも終えたことも記録しない。</summary>
        [Test]
        public async Task StepSkipped_IsNotRecorded()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"), ("09:40", "sleep", "少し眠る"));

            sandbox.Now = At(13, 9, 45);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);

            Assert.That(sandbox.Stretch.Starts, Is.Zero);
            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                Started(At(13, 9), ReadName), Ended(At(13, 9, 45), ReadName, "終えた・45 分"), Started(At(13, 9, 45), SleepName)
            }));
        }

        /// <summary>記録の時刻は、予定の上の時刻ではなく、行動を始めたときと終えたときの時計の時刻で、秒を切り捨てる。</summary>
        [Test]
        public async Task StepEnded_StartedLaterThanScheduled_RecordsClockTimes()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Now = At(13, 9, 27).AddSeconds(30);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            sandbox.Now = At(13, 9, 50).AddSeconds(30);
            sandbox.Stretch.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 4);

            Assert.That(ToTuples(sandbox.Records.Skip(2)), Is.EqualTo(new[]
            {
                Started(At(13, 9, 27), StretchName), Ended(At(13, 9, 50), StretchName, "終えた・23 分")
            }));
        }

        /// <summary>始まったことを知らされていない行動が終わっても、何も記録しない。</summary>
        [Test]
        public async Task StepEnded_StepNotSeenStarting_RecordsNothing()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"));
            var late = new ActivityRecorder(new FakeActivityLogStore(), () => sandbox.Now);
            var recorded = 0;
            late.Recorded += _ => recorded++;
            late.Follow(sandbox.Planner, sandbox.Loop);

            sandbox.Now = At(13, 9, 40);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 2);

            Assert.That(recorded, Is.Zero);
            Assert.That(late.RunningStart, Is.Null);
        }

        /// <summary>
        /// 行動の途中で、作り直した計画に乗り換えたら、乗り換えた時刻に、その行動の終わりを、途中でやめたものとして、控えめな調子で記録する。
        /// 止めた行動が終わったあとに、もう一度は記録しない。
        /// </summary>
        [Test]
        public async Task PlanSwitched_WhileActing_RecordsAbandonedEnd()
        {
            await StartPastaAndSwitchAsync();
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                Started(At(13, 12, 25), ReadName),
                Ended(At(13, 12, 45), ReadName, "途中でやめた・20 分", ActivityTone.Quiet),
                Started(At(13, 12, 45), StretchName)
            }));
        }

        /// <summary>行動をしていないときに乗り換えても、行動の終わりは記録しない。</summary>
        [Test]
        public async Task PlanSwitched_WhileDecomposing_RecordsNoEnd()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Hold();
            sandbox.Start();
            await sandbox.Model.WaitForCallsAsync(1);
            sandbox.Model.Reply(("09:00", "絵を描く"), ("16:00", "散歩する"));
            sandbox.Model.ReplySteps(("09:00", "stretch", "画材を並べる"));

            await sandbox.Loop.ReplanAsync("絵を描く約束をした", CancellationToken.None);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[] { Started(At(13, 9), StretchName) }));
        }

        /// <summary>行動の途中で 1 日を回すのを止めても、その行動の終わりは記録せず、始めたことの記録は残す。</summary>
        [Test]
        public async Task LoopStopped_WhileActing_KeepsOnlyStart()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"));
            sandbox.Now = At(13, 9, 30);

            sandbox.Stop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[] { Started(At(13, 9), ReadName) }));
        }

        /// <summary>
        /// 表示名に保存できない文字が入っていて、記録を作れない行動は、始めたことも終えたことも記録せず、ログに種類だけを出す。
        /// 1 日は止まらず、次の行動は記録する。
        /// </summary>
        [Test]
        public async Task Step_DisplayNameCannotBeStored_SkipsRecordsAndKeepsRunning()
        {
            LogAssert.Expect(LogType.Warning, "[Living] 記録を作れなかった（種類: action、ArgumentException）。");
            LogAssert.Expect(LogType.Warning, "[Living] 記録を作れなかった（種類: action、ArgumentException）。");
            var broken = sandbox.Register("broken", "壊れた名前の行動。", "壊れた名前");
            broken.OverwriteDisplayName("壊れた\0名前");
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "broken", "何かをする"), ("10:00", "stretch", "体を伸ばす"));
            sandbox.Model.Hold();
            sandbox.Start();
            await Frames.UntilAsync(() => broken.Starts == 1);

            sandbox.Now = At(13, 10);
            broken.Finish();
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[] { Started(At(13, 10), StretchName) }));
            Assert.That(sandbox.Running.Status.IsCompleted(), Is.False);
        }

        /// <summary>
        /// 今している行動の開始の記録は、その記録を知らせる前から持ち、終わりを記録して知らせる前に手放す。
        /// 行動を始める前は、何も持たない。
        /// </summary>
        [Test]
        public async Task RunningStart_FollowsStartAndEnd()
        {
            var seen = new List<ActivityRecord>();
            sandbox.Recorder.Recorded += _ => seen.Add(sandbox.Recorder.RunningStart);
            Assert.That(sandbox.Recorder.RunningStart, Is.Null);

            await StartStepsAsync(("09:00", "read", "図鑑を読む"));
            Assert.That(sandbox.Recorder.RunningStart, Is.SameAs(sandbox.Records[0]));

            sandbox.Now = At(13, 9, 40);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 2);

            Assert.That(sandbox.Recorder.RunningStart, Is.Null);
            Assert.That(seen, Is.EqualTo(new[] { sandbox.Records[0], null }));
        }

        /// <summary>乗り換えで行動を止めたときも、途中でやめたことを知らせる前に手放し、次の行動の開始の記録を持つ。</summary>
        [Test]
        public async Task RunningStart_PlanSwitched_MovesToNextStart()
        {
            var seen = new List<ActivityRecord>();
            sandbox.Recorder.Recorded += _ => seen.Add(sandbox.Recorder.RunningStart);

            await StartPastaAndSwitchAsync();
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(seen, Is.EqualTo(new[] { sandbox.Records[0], null, sandbox.Records[2] }));
            Assert.That(sandbox.Recorder.RunningStart, Is.SameAs(sandbox.Records[2]));
        }

        /// <summary>
        /// 9 時「本を読む」、12 時「昼食を作る」、23 時「眠る」の計画を保存しておき、9 時の予定を渡した行動に分けて、回し始める。
        /// 最初の行動が始まるまで待つ。そのあとの AI への頼みは、待たせる。
        /// </summary>
        /// <param name="steps">始まる時刻、行動の識別子、することの文の組。最初は read にする。</param>
        async Task StartStepsAsync(params (string Start, string ActionId, string Detail)[] steps)
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(steps);
            sandbox.Model.Hold();
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }

        /// <summary>12 時 25 分に read を始め、12 時 45 分に、stretch から始まる計画に作り直して乗り換える。</summary>
        async Task StartPastaAndSwitchAsync()
        {
            sandbox.Now = At(13, 12, 25);
            await sandbox.SavePlanAsync(Create(sandbox.Persona.Id, (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する")));
            sandbox.Model.ReplySteps(("12:25", "read", "パスタをゆでる"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
            sandbox.Now = At(13, 12, 45);
            sandbox.Model.Reply(("12:45", "絵を描く準備をする"), ("16:00", "絵を描く"));
            sandbox.Model.ReplySteps(("12:45", "stretch", "画材を並べる"));

            await sandbox.Loop.ReplanAsync("絵を描く約束をした", CancellationToken.None);
        }

        /// <summary>行動を始めたことの記録の、比べるための組。</summary>
        /// <param name="time">起きた時刻。</param>
        /// <param name="displayName">行動の表示名。</param>
        (Guid, DateTime, string, ActivityTone, string, string, string) Started(DateTime time, string displayName)
        {
            return (sandbox.Persona.Id, time, ActivityKinds.Action, ActivityTone.Normal, $"開始: {displayName}", "", "");
        }

        /// <summary>行動を終えたことの記録の、比べるための組。</summary>
        /// <param name="time">起きた時刻。</param>
        /// <param name="displayName">行動の表示名。</param>
        /// <param name="note">補足。</param>
        /// <param name="tone">調子。</param>
        (Guid, DateTime, string, ActivityTone, string, string, string) Ended(
            DateTime time, string displayName, string note, ActivityTone tone = ActivityTone.Normal)
        {
            return (sandbox.Persona.Id, time, ActivityKinds.Action, tone, $"終了: {displayName}", note, "");
        }
    }
}
