using System;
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
    /// <summary>終わった行動と、乗り換えで止めた行動を、記録にすることを確かめる。</summary>
    public sealed class ActivityRecorderActionTests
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

        /// <summary>
        /// 自分で終わった行動は、始めた時刻、することの文、終えたこととかかった時間を、ふつうの調子で記録する。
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
        public async Task StepEnded_FinishesItself_RecordsFinishedWithTimeTaken(int seconds, string expectedNote)
        {
            await StartStepsAsync(("09:00", "read", "星座の本を開く"));

            sandbox.Now = At(13, 9).AddSeconds(seconds);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (sandbox.Persona.Id, At(13, 9), ActivityKinds.Action, ActivityTone.Normal, "星座の本を開く", expectedNote, "")
            }));
        }

        /// <summary>持ち時間が来て終わった行動も、終えたものとして、ふつうの調子で記録する。</summary>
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
            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (sandbox.Persona.Id, At(13, 9, 40), ActivityKinds.Action, ActivityTone.Normal, "図鑑を読む", "終えた・1 時間 50 分", "")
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
            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (sandbox.Persona.Id, At(13, 18, 30), ActivityKinds.Action, ActivityTone.Failed, "夕食を食べる", "失敗した", "")
            }));
        }

        /// <summary>終わりの時刻が過ぎていて、始めずに飛ばした行動は、記録しない。</summary>
        [Test]
        public async Task StepSkipped_IsNotRecorded()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"), ("09:40", "sleep", "少し眠る"));

            sandbox.Now = At(13, 9, 45);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);

            Assert.That(sandbox.Stretch.Starts, Is.Zero);
            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (sandbox.Persona.Id, At(13, 9), ActivityKinds.Action, ActivityTone.Normal, "図鑑を読む", "終えた・45 分", "")
            }));
        }

        /// <summary>記録の時刻は、予定の上の始まりの時刻ではなく、行動を始めたときの時計の時刻で、秒を切り捨てる。</summary>
        [Test]
        public async Task StepEnded_StartedLaterThanScheduled_RecordsClockTimeOfStart()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Now = At(13, 9, 27).AddSeconds(30);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            sandbox.Now = At(13, 9, 50).AddSeconds(30);
            sandbox.Stretch.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 2);

            Assert.That(sandbox.Records[1].Time, Is.EqualTo(At(13, 9, 27)));
            Assert.That(sandbox.Records[1].Note, Is.EqualTo("終えた・23 分"));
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
            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(recorded, Is.Zero);
        }

        /// <summary>
        /// 行動の途中で、作り直した計画に乗り換えたら、その行動を、途中でやめたものとして、控えめな調子で記録する。
        /// 止めた行動が終わったあとに、もう一度は記録しない。
        /// </summary>
        [Test]
        public async Task PlanSwitched_WhileActing_RecordsAbandonedStep()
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
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (sandbox.Persona.Id, At(13, 12, 25), ActivityKinds.Action, ActivityTone.Quiet, "パスタをゆでる", "途中でやめた・20 分", "")
            }));
        }

        /// <summary>行動をしていないときに乗り換えても、行動の記録は足さない。</summary>
        [Test]
        public async Task PlanSwitched_WhileDecomposing_RecordsNoAction()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Hold();
            sandbox.Start();
            await sandbox.Model.WaitForCallsAsync(1);
            sandbox.Model.Reply(("09:00", "絵を描く"), ("16:00", "散歩する"));
            sandbox.Model.ReplySteps(("09:00", "stretch", "画材を並べる"));

            await sandbox.Loop.ReplanAsync("絵を描く約束をした", CancellationToken.None);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Records, Is.Empty);
        }

        /// <summary>行動の途中で 1 日を回すのを止めても、その行動は記録しない。</summary>
        [Test]
        public async Task LoopStopped_WhileActing_RecordsNothing()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"));
            sandbox.Now = At(13, 9, 30);

            sandbox.Stop();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await sandbox.Running);

            Assert.That(sandbox.Records, Is.Empty);
            Assert.That(sandbox.Log.Requests, Is.Zero);
        }

        /// <summary>
        /// することの文に、保存できない文字が入っていて、記録を作れない行動は、記録せずに、ログに種類だけを出す。
        /// 1 日は止まらず、次の行動は記録する。
        /// </summary>
        [Test]
        public async Task StepEnded_DetailCannotBeStored_SkipsRecordAndKeepsRunning()
        {
            LogAssert.Expect(LogType.Warning, "[Living] 記録を作れなかった（種類: action、ArgumentException）。");
            await StartStepsAsync(("09:00", "read", "星座の\0本を開く"), ("10:00", "stretch", "体を伸ばす"));

            sandbox.Now = At(13, 10);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);
            sandbox.Now = At(13, 10, 30);
            sandbox.Stretch.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(sandbox.Records[0].Summary, Is.EqualTo("体を伸ばす"));
            Assert.That(sandbox.Running.Status.IsCompleted(), Is.False);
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
    }
}
