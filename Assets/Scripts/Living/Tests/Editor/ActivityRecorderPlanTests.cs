using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Memory;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>計画を作ったこと、作り直したこと、作り直せなかったことを記録にすることと、保存の進め方を確かめる。</summary>
    public sealed class ActivityRecorderPlanTests
    {
        const string Reason = "16 時に一緒に絵を描く約束をした";

        readonly List<string> logs = new List<string>();
        LivingSandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、3 つの行動を用意し、ログを集め始める。</summary>
        [SetUp]
        public async Task SetUp()
        {
            logs.Clear();
            Application.logMessageReceived += CollectLog;
            sandbox = await LivingSandbox.CreateAsync();
        }

        /// <summary>回しているものを止めて、片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            Application.logMessageReceived -= CollectLog;
            await sandbox.DisposeAsync();
        }

        /// <summary>
        /// 今日の計画を新しく作って保存したら、作った時刻、予定の数、すべての予定を記録する。
        /// 予定の見出しは、保存された計画の始まる時刻で、次の日に始まる予定には「翌」を付ける。
        /// </summary>
        [Test]
        public async Task PlanCreated_NewPlan_RecordsEveryEntry()
        {
            sandbox.Now = At(13, 8, 52).AddSeconds(15);
            sandbox.Model.Reply(("09:00", "本を読む"), ("12:00", "昼食を作る"), ("23:00", "眠る"), ("01:00", "夜中に目を覚ます"));
            sandbox.Start();

            await Frames.UntilAsync(() => sandbox.Records.Count == 1);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (
                    sandbox.Persona.Id, At(13, 8, 52), ActivityKinds.Plan, ActivityTone.Normal, "今日の計画を作った", "予定 4 件",
                    "08:52=本を読む|12:00=昼食を作る|23:00=眠る|翌 01:00=夜中に目を覚ます")
            }));
        }

        /// <summary>保存されていた計画を読んだだけのときは、計画を作ったことを記録しない。</summary>
        [Test]
        public async Task PlanReady_SavedPlan_RecordsNoPlan()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();

            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.Events, Does.Contain("plan 12/13"));
            Assert.That(sandbox.Records.Select(record => record.Kind), Has.None.EqualTo(ActivityKinds.Plan));
        }

        /// <summary>午前 4 時を過ぎて、次の日の計画を新しく作ったら、それを記録する。</summary>
        [Test]
        public async Task PlanCreated_DayChanges_RecordsNextDayPlan()
        {
            await sandbox.SavePlanAsync();
            sandbox.Now = At(14, 3);
            sandbox.Model.ReplySteps(("03:00", "sleep", "眠っている"));
            sandbox.Model.Reply(("04:00", "眠る"), ("08:00", "本を読む"));
            sandbox.Model.ReplySteps(("04:00", "sleep", "まだ眠っている"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);

            sandbox.Now = At(14, 4);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 2);

            Assert.That(ToTuples(sandbox.Records.Where(record => record.Kind == ActivityKinds.Plan)), Is.EqualTo(new[]
            {
                (
                    sandbox.Persona.Id, At(14, 4), ActivityKinds.Plan, ActivityTone.Normal, "今日の計画を作った", "予定 2 件",
                    "04:00=眠る|08:00=本を読む")
            }));
        }

        /// <summary>作り直し（<c>ReplanAsync</c>）では、計画を作ったことを記録しない。</summary>
        [Test]
        public async Task PlanRemade_DoesNotRecordCreation()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Hold();
            sandbox.Start();
            await sandbox.Model.WaitForCallsAsync(1);
            sandbox.Model.Reply(("09:00", "絵を描く"));
            sandbox.Model.Hold();

            await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);
            await Frames.WaitAsync();

            Assert.That(sandbox.Records, Is.Empty);
        }

        /// <summary>
        /// 会話からの作り直しは、きっかけと、これからの予定の数の変わり方を補足にし、理由の文と、頼んだ時刻より後の予定を、詳しい中身に入れる。
        /// </summary>
        [Test]
        public void RecordRemade_FromConversation_RecordsReasonAndEntriesAhead()
        {
            sandbox.Now = At(13, 12, 45).AddSeconds(50);

            sandbox.Recorder.RecordRemade(ReplanTrigger.Conversation, Reason, 6, RemadePlan(), At(13, 12, 45).AddSeconds(20));

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (
                    sandbox.Persona.Id, At(13, 12, 45), ActivityKinds.Plan, ActivityTone.Normal, "計画を作り直した",
                    "会話から・残り 6 件 → 5 件",
                    $"={Reason}|12:45=絵を描く準備をする|14:00=買い物に行く|16:00=絵を描く|19:00=夕食にする|翌 01:00=眠る")
            }));
        }

        /// <summary>「作り直す」からの作り直しは、きっかけをそのように書き、理由がなければ、詳しい中身に理由を入れない。</summary>
        /// <param name="reason">渡す理由の文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \n")]
        public void RecordRemade_FromUserRequestWithoutReason_RecordsOnlyEntries(string reason)
        {
            sandbox.Now = At(13, 12, 45);

            sandbox.Recorder.RecordRemade(ReplanTrigger.UserRequest, reason, 4, RemadePlan(), At(13, 12, 45));

            Assert.That(sandbox.Records.Single().Note, Is.EqualTo("「作り直す」から・残り 4 件 → 5 件"));
            Assert.That(
                ToText(sandbox.Records.Single().Details),
                Is.EqualTo("12:45=絵を描く準備をする|14:00=買い物に行く|16:00=絵を描く|19:00=夕食にする|翌 01:00=眠る"));
        }

        /// <summary>行動の途中で乗り換えたときは、途中でやめた行動の終わりの記録が、計画を作り直したことの記録より前になる。</summary>
        [Test]
        public async Task RecordRemade_AfterSwitchingWhileActing_ComesAfterAbandonedStep()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
            sandbox.Now = At(13, 9, 20);
            sandbox.Model.Reply(("09:20", "絵を描く"), ("16:00", "散歩する"));
            sandbox.Model.Hold();

            var remade = await sandbox.Loop.ReplanAsync(Reason, CancellationToken.None);
            sandbox.Recorder.RecordRemade(ReplanTrigger.Conversation, Reason, 2, remade, At(13, 9, 20));

            Assert.That(sandbox.Records.Select(record => (record.Summary, record.Note)), Is.EqualTo(new[]
            {
                ("開始: 本を読む", ""), ("終了: 本を読む", "途中でやめた・20 分"), ("計画を作り直した", "会話から・残り 2 件 → 2 件")
            }));
        }

        /// <summary>計画がない、予定の数が負、きっかけが決まっていない値、のどれも断り、何も記録しない。</summary>
        [Test]
        public void RecordRemade_BadArguments_AreRefused()
        {
            var plan = RemadePlan();
            var time = At(13, 12, 45);

            Assert.Throws<ArgumentNullException>(
                () => sandbox.Recorder.RecordRemade(ReplanTrigger.Conversation, Reason, 1, null, time));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => sandbox.Recorder.RecordRemade(ReplanTrigger.Conversation, Reason, -1, plan, time));
            Assert.Throws<ArgumentOutOfRangeException>(
                () => sandbox.Recorder.RecordRemade((ReplanTrigger)9, Reason, 1, plan, time));
            Assert.That(sandbox.Records, Is.Empty);
        }

        /// <summary>作り直せなかったことは、控えめな調子で記録し、詳しい中身を入れない。</summary>
        [Test]
        public void RecordRemakeFailed_RecordsQuietNoteWithoutDetails()
        {
            sandbox.Now = At(13, 12, 46).AddSeconds(5);

            sandbox.Recorder.RecordRemakeFailed(sandbox.Persona.Id);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (
                    sandbox.Persona.Id, At(13, 12, 46), ActivityKinds.Plan, ActivityTone.Quiet, "計画を作り直せなかった",
                    "今の計画を続ける", "")
            }));
        }

        /// <summary>記録は、保存を待たずに、作った順に知らせる。保存は、作った順に、1 つずつ行う。</summary>
        [Test]
        public async Task Recorded_SeveralRecords_AreReportedAtOnceAndSavedOneByOne()
        {
            sandbox.Log.Hold();

            sandbox.Recorder.RecordRemakeFailed(sandbox.Persona.Id);
            sandbox.Recorder.RecordRemade(ReplanTrigger.UserRequest, null, 4, RemadePlan(), At(13, 12, 45));
            sandbox.Recorder.RecordRemakeFailed(sandbox.Persona.Id);

            Assert.That(sandbox.Records.Count, Is.EqualTo(3));
            await Frames.WaitAsync();
            Assert.That(sandbox.Log.Requests, Is.EqualTo(1));
            Assert.That(sandbox.Log.Saved, Is.Empty);

            sandbox.Log.Release();
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count == 3);

            Assert.That(sandbox.Log.Saved, Is.EqualTo(sandbox.Records));
            Assert.That(sandbox.Log.MostAtOnce, Is.EqualTo(1));
        }

        /// <summary>
        /// 記録を保存できなくても、次の行動が始まり、あとの記録は保存される。ログには、保存できなかったことと記録の種類が出て、記録の文は出ない。
        /// </summary>
        [Test]
        public async Task Recorded_SaveFails_KeepsRunningAndLogsOnlyKind()
        {
            LogAssert.Expect(LogType.Warning, new Regex(@"^\[Living\] .*action"));
            sandbox.Log.Fail(new IOException("図鑑を読む を書けません。"));
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Model.Hold();
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            sandbox.Now = At(13, 9, 20);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);
            sandbox.Now = At(13, 9, 50);
            sandbox.Stretch.Finish();
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count == 3);

            Assert.That(sandbox.Loop.IsRunning, Is.True);
            Assert.That(
                sandbox.Records.Select(record => record.Summary),
                Is.EqualTo(new[] { "開始: 本を読む", "終了: 本を読む", "開始: 体を伸ばす", "終了: 体を伸ばす" }));
            Assert.That(
                sandbox.Log.Saved.Select(record => record.Summary),
                Is.EqualTo(new[] { "終了: 本を読む", "開始: 体を伸ばす", "終了: 体を伸ばす" }));
            Assert.That(logs, Has.None.Contains("図鑑を読む"));
            Assert.That(logs, Has.None.Contains("本を読む"));
        }

        /// <summary>理由の文に、保存できない文字が入っていて、記録を作れないときは、例外を投げずに、ログに種類だけを出す。</summary>
        [Test]
        public void RecordRemade_ReasonCannotBeStored_SkipsRecordWithoutThrowing()
        {
            LogAssert.Expect(LogType.Warning, "[Living] 記録を作れなかった（種類: plan、ArgumentException）。");

            Assert.DoesNotThrow(() => sandbox.Recorder.RecordRemade(
                ReplanTrigger.Conversation, "絵を\0描く約束をした", 6, RemadePlan(), At(13, 12, 45)));

            Assert.That(sandbox.Records, Is.Empty);
            Assert.That(logs, Has.None.Contains("約束をした"));
        }

        /// <summary>作り直しを記録しても、ログに、理由の文も、予定の文も出ない。</summary>
        [Test]
        public async Task RecordRemade_WritesNoRecordTextToLog()
        {
            sandbox.Recorder.RecordRemade(ReplanTrigger.Conversation, Reason, 6, RemadePlan(), At(13, 12, 45));
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count == 1);

            Assert.That(logs, Has.None.Contains(Reason));
            Assert.That(logs, Has.None.Contains("絵を描く"));
            Assert.That(logs, Has.None.Contains("計画を作り直した"));
        }

        /// <summary>12 時 45 分より前に 2 個、12 時 45 分から後に 5 個の予定がある、12 月 13 日の計画。</summary>
        DailyPlan RemadePlan()
        {
            return Create(
                sandbox.Persona.Id,
                (At(13, 9), "本を読む"),
                (At(13, 12), "昼食を作る"),
                (At(13, 12, 45), "絵を描く準備をする"),
                (At(13, 14), "買い物に行く"),
                (At(13, 16), "絵を描く"),
                (At(13, 19), "夕食にする"),
                (At(14, 1), "眠る"));
        }

        void CollectLog(string condition, string stackTrace, LogType type)
        {
            logs.Add(condition);
        }
    }
}
