using System.Linq;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Remembering;
using Hmcs.Remembering.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>1 日を回している間の行動が、することの文を読み、考えさせて、考えが記憶に残ることを確かめる。</summary>
    public sealed class DayLoopThinkTests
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

        /// <summary>計画を分けたときの、することの文を、行動が読める。</summary>
        [Test]
        public async Task StepStarted_ActionReadsDetail()
        {
            await StartReadingAsync();

            Assert.That(sandbox.Read.Context.Detail, Is.EqualTo("土星の章を読む"));
        }

        /// <summary>
        /// 行動が考えさせると、考えた文を受け取り、始めたことの観察のあとに、考えの記憶が 1 件残る。
        /// 活動のログの記録は、行動の始まりと終わりだけで、考えの分は増えない。
        /// </summary>
        [Test]
        public async Task ActionThinks_KeepsThoughtWithoutActivityRecord()
        {
            sandbox.Read.ThinkAndFinish("土星の環について読んだことを、どう思うか");

            await StartReadingAsync();
            await Frames.UntilAsync(() => sandbox.Ended.Count == 1);
            await Frames.UntilAsync(() => sandbox.SavedMemories == 2);
            await sandbox.Keeper.WaitUntilIdleAsync();

            Assert.That(sandbox.Read.Thought, Is.EqualTo(FakeMemoryModel.DefaultThought));
            Assert.That(
                sandbox.MemoryModel.ThoughtCalls.Single().Messages[0].Text, Does.Contain("# 今していること\n本を読む: 土星の章を読む\n"));
            Assert.That(
                (await sandbox.ReadMemoriesAsync()).Select(memory => (memory.Kind, memory.Source, memory.Text, memory.Created)),
                Is.EqualTo(new[]
                {
                    (MemoryKind.Observation, MemorySource.Action, "土星の章を読む", At(13, 9)),
                    (MemoryKind.Thought, MemorySource.Action, FakeMemoryModel.DefaultThought, At(13, 9))
                }));
            Assert.That(sandbox.Records.Select(record => record.Summary), Is.EqualTo(new[] { "開始: 本を読む", "終了: 本を読む" }));
        }

        async Task StartReadingAsync()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "read", "土星の章を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }
    }
}
