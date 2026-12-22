using System;
using System.Linq;
using System.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>記憶を足す部品のペルソナを差し替えると、そのあとの頼みの人物像に、新しい目標が入ることを確かめる。</summary>
    public sealed class MemoryKeeperPersonaTests
    {
        const string NewGoal = "月の満ち欠けを調べる";

        MemorySandbox sandbox;
        Persona revised;

        /// <summary>テストごとに、空のデータベースと、目標だけを書き換えたペルソナを用意する。</summary>
        [SetUp]
        public async Task SetUp()
        {
            sandbox = await MemorySandbox.CreateAsync();
            revised = PersonaSamples.Create(sandbox.Persona.Id, currentGoal: NewGoal);
        }

        /// <summary>片付ける。</summary>
        [TearDown]
        public async Task TearDown()
        {
            await sandbox.DisposeAsync();
        }

        /// <summary>差し替えたあとに足した記憶の、重要度の頼みに、新しい目標が入る。</summary>
        [Test]
        public async Task UsePersona_ThenObservation_AsksImportanceWithNewGoal()
        {
            sandbox.Keeper.UsePersona(revised);

            sandbox.Keeper.AddObservation(MemorySource.Action, "星座の本を開く", At(16, 9));
            await sandbox.SettleAsync();

            Assert.That(sandbox.Keeper.Persona, Is.SameAs(revised));
            AssertHasNewGoal(sandbox.Model.ImportanceCalls.Single());
        }

        /// <summary>差し替えたあとの内省の、問いの頼みと考えの頼みに、新しい目標が入る。</summary>
        [Test]
        public async Task UsePersona_ThenReflect_AsksWithNewGoal()
        {
            await sandbox.SaveFilledObservationsAsync(20, 2);
            sandbox.Keeper.UsePersona(revised);

            await sandbox.StartReflectorAsync();

            Assert.That(sandbox.Reflector.Persona, Is.SameAs(revised));
            AssertHasNewGoal(sandbox.Model.QuestionCalls.Single());
            Assert.That(sandbox.Model.InsightCalls.Count, Is.EqualTo(3));
            foreach (var call in sandbox.Model.InsightCalls) AssertHasNewGoal(call);
        }

        /// <summary>差し替えたあとの、関係のまとめの頼みに、新しい目標が入る。</summary>
        [Test]
        public async Task UsePersona_ThenRelationship_AsksWithNewGoal()
        {
            await sandbox.SaveFilledAsync(MemorySource.Conversation, "利用者と朝のあいさつをした。", At(16, 10));
            sandbox.Keeper.UsePersona(revised);

            await sandbox.StartRelationshipAsync();

            AssertHasNewGoal(sandbox.Model.RelationshipCalls.Single());
        }

        /// <summary>差し替えたあとに終わった会話の、まとめの頼みに、新しい目標が入る。</summary>
        [Test]
        public async Task UsePersona_ThenConversationEnds_AsksSummaryWithNewGoal()
        {
            sandbox.Model.ReplySummary("利用者と星の話をした。");
            await sandbox.StartMemorizerAsync();
            sandbox.Keeper.UsePersona(revised);

            var reply = await sandbox.TalkAsync(("星を見たい", At(16, 14)), ("いいね。", At(16, 14, 1)));
            await sandbox.JudgeAsync(reply, false, true);

            AssertHasNewGoal(sandbox.Model.SummaryCalls.Single());
        }

        /// <summary>ID の違うペルソナと、ないペルソナは、引数の誤りとして断り、ペルソナは変わらない。</summary>
        [Test]
        public void UsePersona_OtherOrNull_IsRefused()
        {
            var other = PersonaSamples.Create(currentGoal: NewGoal);

            Assert.Throws<ArgumentException>(() => sandbox.Keeper.UsePersona(other));
            Assert.Throws<ArgumentNullException>(() => sandbox.Keeper.UsePersona(null));

            Assert.That(sandbox.Keeper.Persona, Is.SameAs(sandbox.Persona));
        }

        static void AssertHasNewGoal(LanguageModelRequest request)
        {
            var material = FakeMemoryModel.MaterialOf(request);
            Assert.That(material, Does.Contain($"現在の目標: {NewGoal}"));
            Assert.That(material, Does.Not.Contain("現在の目標: 星座を覚える"));
        }
    }
}
