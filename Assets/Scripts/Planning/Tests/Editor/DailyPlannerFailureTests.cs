using System;
using System.IO;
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
    /// <summary>計画を作れないときと、頼み方が間違っているときに、そうと分かることを確かめる。</summary>
    public sealed class DailyPlannerFailureTests
    {
        static readonly string[] Abilities = { "本を読む" };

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

        /// <summary>AI の失敗はそのまま返し、頼み直さず、何も保存しない。</summary>
        [Test]
        public async Task GetOrCreateAsync_ModelFails_PassesFailureThrough()
        {
            var failure = new LlmException(LlmFailureKind.Temporary, "つながりません。");
            sandbox.Model.Fail(failure);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 9)));

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
            Assert.That(await sandbox.FindSavedAsync(), Is.Null);
        }

        /// <summary>失敗したあとに同じ日にもう一度頼むと、AI に改めて頼む。</summary>
        [Test]
        public async Task GetOrCreateAsync_AfterFailure_AsksModelAgain()
        {
            sandbox.Model.Fail(new LlmException(LlmFailureKind.Temporary, "つながりません。"));
            sandbox.Model.Reply(("09:00", "本を読む"));
            await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 9)));

            var plan = await sandbox.AskAsync(At(13, 9));

            Assert.That(ToPairs(plan), Is.EqualTo(new[] { (At(13, 9), "本を読む") }));
        }

        /// <summary>使えない答えだったことの知らせに、AI に渡した文と AI の答えを入れない。</summary>
        [Test]
        public async Task GetOrCreateAsync_UnusableAnswer_DoesNotExposeText()
        {
            sandbox.Model.ReplyText("AIの答え");

            var error = await AsyncAssert.ThrowsAsync<LlmException>(
                async () => await sandbox.AskAsync(At(13, 9), abilities: new[] { "鼻歌を歌う" }));

            foreach (var text in new[] { "AIの答え", "鼻歌を歌う", sandbox.Persona.Name, sandbox.Persona.CurrentGoal })
            {
                Assert.That(error.ToString(), Does.Not.Contain(text));
            }
        }

        /// <summary>答えが届いても保存できなければ、計画を返さずに、保存できなかったと知らせる。</summary>
        [Test]
        public async Task GetOrCreateAsync_CannotSave_Fails()
        {
            await sandbox.ExecuteAsync(
                "CREATE TRIGGER refuse BEFORE INSERT ON plan_entries BEGIN SELECT RAISE(ABORT, 'refused'); END");
            sandbox.Model.Reply(("09:00", "本を読む"));

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.AskAsync(At(13, 9)));

            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));
        }

        /// <summary>今日の計画が読めなければ、新しく作って上書きせず、読めなかったと知らせる。</summary>
        [Test]
        public async Task GetOrCreateAsync_SavedPlanUnreadable_FailsWithoutOverwriting()
        {
            sandbox.Model.Reply(("09:00", "本を読む"));
            var plan = await sandbox.AskAsync(At(13, 9));
            await sandbox.ExecuteAsync("UPDATE plan_entries SET start = '昼ごろ'");

            await AsyncAssert.ThrowsAsync<IOException>(async () => await sandbox.AskAsync(At(13, 10)));
            Assert.That(sandbox.Model.Calls, Has.Count.EqualTo(1));

            await sandbox.ExecuteAsync("UPDATE plan_entries SET start = '2026-12-13T09:00' WHERE start = '昼ごろ'");
            Assert.That(ToPairs(await sandbox.FindSavedAsync()), Is.EqualTo(ToPairs(plan)));
        }

        /// <summary>ペルソナのない頼みは断る。</summary>
        [Test]
        public async Task GetOrCreateAsync_NoPersona_IsRejected()
        {
            await AssertRejectedAsync(
                "persona", () => sandbox.Planner.GetOrCreateAsync(null, Abilities, At(13, 9), CancellationToken.None));
        }

        /// <summary>できることが 1 つもない頼みと、空の項目が混じった頼みは断る。</summary>
        [Test]
        public async Task GetOrCreateAsync_NoAbility_IsRejected()
        {
            foreach (var abilities in new[] { null, new string[0], new[] { "本を読む", "　" }, new string[] { null } })
            {
                await AssertRejectedAsync("abilities", () => sandbox.Planner.GetOrCreateAsync(
                    sandbox.Persona, abilities, At(13, 9), CancellationToken.None));
            }
        }

        /// <summary>協定世界時だと示された時刻の頼みは断る。</summary>
        [Test]
        public async Task GetOrCreateAsync_UtcTime_IsRejected()
        {
            await AssertRejectedAsync("now", () => sandbox.AskAsync(DateTime.SpecifyKind(At(13, 9), DateTimeKind.Utc)));
        }

        /// <summary>メインスレッドの外からの頼みは断る。</summary>
        [Test]
        public async Task GetOrCreateAsync_OutsideMainThread_IsRefused()
        {
            sandbox.Model.Reply(("09:00", "本を読む"));

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.AskAsync(At(13, 9))));

            await AssertNothingHappenedAsync();
        }

        async UniTask AssertRejectedAsync(string expectedParamName, Func<UniTask<DailyPlan>> ask)
        {
            sandbox.Model.Reply(("09:00", "本を読む"));

            var error = await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await ask());

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
            await AssertNothingHappenedAsync();
        }

        async UniTask AssertNothingHappenedAsync()
        {
            Assert.That(sandbox.Model.Calls, Is.Empty);
            Assert.That(await sandbox.FindSavedAsync(), Is.Null);
        }
    }
}
