using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>行動の間の考えを、前に頼み始めてから 5 分たつまで待たせ、頼まれた順に 1 つずつ頼むことを確かめる。</summary>
    public sealed class ThinkerPaceTests
    {
        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、考える部品を用意し、時計を 12 月 29 日 10 時 0 分 に合わせる。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            sandbox.Now = At(29, 10);
            sandbox.StartThinker();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>考えを受け取ってすぐに次を考えさせると、断られずに待ち、10 時 5 分に頼まれる。</summary>
        [Test]
        public async Task ThinkAsync_RightAfterPrevious_AsksFiveMinutesLater()
        {
            await ThinkAsync("1 つ目");
            sandbox.Delay.IsHeld = true;

            var second = ThinkAsync("2 つ目").Preserve();
            await AssertWaitsAsync(TimeSpan.FromMinutes(5));
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目" }));

            sandbox.Now = At(29, 10, 5);
            sandbox.Delay.Pass();
            Assert.That(await second, Is.EqualTo(FakeMemoryModel.DefaultThought));
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目", "2 つ目" }));
            Assert.That(sandbox.Model.ThoughtCalls.Last().Messages[0].Text, Does.Contain("（火曜日） 10:05\n"));
        }

        /// <summary>10 時 0 分に頼んだあと、10 時 3 分に頼まれたら、残りの 2 分だけ待つ。</summary>
        [Test]
        public async Task ThinkAsync_ThreeMinutesLater_WaitsRest()
        {
            await ThinkAsync("1 つ目");
            sandbox.Now = At(29, 10, 3);

            await ThinkAsync("2 つ目");

            Assert.That(sandbox.Delay.Requests, Is.EqualTo(new[] { TimeSpan.FromMinutes(2) }));
        }

        /// <summary>間隔は、答えを受け取った時刻ではなく、頼み始めた時刻から数える。</summary>
        [Test]
        public async Task ThinkAsync_SlowAnswer_CountsFromAsking()
        {
            var gate = sandbox.Model.ReplyThoughtLater("時間のかかった考え");
            var first = ThinkAsync("1 つ目").Preserve();
            await MemorySandbox.UntilAsync(() => AskedTopics().Length == 1);
            sandbox.Now = At(29, 10, 1);
            gate.TrySetResult();
            await first;

            await ThinkAsync("2 つ目");

            Assert.That(sandbox.Delay.Requests, Is.EqualTo(new[] { TimeSpan.FromMinutes(4) }));
        }

        /// <summary>失敗した頼みも、間隔に数える。</summary>
        [Test]
        public async Task ThinkAsync_AfterFailure_WaitsFiveMinutes()
        {
            sandbox.Model.FailThought(new LlmException(LlmFailureKind.Temporary, "混んでいます。"));
            Assert.That(await ThinkAsync("1 つ目"), Is.Null);

            await ThinkAsync("2 つ目");

            Assert.That(sandbox.Delay.Requests, Is.EqualTo(new[] { TimeSpan.FromMinutes(5) }));
        }

        /// <summary>前に頼んでから 5 分以上たっていれば、待たずに頼む。</summary>
        /// <param name="minute">次に考えさせる、10 時の分。</param>
        [TestCase(5)]
        [TestCase(20)]
        public async Task ThinkAsync_LongEnoughLater_DoesNotWait(int minute)
        {
            await ThinkAsync("1 つ目");
            sandbox.Now = At(29, 10, minute);

            await ThinkAsync("2 つ目");

            Assert.That(sandbox.Delay.Requests, Is.Empty);
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目", "2 つ目" }));
        }

        /// <summary>時計が 1 時間戻されても、5 分より長くは待たない。</summary>
        [Test]
        public async Task ThinkAsync_ClockSetBack_WaitsFiveMinutesAtMost()
        {
            await ThinkAsync("1 つ目");
            sandbox.Now = At(29, 9);

            await ThinkAsync("2 つ目");

            Assert.That(sandbox.Delay.Requests, Is.EqualTo(new[] { TimeSpan.FromMinutes(5) }));
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目", "2 つ目" }));
        }

        /// <summary>同時に 2 つ頼まれたら、1 つ目の答えを受け取り、間隔が明けてから、2 つ目を頼む。どちらも考えが返る。</summary>
        [Test]
        public async Task ThinkAsync_TwoAtOnce_AsksInOrder()
        {
            sandbox.Delay.IsHeld = true;
            var gate = sandbox.Model.ReplyThoughtLater("1 つ目の考え");
            sandbox.Model.ReplyThought("2 つ目の考え");

            var first = ThinkAsync("1 つ目").Preserve();
            var second = ThinkAsync("2 つ目").Preserve();
            await MemorySandbox.UntilAsync(() => AskedTopics().Length == 1);
            await UniTask.DelayFrame(3);
            Assert.That(sandbox.Delay.Requests, Is.Empty);

            gate.TrySetResult();
            Assert.That(await first, Is.EqualTo("1 つ目の考え"));
            await AssertWaitsAsync(TimeSpan.FromMinutes(5));
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目" }));

            sandbox.Now = At(29, 10, 5);
            sandbox.Delay.Pass();
            Assert.That(await second, Is.EqualTo("2 つ目の考え"));
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目", "2 つ目" }));
        }

        /// <summary>間隔が明けるのを待っている間に取り消すと、AI に頼まずに終わる。そのあとの頼みは、止まらずに進む。</summary>
        [Test]
        public async Task ThinkAsync_CanceledWhileWaiting_AsksNothing()
        {
            await ThinkAsync("1 つ目");
            sandbox.Delay.IsHeld = true;
            using var source = new CancellationTokenSource();
            var second = ThinkAsync("2 つ目", source.Token).Preserve();
            await AssertWaitsAsync(TimeSpan.FromMinutes(5));

            source.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await second);

            sandbox.Now = At(29, 10, 10);
            await ThinkAsync("3 つ目");
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目", "3 つ目" }));
        }

        /// <summary>順番を待っている間に取り消すと、すぐに終わる。その後ろの頼みは、まだ考えている頼みを追い越さない。</summary>
        [Test]
        public async Task ThinkAsync_CanceledInQueue_NextDoesNotOvertake()
        {
            var gate = sandbox.Model.ReplyThoughtLater("1 つ目の考え");
            using var source = new CancellationTokenSource();
            var first = ThinkAsync("1 つ目").Preserve();
            var second = ThinkAsync("2 つ目", source.Token).Preserve();
            var third = ThinkAsync("3 つ目").Preserve();
            await MemorySandbox.UntilAsync(() => AskedTopics().Length == 1);

            source.Cancel();
            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await second);
            await UniTask.DelayFrame(3);
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目" }));
            Assert.That(sandbox.Delay.Requests, Is.Empty);

            gate.TrySetResult();
            await first;
            await third;
            Assert.That(AskedTopics(), Is.EqualTo(new[] { "1 つ目", "3 つ目" }));
        }

        async UniTask AssertWaitsAsync(TimeSpan expected)
        {
            await MemorySandbox.UntilAsync(() => sandbox.Delay.Requests.Count > 0);
            Assert.That(sandbox.Delay.Requests, Is.EqualTo(new[] { expected }));
        }

        UniTask<string> ThinkAsync(string topic, CancellationToken cancellationToken = default)
        {
            return sandbox.Thinker.ThinkAsync("本を読む", topic, cancellationToken);
        }

        string[] AskedTopics()
        {
            return sandbox.Model.ThoughtCalls.Select(call => call.Messages[0].Text.Split(new[] { "# 考えること\n" }, StringSplitOptions.None)[1]).ToArray();
        }
    }
}
