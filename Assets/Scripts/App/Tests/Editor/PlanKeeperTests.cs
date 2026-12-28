using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Living.Tests.Editor;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using Hmcs.PlanView;
using NUnit.Framework;

namespace Hmcs.App.Tests.Editor
{
    /// <summary>計画の持ち主を空に戻すことと、作り直せなかったときの知らせの文を確かめる。1 日を回す役と記録する部品は、本物である。</summary>
    public sealed class PlanKeeperTests
    {
        LivingSandbox sandbox;
        PlanKeeper keeper;

        /// <summary>テストごとに、9 時の計画で本を読んでいる 1 日につないだ、計画の持ち主を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await LivingSandbox.CreateAsync();
            keeper = new PlanKeeper(() => sandbox.Now);
            keeper.Follow(sandbox.Loop, sandbox.Recorder);
            sandbox.ReplyPlan();
            sandbox.Model.ReplySteps(("09:00", "read", "本を開く"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Runner.IsRunning && keeper.CurrentStep == 0);
        }

        /// <summary>回しているものを止めて、片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>空に戻すと、計画も、行動も、記録もなくなり、作り直しも頼めない。</summary>
        [Test]
        public void Clear_WhileDayRuns_LeavesNothing()
        {
            Assume.That(keeper.Plan, Is.Not.Null);
            Assume.That(keeper.Records, Is.Not.Empty);
            Assume.That(keeper.CanRemake, Is.True);

            keeper.Clear();

            Assert.That(keeper.Plan, Is.Null);
            Assert.That(keeper.Records, Is.Empty);
            Assert.That(keeper.Steps, Is.Empty);
            Assert.That(keeper.CurrentStep, Is.EqualTo(-1));
            Assert.That(keeper.RunningStart, Is.Null);
            Assert.That(keeper.CanRemake, Is.False);
        }

        /// <summary>空に戻したあとは、前の 1 日と、前の記録する部品の知らせを受け取らない。</summary>
        [Test]
        public async Task Clear_OldDayGoesOn_IsNotFollowed()
        {
            keeper.Clear();
            sandbox.Now = DailyPlanSamples.At(13, 9, 20);
            sandbox.Model.Reply(("09:20", "絵を描く"));
            sandbox.Model.ReplySteps(("09:20", "stretch", "画材を並べる"));

            await sandbox.Loop.ReplanAsync(null, CancellationToken.None);
            sandbox.Recorder.RecordRemakeFailed(sandbox.Persona.Id);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(keeper.Plan, Is.Null);
            Assert.That(keeper.Records, Is.Empty);
        }

        /// <summary>空に戻したあとで、もう一度つなぐと、新しい知らせを 1 回ずつ受け取る。</summary>
        [Test]
        public async Task Follow_AfterClear_ReceivesOnce()
        {
            keeper.Clear();
            keeper.Follow(sandbox.Loop, sandbox.Recorder);
            var before = sandbox.Records.Count;

            sandbox.Model.Reply(("09:20", "絵を描く"));
            sandbox.Now = DailyPlanSamples.At(13, 9, 20);
            var remade = await sandbox.Loop.ReplanAsync(null, CancellationToken.None);
            sandbox.Recorder.RecordRemakeFailed(sandbox.Persona.Id);

            Assert.That(keeper.Plan, Is.SameAs(remade));
            Assert.That(keeper.Records, Is.EquivalentTo(sandbox.Records.Skip(before)));
            Assert.That(sandbox.Records.Count, Is.GreaterThan(before));
        }

        /// <summary>作り直しの失敗は、種類に合った知らせの文になる。</summary>
        /// <param name="kind">AI への頼みの失敗の種類。</param>
        /// <param name="notice">計画の画面に出る文。</param>
        [TestCase(LlmFailureKind.Temporary, "計画を作り直せませんでした。少し待ってから、もう一度試してください。")]
        [TestCase(LlmFailureKind.UsageLimitReached, "ChatGPT の契約枠の上限になりました。メニューの「ChatGPT の利用」で確かめられます。")]
        [TestCase(LlmFailureKind.NeedsUserAction, "AI に接続できません。メニューから、ChatGPT とのつながりを確かめてください。")]
        public async Task RemakeAsync_ModelFails_EndsWithNoticeForKind(LlmFailureKind kind, string notice)
        {
            sandbox.Model.Fail(new LlmException(kind, "失敗しました。"));

            var error = await AsyncAssert.ThrowsAsync<PlanRemakeFailedException>(
                () => keeper.RemakeAsync(CancellationToken.None));

            Assert.That(error.Notice, Is.EqualTo(notice));
        }
    }
}
