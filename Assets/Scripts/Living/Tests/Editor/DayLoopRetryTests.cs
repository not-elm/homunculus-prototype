using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Actions.Tests.Editor;
using Hmcs.Llm;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Living.Tests.Editor
{
    /// <summary>AI に頼めないときに、間を空けて頼み直すことを確かめる。</summary>
    public sealed class DayLoopRetryTests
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

        /// <summary>待てば直る失敗のあとは、30 秒たってから頼み直す。待っている間は、行動を実行しない。</summary>
        [Test]
        public async Task RunAsync_TemporaryFailure_RetriesAfterThirtySeconds()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.Fail(Busy());
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);

            sandbox.Now = At(13, 9).AddSeconds(29);
            await Frames.WaitAsync(20);
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Runner.IsRunning, Is.False);

            sandbox.Now = At(13, 9).AddSeconds(30);
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);

            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(2));
            Assert.That(sandbox.Events, Does.Contain("schedule 09:00-12:00"));
        }

        /// <summary>失敗が続くと、頼み直すまでの間が倍になり、10 分で頭打ちになる。</summary>
        [Test]
        public async Task RunAsync_FailuresContinue_WaitsLongerUpToTenMinutes()
        {
            for (var i = 0; i < 7; i++) sandbox.Model.Fail(Busy());
            sandbox.Start();

            var waits = await CollectWaitsAsync(7);

            Assert.That(waits, Is.EqualTo(new[] { 30, 60, 120, 240, 480, 600, 600 }));
        }

        /// <summary>接続先が待つ時間を知らせたら、それより短くは待たない。知らせが短ければ、決めた間のままにする。</summary>
        /// <param name="toldSeconds">接続先が知らせる、待つ秒数。</param>
        /// <param name="expectedSeconds">実際に待つはずの秒数。</param>
        [TestCase(300, 300)]
        [TestCase(5, 30)]
        public async Task RunAsync_ServiceTellsHowLongToWait_WaitsAtLeastThat(int toldSeconds, int expectedSeconds)
        {
            sandbox.Model.Fail(new LlmException(
                LlmFailureKind.Temporary, "混んでいます。", retryAfter: TimeSpan.FromSeconds(toldSeconds)));
            sandbox.Start();

            var waits = await CollectWaitsAsync(1);

            Assert.That(waits, Is.EqualTo(new[] { expectedSeconds }));
        }

        /// <summary>使える行動が 1 つもない答えのあとも、30 秒たってから頼み直す。</summary>
        [Test]
        public async Task RunAsync_UnusableAnswer_RetriesAfterThirtySeconds()
        {
            await sandbox.SavePlanAsync();
            sandbox.Model.ReplySteps(("09:00", "fly", "空を飛ぶ"));
            sandbox.Model.ReplySteps(("09:00", "read", "図鑑を読む"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);
            Assert.That(sandbox.Events.Last(), Is.EqualTo("retry UnusableAnswer 09:00:30"));

            sandbox.Now = sandbox.Retries[0].At;
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }

        /// <summary>頼みが成功したあとの失敗では、間が 30 秒に戻る。</summary>
        [Test]
        public async Task RunAsync_FailureAfterSuccess_StartsFromThirtySecondsAgain()
        {
            for (var i = 0; i < 3; i++) sandbox.Model.Fail(Busy());
            sandbox.ReplyPlan();
            sandbox.Model.Fail(Busy());
            sandbox.Start();

            var waits = await CollectWaitsAsync(4);

            Assert.That(waits, Is.EqualTo(new[] { 30, 60, 120, 30 }));
            Assert.That(sandbox.Events, Does.Contain("plan 12/13"));
        }

        /// <summary>頼み直しを待つ間に予定が変わったら、頼み直しでは、そのときの予定を分ける。</summary>
        [Test]
        public async Task RunAsync_EntryChangesWhileWaiting_DecomposesNewEntry()
        {
            await sandbox.SavePlanAsync();
            sandbox.Now = At(13, 11, 59).AddSeconds(50);
            sandbox.Model.Fail(Busy());
            sandbox.Model.ReplySteps(("12:00", "stretch", "台所に立つ"));
            sandbox.Start();
            await Frames.UntilAsync(() => sandbox.Retries.Count == 1);

            sandbox.Now = At(13, 12).AddSeconds(20);
            await Frames.UntilAsync(() => sandbox.Stretch.Starts == 1);

            Assert.That(sandbox.Events, Does.Contain("retry Temporary 12:00:20").And.Contain("schedule 12:00-23:00"));
        }

        /// <summary>利用の上限が続いても、1 日を止めずに、知らされた 30 分ずつ待って頼み直す。</summary>
        [Test]
        public async Task RunAsync_UsageLimit_RetriesEveryThirtyMinutes()
        {
            await sandbox.SavePlanAsync();
            for (var i = 0; i < 2; i++)
            {
                sandbox.Model.Fail(new LlmException(
                    LlmFailureKind.UsageLimitReached, "上限です。", retryAfter: TimeSpan.FromMinutes(30)));
            }

            sandbox.Model.ReplySteps(("10:00", "read", "図鑑を読む"));
            sandbox.Start();

            Assert.That(await CollectWaitsAsync(2), Is.EqualTo(new[] { 1800, 1800 }));
            sandbox.Now = sandbox.Retries[1].At;
            await Frames.UntilAsync(() => sandbox.Read.Starts == 1);
        }

        static LlmException Busy()
        {
            return new LlmException(LlmFailureKind.Temporary, "混んでいます。");
        }

        /// <summary>頼み直しの知らせを、指定した数だけ待ち、それぞれの待つ秒数を返す。最後の知らせのあとは、時計を進めない。</summary>
        /// <param name="count">待つ知らせの数。</param>
        async Task<int[]> CollectWaitsAsync(int count)
        {
            var waits = new List<int>();
            for (var i = 0; i < count; i++)
            {
                var expected = i + 1;
                await Frames.UntilAsync(() => sandbox.Retries.Count == expected);
                waits.Add((int)(sandbox.Retries[i].At - sandbox.Now).TotalSeconds);
                if (expected < count) sandbox.Now = sandbox.Retries[i].At;
            }

            return waits.ToArray();
        }
    }
}
