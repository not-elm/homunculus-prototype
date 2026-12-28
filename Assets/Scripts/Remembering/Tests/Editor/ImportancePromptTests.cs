using System;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>重要度の頼みの中身と、答えの読み方を確かめる。</summary>
    public sealed class ImportancePromptTests
    {
        static readonly Guid PersonaId = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");

        /// <summary>頼みに、人物像の項目と、記憶の文が入る。</summary>
        [Test]
        public void CreateRequest_ContainsPersonaAndMemoryText()
        {
            var persona = PersonaSamples.Create(PersonaId, currentGoal: "星座を 10 個覚える");

            var material = FakeMemoryModel.MaterialOf(ImportancePrompt.CreateRequest(persona, Memory(MemorySource.Action, "星座の本を開く🌟")));

            Assert.That(material, Does.Contain("名前: ミナ"));
            Assert.That(material, Does.Contain("現在の目標: 星座を 10 個覚える"));
            Assert.That(material, Does.Contain("星座の本を開く🌟"));
        }

        /// <summary>行動の観察の頼みには、出来事の基準の例が入り、会話の基準の例は入らない。</summary>
        [Test]
        public void CreateRequest_ActionObservation_UsesEventExamples()
        {
            var material = FakeMemoryModel.MaterialOf(
                ImportancePrompt.CreateRequest(PersonaSamples.Create(PersonaId), Memory(MemorySource.Action, "本を読む")));

            Assert.That(material, Does.Contain("歯をみがく"));
            Assert.That(material, Does.Contain("合格"));
            Assert.That(material, Does.Not.Contain("朝のあいさつ"));
            Assert.That(material, Does.Not.Contain("けんか"));
        }

        /// <summary>会話の観察の頼みには、会話の基準の例が入り、出来事の基準の例は入らない。</summary>
        [Test]
        public void CreateRequest_ConversationObservation_UsesConversationExamples()
        {
            var material = FakeMemoryModel.MaterialOf(
                ImportancePrompt.CreateRequest(PersonaSamples.Create(PersonaId), Memory(MemorySource.Conversation, "星の話をした。")));

            Assert.That(material, Does.Contain("朝のあいさつ"));
            Assert.That(material, Does.Contain("けんか"));
            Assert.That(material, Does.Not.Contain("歯をみがく"));
            Assert.That(material, Does.Contain("星の話をした。"));
        }

        /// <summary>内省の記憶の頼みには、人物像と内省の文と、内省の基準の例が入り、出来事と会話の基準の例は入らない。</summary>
        [Test]
        public void CreateRequest_Reflection_UsesReflectionExamples()
        {
            var reflection = new MemoryRecord(
                PersonaId, MemoryKind.Reflection, MemorySource.Reflection, "利用者は、星の話になると楽しそうだ。", At(16, 14));

            var material = FakeMemoryModel.MaterialOf(ImportancePrompt.CreateRequest(PersonaSamples.Create(PersonaId), reflection));

            Assert.That(material, Does.Contain("名前: ミナ"));
            Assert.That(material, Does.Contain("利用者は、星の話になると楽しそうだ。"));
            Assert.That(material, Does.Contain("朝の散歩は気持ちがいい"));
            Assert.That(material, Does.Contain("自分がいちばん大事にしているのは、利用者と過ごす時間だ"));
            Assert.That(material, Does.Not.Contain("歯をみがく"));
            Assert.That(material, Does.Not.Contain("朝のあいさつ"));
        }

        /// <summary>行動の間の考えの頼みには、考えの文と、内省と同じ基準の例が入り、出来事の基準の例は入らない。</summary>
        [Test]
        public void CreateRequest_Thought_UsesReflectionExamples()
        {
            var thought = new MemoryRecord(
                PersonaId, MemoryKind.Thought, MemorySource.Action, "環が氷だと知って、少し身近に感じた", At(29, 14));

            var material = FakeMemoryModel.MaterialOf(ImportancePrompt.CreateRequest(PersonaSamples.Create(PersonaId), thought));

            Assert.That(material, Does.Contain("環が氷だと知って、少し身近に感じた"));
            Assert.That(material, Does.Contain("朝の散歩は気持ちがいい"));
            Assert.That(material, Does.Not.Contain("歯をみがく"));
        }

        /// <summary>答えの形は、重要度の整数だけを持つオブジェクトである。</summary>
        [Test]
        public void AnswerFormat_RequiresIntegerImportance()
        {
            var format = ImportancePrompt.AnswerFormat;

            Assert.That(format.Name, Is.EqualTo("memory_importance"));
            Assert.That(format.Schema, Does.Contain("\"importance\""));
            Assert.That(format.Schema, Does.Contain("\"integer\""));
            Assert.That(format.Schema, Does.Contain("\"additionalProperties\": false"));
        }

        /// <summary>1〜10 の整数の答えは、その重要度として読む。</summary>
        /// <param name="json">答えの全文。</param>
        /// <param name="expected">読めるはずの重要度。</param>
        [TestCase("{\"importance\": 1}", 1)]
        [TestCase("{\"importance\": 3}", 3)]
        [TestCase("{\"importance\": 10}", 10)]
        public void Read_IntegerInRange_ReturnsIt(string json, int expected)
        {
            Assert.That(ImportanceAnswer.Read(new LanguageModelAnswer(json, null)), Is.EqualTo(expected));
        }

        /// <summary>範囲の外、整数でない、項目がない、JSON でない答えは、使えない答えとして読む。</summary>
        /// <param name="json">答えの全文。</param>
        [TestCase("{\"importance\": 0}")]
        [TestCase("{\"importance\": 11}")]
        [TestCase("{\"importance\": -3}")]
        [TestCase("{\"importance\": 3.5}")]
        [TestCase("{\"importance\": 3.0}")]
        [TestCase("{\"importance\": \"3\"}")]
        [TestCase("{\"importance\": null}")]
        [TestCase("{\"importance\": 99999999999999999999999}")]
        [TestCase("{\"score\": 3}")]
        [TestCase("[3]")]
        [TestCase("重要度は 3 です")]
        [TestCase("")]
        [TestCase(null)]
        public void Read_Unusable_FailsAsUnusableAnswer(string json)
        {
            var error = Assert.Throws<LlmException>(() => ImportanceAnswer.Read(new LanguageModelAnswer(json, null)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }

        static MemoryRecord Memory(MemorySource source, string text)
        {
            return new MemoryRecord(PersonaId, MemoryKind.Observation, source, text, At(16, 9));
        }
    }
}
