using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Actions.Tests.Editor.ActionSandbox;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>実行中の行動が、することの文を読み、キャラクターに考えさせられることと、止められたら考えるのもやめることを確かめる。</summary>
    public sealed class ActionRunnerThinkTests
    {
        const string Detail = "土星の章を読む";
        const string Topic = "土星の環について読んだことを、どう思うか";

        ActionSandbox sandbox;

        /// <summary>テストごとに、実行の部品を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new ActionSandbox();
        }

        /// <summary>作った行動を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox.Dispose();
        }

        /// <summary>行動は、頼まれたときの、することの文をそのまま読める。決まっていなければ、空の文を読む。</summary>
        /// <param name="detail">することの文。</param>
        [TestCase(Detail)]
        [TestCase("")]
        public async Task Detail_IsGivenToAction(string detail)
        {
            var action = sandbox.Create();
            action.Finish();

            await sandbox.Runner.RunAsync(action, detail, At(10, 30), CancellationToken.None);

            Assert.That(action.Starts, Is.EqualTo(1));
            Assert.That(action.Context.Detail, Is.EqualTo(detail));
        }

        /// <summary>考えさせると、行動、することの文、考えることが口に渡り、考えた文が返り、行動は続く。</summary>
        [Test]
        public async Task ThinkAsync_WhileRunning_ReturnsThoughtAndKeepsRunning()
        {
            var action = sandbox.Create();
            var running = RunAsync(action).Preserve();

            var thought = await action.Context.ThinkAsync(Topic, CancellationToken.None);

            Assert.That(thought, Is.EqualTo("環が氷だと知って、少し身近に感じた"));
            Assert.That(sandbox.Mind.Requests, Is.EqualTo(new[] { ((ActionDefinition)action, Detail, Topic) }));
            Assert.That(sandbox.Runner.IsRunning, Is.True);
            Assert.That(sandbox.Notes, Is.Empty);
            action.Finish();
            Assert.That((await running).Outcome, Is.EqualTo(ActionOutcome.Completed));
        }

        /// <summary>考えられなければ null が返り、行動はそのまま終えられる。</summary>
        [Test]
        public async Task ThinkAsync_NoThought_ReturnsNullAndActionCompletes()
        {
            sandbox.Mind.Thought = null;
            var action = sandbox.Create();
            action.ThinkAndFinish(Topic);

            var result = await RunAsync(action);

            Assert.That(result.Outcome, Is.EqualTo(ActionOutcome.Completed));
            Assert.That(action.Thought, Is.Null);
            Assert.That(sandbox.Mind.Requests.Count, Is.EqualTo(1));
        }

        /// <summary>null、空、空白だけの考えることは、引数の誤りとして行動に返り、考えさせない。</summary>
        /// <param name="topic">断られるはずの、考えること。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \u3000\n")]
        public async Task ThinkAsync_BlankTopic_IsRefused(string topic)
        {
            await AssertRefusedAsync(topic);
        }

        /// <summary>4,001 文字の考えることは、引数の誤りとして行動に返り、考えさせない。</summary>
        [Test]
        public async Task ThinkAsync_TooLongTopic_IsRefused()
        {
            await AssertRefusedAsync(new string('星', 4001));
        }

        /// <summary>4,000 文字ちょうどの考えることは、考えさせられる。</summary>
        [Test]
        public async Task ThinkAsync_LongestTopic_IsAccepted()
        {
            var action = sandbox.Create();
            action.ThinkAndFinish(new string('星', 4000));

            await RunAsync(action);

            Assert.That(action.Thought, Is.EqualTo(sandbox.Mind.Thought));
        }

        /// <summary>メインスレッドの外から考えさせると、呼び方の誤りとして行動に返り、考えさせない。</summary>
        [Test]
        public async Task ThinkAsync_OutsideMainThread_IsRefused()
        {
            var action = sandbox.Create();
            var running = RunAsync(action).Preserve();
            var context = action.Context;

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await context.ThinkAsync(Topic, CancellationToken.None)));

            Assert.That(sandbox.Mind.Requests, Is.Empty);
            action.Finish();
            await running;
        }

        /// <summary>考えている間に持ち時間が来たら、取り消しの合図を渡していない行動でも、考えるのをやめて終わる。</summary>
        /// <param name="passesStop">行動が、取り消しの合図を渡すか。</param>
        [TestCase(true)]
        [TestCase(false)]
        public async Task ThinkAsync_TimeLimitWhileThinking_EndsAction(bool passesStop)
        {
            sandbox.Mind.IsHeld = true;
            var action = sandbox.Create();
            action.ThinkAndFinish(Topic, passesStop);
            var running = RunAsync(action).Preserve();
            await Frames.UntilAsync(() => sandbox.Mind.Requests.Count == 1);

            sandbox.Now = At(10, 30);

            Assert.That((await running).Outcome, Is.EqualTo(ActionOutcome.TimeLimitReached));
            Assert.That(sandbox.Mind.Cancellations, Is.EqualTo(1));
            Assert.That(action.Thought, Is.Null);
        }

        /// <summary>考えている間に実行を取り消すと、考えるのをやめて、取り消しとして終わる。</summary>
        [Test]
        public async Task ThinkAsync_CanceledByCaller_EndsAction()
        {
            sandbox.Mind.IsHeld = true;
            var action = sandbox.Create();
            action.ThinkAndFinish(Topic, passesStop: false);
            using var stop = new CancellationTokenSource();
            var running = sandbox.Runner.RunAsync(action, Detail, At(10, 30), stop.Token).Preserve();
            await Frames.UntilAsync(() => sandbox.Mind.Requests.Count == 1);

            stop.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await running);
            Assert.That(sandbox.Mind.Cancellations, Is.EqualTo(1));
        }

        /// <summary>行動が自分で作った合図を取り消すと、考えるのだけをやめて、行動は続く。</summary>
        [Test]
        public async Task ThinkAsync_CanceledByAction_KeepsRunning()
        {
            sandbox.Mind.IsHeld = true;
            var action = sandbox.Create();
            var running = RunAsync(action).Preserve();
            using var own = new CancellationTokenSource();
            var thinking = action.Context.ThinkAsync(Topic, own.Token).Preserve();

            own.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await thinking);
            Assert.That(sandbox.Runner.IsRunning, Is.True);
            Assert.That(action.StopRequested, Is.False);
            action.Finish();
            Assert.That((await running).Outcome, Is.EqualTo(ActionOutcome.Completed));
        }

        /// <summary>考えを待たずに行動が終わったら、残っている考えは取り消される。行動に渡した合図は、取り消さない。</summary>
        [Test]
        public async Task ThinkAsync_ActionEndsFirst_IsCanceled()
        {
            sandbox.Mind.IsHeld = true;
            var action = sandbox.Create();
            var running = RunAsync(action).Preserve();
            var thinking = action.Context.ThinkAsync(Topic, CancellationToken.None).Preserve();

            action.Finish();
            Assert.That((await running).Outcome, Is.EqualTo(ActionOutcome.Completed));

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await thinking);
            Assert.That(sandbox.Mind.Cancellations, Is.EqualTo(1));
            Assert.That(action.StopRequested, Is.False);
        }

        /// <summary>行動が終わったあとに、受け取ったものを使って考えさせると、取り消しとして終わり、考えさせない。</summary>
        [Test]
        public async Task ThinkAsync_AfterActionEnded_IsCanceled()
        {
            var action = sandbox.Create();
            action.Finish();
            await RunAsync(action);

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await action.Context.ThinkAsync(Topic, CancellationToken.None));

            Assert.That(sandbox.Mind.Requests, Is.Empty);
        }

        async UniTask AssertRefusedAsync(string topic)
        {
            var action = sandbox.Create();
            var running = RunAsync(action).Preserve();

            var error = await AsyncAssert.ThrowsAsync<ArgumentException>(
                async () => await action.Context.ThinkAsync(topic, CancellationToken.None));

            Assert.That(error.ParamName, Is.EqualTo("topic"));
            Assert.That(sandbox.Mind.Requests, Is.Empty);
            action.Finish();
            await running;
        }

        UniTask<ActionResult> RunAsync(FakeAction action)
        {
            return sandbox.Runner.RunAsync(action, Detail, At(10, 30), CancellationToken.None);
        }
    }
}
