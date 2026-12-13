using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>続けて頼んだときの順番と、取り消しを確かめる。</summary>
    public sealed class DailyPlannerOrderTests
    {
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

        /// <summary>終わるのを待たずに続けて 2 回頼んでも、AI を呼ぶのは 1 回で、どちらにも同じ計画が返る。</summary>
        [Test]
        public async Task GetOrCreateAsync_TwiceInARow_CreatesOnePlan()
        {
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply(("09:00", "絵を描く"));
            var first = sandbox.AskAsync(At(13, 9));
            var second = sandbox.AskAsync(At(13, 9));
            await WaitUntilModelIsAskedAsync();

            held.TrySetResult(FakeLanguageModel.ToAnswer(("09:00", "本を読む")));
            var (firstPlan, secondPlan) = await UniTask.WhenAll(first, second);

            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
            Assert.That(ToPairs(firstPlan), Is.EqualTo(new[] { (At(13, 9), "本を読む") }));
            Assert.That(ToPairs(secondPlan), Is.EqualTo(ToPairs(firstPlan)));
        }

        /// <summary>先の頼みが失敗したら、後の頼みは AI に改めて頼む。</summary>
        [Test]
        public async Task GetOrCreateAsync_FirstOfTwoFails_SecondAsksAgain()
        {
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply(("09:00", "絵を描く"));
            var first = sandbox.AskAsync(At(13, 9));
            var second = sandbox.AskAsync(At(13, 9));
            await WaitUntilModelIsAskedAsync();
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));

            held.TrySetException(new LlmException(LlmFailureKind.Temporary, "つながりません。"));

            await AsyncAssert.ThrowsAsync<LlmException>(async () => await first);
            Assert.That(ToPairs(await second), Is.EqualTo(new[] { (At(13, 9), "絵を描く") }));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(2));
        }

        /// <summary>ほかのキャラクターの頼みは待たせない。</summary>
        [Test]
        public async Task GetOrCreateAsync_OtherPersona_DoesNotWait()
        {
            var held = sandbox.Model.Hold();
            sandbox.Model.Reply(("09:00", "絵を描く"));
            var first = sandbox.AskAsync(At(13, 9));
            await WaitUntilModelIsAskedAsync();

            var other = await sandbox.AskAsync(At(13, 9), PersonaSamples.Create(id: Guid.NewGuid())).Timeout(AnswerTimeout);
            Assert.That(ToPairs(other), Is.EqualTo(new[] { (At(13, 9), "絵を描く") }));

            held.TrySetResult(FakeLanguageModel.ToAnswer(("09:00", "本を読む")));
            Assert.That(ToPairs(await first), Is.EqualTo(new[] { (At(13, 9), "本を読む") }));
        }

        /// <summary>答えを待っている頼みを取り消すと、AI への頼みも取り消され、何も保存しない。次の頼みはできる。</summary>
        [Test]
        public async Task GetOrCreateAsync_CanceledWhileWaitingForAnswer_SavesNothing()
        {
            using var source = new CancellationTokenSource();
            sandbox.Model.Hold();
            var canceled = sandbox.AskAsync(At(13, 9), cancellationToken: source.Token).SuppressCancellationThrow();
            await WaitUntilModelIsAskedAsync();

            source.Cancel();

            Assert.That((await canceled).IsCanceled, Is.True);
            Assert.That(sandbox.Model.Calls[0].CancellationToken.IsCancellationRequested, Is.True);
            Assert.That(await sandbox.FindSavedAsync(), Is.Null);

            sandbox.Model.Reply(("09:00", "本を読む"));
            Assert.That(await sandbox.AskAsync(At(13, 9)).Timeout(AnswerTimeout), Is.Not.Null);
        }

        /// <summary>順番を待っている頼みだけを取り消すと、先の頼みには計画が返る。</summary>
        [Test]
        public async Task GetOrCreateAsync_CanceledWhileWaitingForTurn_LeavesFirstAlone()
        {
            using var source = new CancellationTokenSource();
            var held = sandbox.Model.Hold();
            sandbox.Model.Hold();
            var first = sandbox.AskAsync(At(13, 9));
            var second = sandbox.AskAsync(At(13, 9), cancellationToken: source.Token).SuppressCancellationThrow();
            await WaitUntilModelIsAskedAsync();

            source.Cancel();
            Assert.That((await second.Timeout(AnswerTimeout)).IsCanceled, Is.True);

            held.TrySetResult(FakeLanguageModel.ToAnswer(("09:00", "本を読む")));
            Assert.That(ToPairs(await first), Is.EqualTo(new[] { (At(13, 9), "本を読む") }));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
        }

        /// <summary>頼みが AI に届き、さらに、それまでに頼んだ読み込みがすべて終わるまで待つ。</summary>
        async UniTask WaitUntilModelIsAskedAsync()
        {
            await sandbox.Model.WaitForCallsAsync(1);
            await sandbox.FindSavedAsync();
        }
    }
}
