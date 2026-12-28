using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>
    /// まだ内省に数えていない観察の重要度の合計が 40 に届いたら内省し、内省の記憶を残したら数え直し、内省を 1 つずつ行うことを確かめる。
    /// </summary>
    public sealed class ReflectionTriggerTests
    {
        MemorySandbox sandbox;

        /// <summary>テストごとに、空のデータベースと、記憶を足す部品を用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>合計が 36 のときに、行動の観察を足し、重要度 4 と埋め込みが付くと、内省が始まり、問いの頼みが 1 回される。</summary>
        [Test]
        public async Task ObservationFilled_ReachesForty_Reflects()
        {
            await sandbox.SaveFilledObservationsAsync(6, 6);
            await sandbox.StartReflectorAsync();
            Assert.That(sandbox.Model.QuestionCalls, Is.Empty);

            sandbox.Model.ReplyImportance(4);
            sandbox.Keeper.AddObservation(MemorySource.Action, "散歩を始めた", At(16, 13));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
        }

        /// <summary>合計が 30 のときに、観察に重要度 5 と埋め込みが付いても、内省は始まらない。</summary>
        [Test]
        public async Task ObservationFilled_BelowForty_DoesNotReflect()
        {
            await sandbox.SaveFilledObservationsAsync(6, 5);
            await sandbox.StartReflectorAsync();

            sandbox.Model.ReplyImportance(5);
            sandbox.Keeper.AddObservation(MemorySource.Conversation, "利用者と星の話をした。", At(16, 13));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.QuestionCalls, Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(35));
        }

        /// <summary>合計が 38 のときに、内省の記憶に重要度 9 と埋め込みが付いても、内省は始まらない。</summary>
        [Test]
        public async Task ReflectionFilled_IsNotCounted()
        {
            await sandbox.SaveFilledObservationsAsync(2, 10);
            await sandbox.SaveFilledObservationsAsync(2, 9);
            await sandbox.Store.AddAsync(
                new MemoryRecord(sandbox.Persona.Id, MemoryKind.Reflection, MemorySource.Reflection, "考え", At(16, 13)),
                CancellationToken.None);
            await sandbox.StartReflectorAsync();

            sandbox.Model.ReplyImportance(9);
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            var reflection = (await sandbox.ReadMemoriesAsync()).Single(memory => memory.Kind == MemoryKind.Reflection);
            Assert.That(reflection.Importance, Is.EqualTo(9));
            Assert.That(sandbox.Model.QuestionCalls, Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(38));
        }

        /// <summary>合計が 38 のときに、行動の間の考えの記憶に重要度 9 と埋め込みが付いても、内省は始まらない。</summary>
        [Test]
        public async Task ThoughtFilled_IsNotCounted()
        {
            await sandbox.SaveFilledObservationsAsync(2, 10);
            await sandbox.SaveFilledObservationsAsync(2, 9);
            await sandbox.StartReflectorAsync();

            sandbox.Model.ReplyImportance(9);
            sandbox.Keeper.AddThought("環が氷だと知って、少し身近に感じた", At(16, 13));
            await sandbox.SettleAsync();

            var thought = (await sandbox.ReadMemoriesAsync()).Single(memory => memory.Kind == MemoryKind.Thought);
            Assert.That((thought.Importance, thought.Embedding != null), Is.EqualTo(((int?)9, true)));
            Assert.That(sandbox.Model.QuestionCalls, Is.Empty);
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(38));
        }

        /// <summary>
        /// 重要度の付いた観察の合計が 36 で、重要度のない観察が 1 件あるキャラクターでは、起動したときには内省せず、
        /// その観察に重要度 4 と埋め込みが付いたあとに、内省する。
        /// </summary>
        [Test]
        public async Task UnfilledObservation_IsCountedWhenFilled()
        {
            await sandbox.SaveFilledObservationsAsync(6, 6);
            await sandbox.SaveObservationAsync("まだ重要度のない観察", At(16, 12));

            await sandbox.StartReflectorAsync();
            Assert.That(sandbox.Model.QuestionCalls, Is.Empty);

            sandbox.Model.ReplyImportance(4);
            sandbox.Keeper.FillPending();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
        }

        /// <summary>合計が 42 のキャラクターで起動すると、起動のあとに内省する。</summary>
        [Test]
        public async Task Start_AlreadyOverForty_Reflects()
        {
            await sandbox.SaveFilledObservationsAsync(6, 7);

            await sandbox.StartReflectorAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That(sandbox.Model.InsightCalls.Count, Is.EqualTo(3));
        }

        /// <summary>合計が 40 で内省し、内省の記憶を残したあとに、観察に重要度 5 と埋め込みが付いても、次の内省は始まらず、合計は 5 である。</summary>
        [Test]
        public async Task AfterReflection_CountsFromNext()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");
            await sandbox.StartReflectorAsync();

            sandbox.Model.ReplyImportance(5);
            sandbox.Keeper.AddObservation(MemorySource.Action, "散歩を始めた", At(16, 13));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(5));
        }

        /// <summary>合計が 45 で内省し、内省の記憶を残したあとに、閉じて起動しても、内省は始まらない。</summary>
        [Test]
        public async Task AfterReflection_Restart_DoesNotReflect()
        {
            await sandbox.SaveFilledObservationsAsync(5, 9);
            sandbox.Model.ReplyQuestions("利用者は何が好きか。");
            await sandbox.StartReflectorAsync();

            await sandbox.ReopenAsync();
            await sandbox.StartReflectorAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(0));
        }

        /// <summary>
        /// 合計が 40 で内省している間に、観察に重要度 6 と埋め込みが付き、その内省で内省の記憶を残すと、問いの頼みは 1 回だけで、
        /// 内省を終えたあとの合計は 6 である。
        /// </summary>
        [Test]
        public async Task ObservationFilledWhileReflecting_CountsForNext()
        {
            await sandbox.SaveFilledObservationsAsync(4, 10);
            var gate = sandbox.Model.ReplyQuestionsLater("利用者は何が好きか。");
            sandbox.StartReflector();
            await MemorySandbox.UntilAsync(() => sandbox.Model.QuestionCalls.Count == 1);

            sandbox.Model.ReplyImportance(6);
            sandbox.Keeper.AddObservation(MemorySource.Action, "散歩を始めた", At(16, 13));
            await sandbox.Keeper.WaitUntilIdleAsync();
            gate.TrySetResult();
            await sandbox.SettleAsync();

            Assert.That(sandbox.Model.QuestionCalls.Count, Is.EqualTo(1));
            Assert.That((await sandbox.ReadMemoriesAsync()).Count(memory => memory.Kind == MemoryKind.Reflection), Is.EqualTo(1));
            Assert.That(await sandbox.ReadUnreflectedSumAsync(), Is.EqualTo(6));
        }

        /// <summary>2 度目に始めると、断る。</summary>
        [Test]
        public async Task Start_Twice_IsRefused()
        {
            await sandbox.StartReflectorAsync();

            Assert.Throws<InvalidOperationException>(() => sandbox.Reflector.Start());
        }
    }
}
