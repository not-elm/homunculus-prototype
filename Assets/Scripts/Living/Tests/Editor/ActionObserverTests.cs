using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Remembering;
using Hmcs.Remembering.Tests.Editor;
using NUnit.Framework;
using UnityEngine;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>1 日を回している間に始めた行動を、観察の記憶にすることを確かめる。</summary>
    public sealed class ActionObserverTests
    {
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
        /// 9 時 27 分 30 秒に、することの文が「星座の本を開く」の行動を始めると、文が「星座の本を開く」、作った時刻が 9 時 27 分 30 秒の観察が足される。
        /// 作った時刻は、予定の上の時刻ではない。重要度と埋め込みも付く。
        /// </summary>
        [Test]
        public async Task StepStarted_AddsObservationAtClockTime()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "星座の本を開く"));

            sandbox.Now = At(13, 9, 27).AddSeconds(30);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);
            await SettleMemoriesAsync(2);

            var memories = await sandbox.ReadMemoriesAsync();
            Assert.That(memories.Select(memory => (memory.Kind, memory.Source, memory.Text, memory.Created)), Is.EqualTo(new[]
            {
                (MemoryKind.Observation, MemorySource.Action, "図鑑を読む", At(13, 9)),
                (MemoryKind.Observation, MemorySource.Action, "星座の本を開く", At(13, 9, 27).AddSeconds(30))
            }));
            Assert.That(memories.All(memory => memory.Importance == FakeMemoryModel.DefaultImportance && memory.Embedding != null), Is.True);
        }

        /// <summary>記憶を足しても、活動のログの記録は増えない。</summary>
        [Test]
        public async Task StepStarted_DoesNotAddActivityRecords()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"));
            await SettleMemoriesAsync(1);
            await Frames.WaitAsync();

            Assert.That(sandbox.Log.Saved.Select(record => record.Summary), Is.EqualTo(new[] { "開始: 本を読む" }));
        }

        /// <summary>始めた行動が終わっても、記憶は増えない。</summary>
        [Test]
        public async Task StepEnded_AddsNothing()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"));
            await SettleMemoriesAsync(1);

            sandbox.Now = At(13, 9, 40);
            sandbox.Read.Finish();
            await Frames.UntilAsync(() => sandbox.Ended.Count == 1);
            await sandbox.Keeper.WaitUntilIdleAsync();

            Assert.That((await sandbox.ReadMemoriesAsync()).Select(memory => memory.Text), Is.EqualTo(new[] { "図鑑を読む" }));
        }

        /// <summary>終わりの時刻が過ぎていて、始めずに飛ばした行動の観察は、足されない。</summary>
        [Test]
        public async Task StepSkipped_AddsNothing()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"), ("09:40", "sleep", "少し眠る"));

            sandbox.Now = At(13, 9, 45);
            await Frames.UntilAsync(() => sandbox.Sleep.Starts == 1);
            await SettleMemoriesAsync(2);

            Assert.That((await sandbox.ReadMemoriesAsync()).Select(memory => memory.Text), Is.EqualTo(new[] { "図鑑を読む", "少し眠る" }));
        }

        /// <summary>実行中の行動が、ログに「疑問を 1 つ調べた」と書くと、活動のログには記録が足され、記憶は増えない。</summary>
        [Test]
        public async Task LogActivity_AddsRecordButNoMemory()
        {
            await StartStepsAsync(("09:00", "read", "図鑑を読む"));
            await SettleMemoriesAsync(1);

            sandbox.Now = At(13, 9, 10);
            sandbox.Read.Context.LogActivity("疑問を 1 つ調べた");
            await Frames.UntilAsync(() => sandbox.Log.Saved.Count == 2);
            await sandbox.Keeper.WaitUntilIdleAsync();

            Assert.That(sandbox.Log.Saved[1].Summary, Is.EqualTo("疑問を 1 つ調べた"));
            Assert.That((await sandbox.ReadMemoriesAsync()).Select(memory => memory.Text), Is.EqualTo(new[] { "図鑑を読む" }));
        }

        /// <summary>記憶を保存できなくても、行動は実行され、1 日は続く。ログには種類だけが出て、することの文は出ない。</summary>
        [Test]
        public async Task CannotSaveMemory_DayContinues()
        {
            await sandbox.ExecuteAsync("CREATE TRIGGER refuse BEFORE INSERT ON memories BEGIN SELECT RAISE(ABORT, 'refused'); END");

            await StartStepsAsync(("09:00", "read", "図鑑を読む"), ("09:20", "stretch", "体を伸ばす"));
            sandbox.Now = At(13, 9, 20);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);
            await sandbox.Keeper.WaitUntilIdleAsync();

            Assert.That(sandbox.Loop.IsRunning, Is.True);
            Assert.That(logs.Count(log => log == "[Memory] 記憶を保存できなかった（IOException）。"), Is.EqualTo(2));
            Assert.That(logs, Has.None.Contains("図鑑"));
            Assert.That(await sandbox.ReadMemoriesAsync(), Is.Empty);
        }

        /// <summary>
        /// 9 時「本を読む」、12 時「昼食を作る」、23 時「眠る」の計画を保存しておき、渡した行動の並びで 1 日を回し始め、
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

        /// <summary>記憶の文が、渡した数だけ保存され、重要度と埋め込みを付け終わるまで待つ。</summary>
        /// <param name="count">保存されるのを待つ、記憶の文の数。</param>
        async Task SettleMemoriesAsync(int count)
        {
            await Frames.UntilAsync(() => sandbox.SavedMemories == count);
            await sandbox.Keeper.WaitUntilIdleAsync();
        }

        void CollectLog(string condition, string stackTrace, LogType type)
        {
            logs.Add(condition);
        }
    }
}
