using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;
using Object = UnityEngine.Object;

namespace Hmcs.Planning.Tests.Editor
{
    /// <summary>分けられなかったときの知らせ方、取り消し、断る頼みを確かめる。</summary>
    public sealed class PlanDecomposerFailureTests
    {
        DecompositionSandbox sandbox;

        /// <summary>テストごとに、計画と行動を用意する。</summary>
        [SetUp]
        public void SetUp()
        {
            sandbox = new DecompositionSandbox();
        }

        /// <summary>作った行動を片付ける。</summary>
        [TearDown]
        public void TearDown()
        {
            sandbox.Dispose();
        }

        /// <summary>AI への頼みの失敗は、種類を変えずにそのまま知らせ、頼み直さない。</summary>
        [Test]
        public async Task DecomposeAsync_ModelFails_PassesSameFailure()
        {
            var failure = new LlmException(LlmFailureKind.Temporary, "つながりません。");
            sandbox.Model.Fail(failure);

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 10)));

            Assert.That(error, Is.SameAs(failure));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(1));
        }

        /// <summary>失敗したあとに、もう一度頼むと、AI に改めて頼む。</summary>
        [Test]
        public async Task DecomposeAsync_AfterFailure_AsksAgain()
        {
            sandbox.Model.Fail(new LlmException(LlmFailureKind.NeedsUserAction, "鍵が違います。"));
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"));
            await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 10)));

            var schedule = await sandbox.AskAsync(At(13, 10));

            Assert.That(schedule.Steps[0].Action.Id, Is.EqualTo("read"));
            Assert.That(sandbox.Model.Calls.Count, Is.EqualTo(2));
        }

        /// <summary>使えない答えだったことの知らせに、AI に渡した文と AI の答えを入れない。</summary>
        [Test]
        public async Task DecomposeAsync_UnusableAnswer_DoesNotExposeText()
        {
            sandbox.Model.ReplyText("AIの答え");

            var error = await AsyncAssert.ThrowsAsync<LlmException>(async () => await sandbox.AskAsync(At(13, 10)));

            var secrets = new[]
            {
                "AIの答え", sandbox.Persona.Name, sandbox.Persona.CurrentGoal, "本を読む", "昼食を作る", "椅子に座って", "stretch"
            };
            foreach (var text in secrets) Assert.That(error.ToString(), Does.Not.Contain(text));
        }

        /// <summary>AI の答えを待つ間に取り消すと、取り消しとして終わり、AI への頼みも取り消される。</summary>
        [Test]
        public async Task DecomposeAsync_CanceledWhileWaiting_EndsAsCanceled()
        {
            using var canceling = new CancellationTokenSource();
            sandbox.Model.Hold();
            var asking = sandbox.AskAsync(At(13, 10), cancellationToken: canceling.Token);
            await sandbox.Model.WaitForCallsAsync(1);

            canceling.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(async () => await asking);
            Assert.That(sandbox.Model.Calls[0].CancellationToken.IsCancellationRequested, Is.True);
        }

        /// <summary>頼む前から取り消されていれば、AI を呼ばずに、取り消しとして終わる。</summary>
        [Test]
        public async Task DecomposeAsync_AlreadyCanceled_EndsWithoutCallingModel()
        {
            using var canceling = new CancellationTokenSource();
            canceling.Cancel();

            await AsyncAssert.ThrowsAsync<OperationCanceledException>(
                async () => await sandbox.AskAsync(At(13, 10), cancellationToken: canceling.Token));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        /// <summary>行動が 1 つもない頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_NoAction_IsRejected()
        {
            await AssertRejectedAsync("actions", () => sandbox.AskAsync(At(13, 10), actions: new ActionDefinition[0]));
            await AssertRejectedAsync("actions", () => sandbox.Decomposer.DecomposeAsync(
                sandbox.Persona, sandbox.Plan, null, At(13, 10), CancellationToken.None));
        }

        /// <summary>欠けた行動や、破棄した行動が混じった頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_MissingAction_IsRejected()
        {
            var destroyed = sandbox.CreateAction("wave", "手を振る。");
            Object.DestroyImmediate(destroyed);

            await AssertRejectedAsync("actions", () => sandbox.AskAsync(At(13, 10), actions: With(null)));
            await AssertRejectedAsync("actions", () => sandbox.AskAsync(At(13, 10), actions: With(destroyed)));
        }

        /// <summary>同じ識別子の行動が 2 つある頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_DuplicateActionId_IsRejected()
        {
            var duplicate = sandbox.CreateAction("read", "寝転んで、本を読む。");

            await AssertRejectedAsync("actions", () => sandbox.AskAsync(At(13, 10), actions: With(duplicate)));
        }

        /// <summary>ペルソナや計画のない頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_NoPersonaOrPlan_IsRejected()
        {
            await AssertRejectedAsync("persona", () => sandbox.Decomposer.DecomposeAsync(
                null, sandbox.Plan, sandbox.Actions, At(13, 10), CancellationToken.None));
            await AssertRejectedAsync("plan", () => sandbox.Decomposer.DecomposeAsync(
                sandbox.Persona, null, sandbox.Actions, At(13, 10), CancellationToken.None));
        }

        /// <summary>ほかのキャラクターの計画を渡した頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_PlanOfAnotherPersona_IsRejected()
        {
            await AssertRejectedAsync("plan", () => sandbox.AskAsync(At(13, 10), persona: PersonaSamples.Create()));
        }

        /// <summary>今の時刻が、計画の最初の予定より前か、計画の終わり以後の頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_TimeOutsidePlan_IsRejected()
        {
            foreach (var now in new[] { At(13, 8, 59), At(13, 8, 59).AddSeconds(59), At(12, 10), At(14, 4), At(14, 10) })
            {
                await AssertRejectedAsync("now", () => sandbox.AskAsync(now));
            }
        }

        /// <summary>協定世界時だと示された時刻の頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_UtcTime_IsRejected()
        {
            await AssertRejectedAsync("now", () => sandbox.AskAsync(DateTime.SpecifyKind(At(13, 10), DateTimeKind.Utc)));
        }

        /// <summary>メインスレッドの外からの頼みは断る。</summary>
        [Test]
        public async Task DecomposeAsync_OutsideMainThread_IsRefused()
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"));

            await UniTask.RunOnThreadPool(() => AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await sandbox.AskAsync(At(13, 10))));

            Assert.That(sandbox.Model.Calls, Is.Empty);
        }

        IReadOnlyList<ActionDefinition> With(ActionDefinition extra)
        {
            return new List<ActionDefinition>(sandbox.Actions) { extra };
        }

        async UniTask AssertRejectedAsync(string expectedParamName, Func<UniTask<ActionSchedule>> ask)
        {
            sandbox.Model.ReplySteps(("10:00", "read", "第 1 章を読む。"));

            var error = await AsyncAssert.ThrowsAsync<ArgumentException>(async () => await ask());

            Assert.That(error.ParamName, Is.EqualTo(expectedParamName));
            Assert.That(sandbox.Model.Calls, Is.Empty);
        }
    }
}
