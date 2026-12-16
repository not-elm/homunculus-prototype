using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Memory;
using NUnit.Framework;
using UnityEngine;
using static Hmcs.Memory.Tests.Editor.ActivitySamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>実行中の行動が書いた文を、記録にすることを確かめる。</summary>
    public sealed class ActivityRecorderNoteTests
    {
        const string Note = "疑問「星座の数」を調べた";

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

        /// <summary>行動の途中で書いた文は、書いた時刻に、種類 <c>action-note</c> の、ふつうの調子の記録になり、始めたことと終えたことの間に並ぶ。</summary>
        [Test]
        public async Task RecordNote_WhileActing_ComesBetweenStartAndEnd()
        {
            await StartReadAsync();

            sandbox.Now = At(13, 9, 10).AddSeconds(30);
            sandbox.Recorder.RecordNote(Note);
            sandbox.Now = At(13, 9, 40);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Records.Count == 3);

            Assert.That(ToTuples(sandbox.Records), Is.EqualTo(new[]
            {
                (sandbox.Persona.Id, At(13, 9), ActivityKinds.Action, ActivityTone.Normal, "開始: 本を読む", "", ""),
                (sandbox.Persona.Id, At(13, 9, 10), ActivityKinds.ActionNote, ActivityTone.Normal, Note, "", ""),
                (sandbox.Persona.Id, At(13, 9, 40), ActivityKinds.Action, ActivityTone.Normal, "終了: 本を読む", "終えた・40 分", "")
            }));
        }

        /// <summary>1 日を回す中で、行動が受け取ったものを通して書いた文も、始めたことと終えたことの間に並ぶ。開発用のログには、その文は出ない。</summary>
        [Test]
        public async Task LogActivity_FromActionInDayLoop_ComesBetweenStartAndEnd()
        {
            await StartReadAsync();

            sandbox.Now = At(13, 9, 10);
            sandbox.Read.Context.LogActivity(Note);
            sandbox.Now = At(13, 9, 40);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count == 3);

            Assert.That(sandbox.Records.Select(record => (record.Time, record.Kind, record.Summary)), Is.EqualTo(new[]
            {
                (At(13, 9), ActivityKinds.Action, "開始: 本を読む"),
                (At(13, 9, 10), ActivityKinds.ActionNote, Note),
                (At(13, 9, 40), ActivityKinds.Action, "終了: 本を読む")
            }));
            Assert.That(sandbox.Log.Saved, Is.EqualTo(sandbox.Records));
            Assert.That(logs, Has.None.Contains("星座の数"));
        }

        /// <summary>始めた分のうちに書いた文は、同じ時刻の、始めたことの記録のあとに並び、その順に保存される。</summary>
        [Test]
        public async Task RecordNote_InStartMinute_ComesAfterStart()
        {
            await StartReadAsync();

            sandbox.Recorder.RecordNote(Note);
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count == 2);

            Assert.That(sandbox.Records.Select(record => (record.Time, record.Summary)), Is.EqualTo(new[]
            {
                (At(13, 9), "開始: 本を読む"), (At(13, 9), Note)
            }));
            Assert.That(sandbox.Log.Saved, Is.EqualTo(sandbox.Records));
        }

        /// <summary>乗り換えで行動の終わりを記録したあとに書いた文は、記録しない。行動が実際に止まる前でも同じである。</summary>
        [Test]
        public async Task RecordNote_AfterPlanSwitched_IsNotRecorded()
        {
            sandbox.Now = At(13, 12, 25);
            await sandbox.SavePlanAsync(Create(sandbox.Persona.Id, (At(13, 12), "昼食を作る"), (At(13, 15), "散歩する")));
            sandbox.Model.ReplySteps(("12:25", "read", "パスタをゆでる"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
            sandbox.Read.HoldAfterStop();
            sandbox.Now = At(13, 12, 45);
            sandbox.Model.Reply(("12:45", "絵を描く準備をする"), ("16:00", "絵を描く"));
            sandbox.Model.Hold();

            await sandbox.Loop.ReplanAsync("絵を描く約束をした", CancellationToken.None);
            sandbox.Recorder.RecordNote("鍋の火を止めた");
            await Frames.WaitAsync();

            Assert.That(sandbox.Read.StopRequested, Is.True);
            Assert.That(sandbox.Records.Select(record => record.Summary), Is.EqualTo(new[] { "開始: 本を読む", "終了: 本を読む" }));
        }

        /// <summary>行動をしていないときに書いた文は、記録しない。</summary>
        [Test]
        public void RecordNote_NotActing_RecordsNothing()
        {
            Assert.DoesNotThrow(() => sandbox.Recorder.RecordNote(Note));

            Assert.That(sandbox.Records, Is.Empty);
        }

        /// <summary>行動の途中でも、空か空白だけの文と、保存できない文字を含む文は、引数の誤りとして断り、記録しない。</summary>
        /// <param name="text">決まりに合わない文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase("\n\t")]
        [TestCase("鍋の\0火を止めた")]
        public async Task RecordNote_TextAgainstRule_IsRefused(string text)
        {
            await StartReadAsync();

            var error = Assert.Throws<ArgumentException>(() => sandbox.Recorder.RecordNote(text));

            Assert.That(error.ParamName, Is.EqualTo("text"));
            Assert.That(sandbox.Records.Select(record => record.Summary), Is.EqualTo(new[] { "開始: 本を読む" }));
        }

        /// <summary>対になっていないサロゲートを含む文も、引数の誤りとして断る。</summary>
        /// <remarks>属性の文字列は UTF-8 で持たれ、対になっていないサロゲートが置き換わるので、<c>TestCase</c> にせず、ここで書く。</remarks>
        [Test]
        public async Task RecordNote_LoneSurrogate_IsRefused()
        {
            await StartReadAsync();

            var error = Assert.Throws<ArgumentException>(() => sandbox.Recorder.RecordNote("鍋の\ud83c火を止めた"));

            Assert.That(error.ParamName, Is.EqualTo("text"));
            Assert.That(sandbox.Records.Select(record => record.Summary), Is.EqualTo(new[] { "開始: 本を読む" }));
        }

        /// <summary>文の記録を保存できなくても、例外にならず、行動は続く。ログには種類だけが出て、文は出ない。</summary>
        [Test]
        public async Task RecordNote_SaveFails_KeepsActingAndLogsOnlyKind()
        {
            await StartReadAsync();
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count == 1);
            sandbox.Log.Fail(new IOException($"{Note} を書けません。"));

            Assert.DoesNotThrow(() => sandbox.Recorder.RecordNote(Note));
            await Frames.UntilAsync(() => logs.Any(log => log.Contains("action-note")));

            Assert.That(logs, Does.Contain("[Living] 記録を保存できなかった（種類: action-note、IOException）。"));
            Assert.That(logs, Has.None.Contains("星座の数"));
            Assert.That(sandbox.Read.StopRequested, Is.False);
            Assert.That(sandbox.Loop.IsRunning, Is.True);
        }

        /// <summary>9 時「本を読む」、12 時「昼食を作る」、23 時「眠る」の計画を保存しておき、9 時に read を始める。そのあとの AI への頼みは、待たせる。</summary>
        async Task StartReadAsync()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Model.Hold();
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }

        void CollectLog(string condition, string stackTrace, LogType type)
        {
            logs.Add(condition);
        }
    }
}
