using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>作り直しの頼みの順番、取り消し、間違った頼みの断りを確かめる。</summary>
    public sealed class DailyPlannerReplanOrderTests
    {
        static readonly string[] Abilities = { "本を読む" };
        static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(10);

        PlanningSandbox sandbox;

        /// <summary>テストごとに、空のデータベースを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await PlanningSandbox.CreateAsync();
        }

        /// <summary>データベースを片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>続けて 2 回頼むと、2 回目は 1 回目が終わってから送られ、1 回目が作った予定をもとにする。</summary>
        [Test]
        public async Task ReplanAsync_TwiceInARow_SecondStartsFromFirstResult()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply(("13:20", "眠る"));
            var first = sandbox.ReplanAsync(At(13, 13, 20));
            var second = sandbox.ReplanAsync(At(13, 13, 20));
            await WaitUntilModelIsAskedAsync();
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));

            held.TrySetResult(FakeLanguageModel.ToAnswer(("13:20", "絵を描く準備をする"), ("16:00", "絵を描く")));
            await first;
            var plan = await second.Timeout(AnswerTimeout);

            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(2));
            Assert.That(
                sandbox.Model.Calls[1].Material,
                Does.Contain("# 今日のこれからの予定（作り直す前）\n- 13:20 絵を描く準備をする\n- 16:00 絵を描く"));
            Assert.That(sandbox.Model.Calls[1].Material, Does.Not.Contain("散歩する"));
            Assert.That(ToPairs(plan), Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 13, 20), "眠る") }));
        }

        /// <summary>先の作り直しが失敗しても、後の作り直しは、そのとき保存されている計画をもとに進む。</summary>
        [Test]
        public async Task ReplanAsync_FirstOfTwoFails_SecondStillRuns()
        {
            await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply(("13:20", "眠る"));
            var first = sandbox.ReplanAsync(At(13, 13, 20));
            var second = sandbox.ReplanAsync(At(13, 13, 20));
            await WaitUntilModelIsAskedAsync();

            held.TrySetException(new LlmException(LlmFailureKind.Temporary, "つながりません。"));

            await AsyncAssert.ThrowsAsync<LlmException>(async () => await first);
            Assert.That(
                ToPairs(await second.Timeout(AnswerTimeout)),
                Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 13, 20), "眠る") }));
            Assert.That(sandbox.Model.Calls[1].Material, Does.Contain("- 15:00 散歩する"));
        }

        /// <summary>計画を作っている途中で頼むと、計画が保存されてから始まり、その計画を作り直す。</summary>
        [Test]
        public async Task ReplanAsync_WhilePlanIsBeingCreated_RemakesCreatedPlan()
        {
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply(("09:30", "眠る"));
            var created = sandbox.AskAsync(At(13, 9));
            var remade = sandbox.ReplanAsync(At(13, 9, 30));
            await WaitUntilModelIsAskedAsync();
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));

            held.TrySetResult(FakeLanguageModel.ToAnswer(("09:00", "本を読む"), ("12:00", "散歩する")));
            await created;
            var plan = await remade.Timeout(AnswerTimeout);

            Assert.That(sandbox.Model.Calls[1].Material, Does.Contain("# 今日のここまでの予定\n- 09:00 本を読む"));
            Assert.That(sandbox.Model.Calls[1].Material, Does.Contain("- 12:00 散歩する"));
            Assert.That(ToPairs(plan), Is.EqualTo(new[] { (At(13, 9), "本を読む"), (At(13, 9, 30), "眠る") }));
        }

        /// <summary>答えを待っている頼みを取り消すと、AI への頼みも取り消され、計画は変わらない。次の頼みはできる。</summary>
        [Test]
        public async Task ReplanAsync_CanceledWhileWaitingForAnswer_KeepsPlan()
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            using var source = new CancellationTokenSource();
            sandbox.Model.Hold();
            var canceled = sandbox.ReplanAsync(At(13, 13, 20), cancellationToken: source.Token).SuppressCancellationThrow();
            await WaitUntilModelIsAskedAsync();

            source.Cancel();

            Assert.That((await canceled).IsCanceled, Is.True);
            Assert.That(sandbox.Model.Calls[0].CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(before)));

            sandbox.Model.Reply(("13:20", "眠る"));
            Assert.That(await sandbox.ReplanAsync(At(13, 13, 20)).Timeout(AnswerTimeout), Is.Not.Null);
        }

        /// <summary>ペルソナのない頼みは断る。</summary>
        [Test]
        public async Task ReplanAsync_NoPersona_IsRejected()
        {
            await AssertRejectedAsync(
                "persona", () => sandbox.Planner.ReplanAsync(null, Abilities, null, At(13, 13), CancellationToken.None));
        }

        /// <summary>できることが 1 つもない頼みと、空の項目が混じった頼みは断る。</summary>
        [Test]
        public async Task ReplanAsync_NoAbility_IsRejected()
        {
            foreach (var abilities in new[] { null, new string[0], new[] { "本を読む", "　" }, new string[] { null } })
            {
                await AssertRejectedAsync("abilities", () => sandbox.Planner.ReplanAsync(
                    sandbox.Persona, abilities, null, At(13, 13), CancellationToken.None));
            }
        }

        /// <summary>協定世界時だと示された時刻の頼みは断る。</summary>
        [Test]
        public async Task ReplanAsync_UtcTime_IsRejected()
        {
            await AssertRejectedAsync("now", () => sandbox.ReplanAsync(DateTime.SpecifyKind(At(13, 13), DateTimeKind.Utc)));
        }

        /// <summary>メインスレッドの外からの頼みは断る。</summary>
        [Test]
        public async Task ReplanAsync_OutsideMainThread_IsRefused()
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));
            sandbox.Model.Reply(("13:00", "眠る"));

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.ReplanAsync(At(13, 13))));

            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(before)));
        }

        async UniTask AssertRejectedAsync(string expectedParamName, Func<UniTask<DailyPlan>> replan)
        {
            var before = await sandbox.SaveAsync((At(13, 9), "本を読む"), (At(13, 15), "散歩する"));

            var error = await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await replan());

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(before)));
        }

        /// <summary>頼みが AI に届き、さらに、それまでに頼んだ読み込みがすべて終わるまで待つ。</summary>
        async UniTask WaitUntilModelIsAskedAsync()
        {
            await sandbox.Model.WaitForCallsAsync(1);
            await sandbox.FindSavedAsync();
        }
    }
}
