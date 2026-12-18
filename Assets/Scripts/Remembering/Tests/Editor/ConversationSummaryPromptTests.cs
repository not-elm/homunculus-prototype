using System;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>会話のまとめの頼みの中身と、答えの読み方を確かめる。</summary>
    public sealed class ConversationSummaryPromptTests
    {
        static readonly Guid PersonaId = new Guid("6a2f41a3-c54c-fce8-32d2-0324e1c32e22");

        /// <summary>3 つの発言からなる会話をまとめる頼みに、人物像と、3 つの発言の時刻、話し手、文が入る。利用者の話し手は「利用者」である。</summary>
        [Test]
        public void CreateRequest_ContainsPersonaAndEveryUtterance()
        {
            var persona = PersonaSamples.Create(PersonaId);
            var utterances = new[]
            {
                User(PersonaId, "星が好きなんだ", AtSecond(16, 14, 0, 5)),
                Character(PersonaId, "どの星が好き？", AtSecond(16, 14, 1, 0)),
                User(PersonaId, "明日はオリオン座を見る🌟", AtSecond(16, 14, 5, 30))
            };

            var request = ConversationSummaryPrompt.CreateRequest(persona, utterances);
            var material = FakeMemoryModel.MaterialOf(request);

            Assert.That(material, Does.Contain("名前: ミナ"));
            Assert.That(material, Does.Contain("14:00 利用者: 星が好きなんだ\n14:01 ミナ: どの星が好き？\n14:05 利用者: 明日はオリオン座を見る🌟"));
            Assert.That(request.Instructions, Does.Contain("2〜3 文"));
            Assert.That(request.Instructions, Does.Contain("「利用者」"));
        }

        /// <summary>答えの形は、まとめの文だけを持つオブジェクトである。</summary>
        [Test]
        public void AnswerFormat_RequiresSummaryText()
        {
            var format = ConversationSummaryPrompt.AnswerFormat;

            Assert.That(format.Name, Is.EqualTo("conversation_summary"));
            Assert.That(format.Schema, Does.Contain("\"summary\""));
            Assert.That(format.Schema, Does.Contain("\"string\""));
            Assert.That(format.Schema, Does.Contain("\"additionalProperties\": false"));
        }

        /// <summary>まとめの文は、前後の空白を除いて読む。</summary>
        [Test]
        public void Read_Summary_ReturnsTrimmedText()
        {
            var answer = new LanguageModelAnswer("{\"summary\": \" 利用者と星の話をした。\\n明日はオリオン座を見るらしい。 \"}", null);

            Assert.That(ConversationSummaryAnswer.Read(answer), Is.EqualTo("利用者と星の話をした。\n明日はオリオン座を見るらしい。"));
        }

        /// <summary>空、空白だけ、保存できない文字を含む、文でない、項目がない、JSON でない答えは、使えない答えとして読む。</summary>
        /// <param name="json">答えの全文。</param>
        [TestCase("{\"summary\": \"\"}")]
        [TestCase("{\"summary\": \"   \"}")]
        [TestCase("{\"summary\": \"\\u3000\\n\"}")]
        [TestCase("{\"summary\": \"星の\\u0000話\"}")]
        [TestCase("{\"summary\": 3}")]
        [TestCase("{\"summary\": null}")]
        [TestCase("{\"text\": \"星の話\"}")]
        [TestCase("[\"星の話\"]")]
        [TestCase("星の話をした")]
        [TestCase(null)]
        public void Read_Unusable_FailsAsUnusableAnswer(string json)
        {
            var error = Assert.Throws<LlmException>(() => ConversationSummaryAnswer.Read(new LanguageModelAnswer(json, null)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }
    }
}
