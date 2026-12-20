using System;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>内省の問いの頼みと、考えの頼みの中身と、答えの読み方を確かめる。</summary>
    public sealed class ReflectionPromptTests
    {
        const string ThoughtUsage =
            "「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて書かない。";

        const string ActionUsage = "「始めたこと」は、その時刻に始めたことで、終えたとは限らない。";

        static readonly Guid PersonaId = new Guid("7b3f52b4-d65d-0df9-43e3-1435f2d43f33");

        /// <summary>問いの頼みに、人物像と、渡した記憶の行が渡した順に入り、記憶をそのまま聞かない問いを 3 つ書くことと、2 つの種類の使い方が入る。</summary>
        [Test]
        public void QuestionRequest_HasPersonaMemoriesAndUsage()
        {
            var request = ReflectionQuestionPrompt.CreateRequest(PersonaSamples.Create(PersonaId), new[]
            {
                Memory(MemorySource.Action, "本を読み始めた", At(19, 9)),
                Memory(MemorySource.Conversation, "利用者と星の話をした。", At(19, 10)),
                Reflection("利用者は、星の話になると楽しそうだ", At(19, 15))
            });

            var material = request.Messages[0].Text;
            Assert.That(material, Does.StartWith("# 人物\n"));
            Assert.That(material, Does.Contain("名前: ミナ"));
            Assert.That(material, Does.EndWith(
                "# 記憶\n" +
                "- 12/19 09:00 始めたこと: 本を読み始めた\n" +
                "- 12/19 10:00 会話: 利用者と星の話をした。\n" +
                "- 12/19 15:00 考えたこと: 利用者は、星の話になると楽しそうだ"));
            Assert.That(request.Instructions, Does.Contain("問いを 3 つ"));
            Assert.That(request.Instructions, Does.Contain("そのまま聞く問いにしない"));
            Assert.That(request.Instructions, Does.Contain("いくつかの記憶を合わせて"));
            Assert.That(request.Instructions, Does.Contain("「利用者」"));
            Assert.That(request.Instructions, Does.Contain(ActionUsage));
            Assert.That(request.Instructions, Does.Contain(ThoughtUsage));
        }

        /// <summary>問いの答えの形は、文の配列 questions だけを持つオブジェクトである。</summary>
        [Test]
        public void QuestionAnswerFormat_IsQuestionsArray()
        {
            var format = ReflectionQuestionPrompt.AnswerFormat;

            Assert.That(format.Name, Is.EqualTo("reflection_questions"));
            Assert.That(format.Schema, Does.Contain("\"questions\""));
            Assert.That(format.Schema, Does.Contain("\"array\""));
            Assert.That(format.Schema, Does.Contain("\"additionalProperties\": false"));
        }

        /// <summary>4 つの問いの 2 つ目が空白だけなら、1 つ目、3 つ目、4 つ目を、前後の空白を除いて使う。</summary>
        [Test]
        public void ReadQuestions_BlankAmongFour_UsesTheOtherThree()
        {
            var questions = ReflectionQuestionPrompt.ReadQuestions(Answer("{\"questions\": [\" 問い 1 \", \"  \", \"問い 3\", \"問い 4\"]}"));

            Assert.That(questions, Is.EqualTo(new[] { "問い 1", "問い 3", "問い 4" }));
        }

        /// <summary>使える問いが 3 つより多ければ、前から 3 つを使う。文でない問いと、保存できない文字を含む問いは除く。</summary>
        [Test]
        public void ReadQuestions_MoreThanThree_TakesFirstThreeUsable()
        {
            var questions = ReflectionQuestionPrompt.ReadQuestions(
                Answer("{\"questions\": [5, \"問い 1\", \"壊れた\\u0000問い\", \"問い 2\", null, \"問い 3\", \"問い 4\"]}"));

            Assert.That(questions, Is.EqualTo(new[] { "問い 1", "問い 2", "問い 3" }));
        }

        /// <summary>使える問いが 1 つもない答えと、求めた形に合わない答えは、使えない答えとして読む。</summary>
        /// <param name="json">AI の答え。</param>
        [TestCase("{\"questions\": [\"\", \"  \", \"\\n\"]}")]
        [TestCase("{\"questions\": []}")]
        [TestCase("{\"questions\": \"問い\"}")]
        [TestCase("{}")]
        [TestCase("[\"問い\"]")]
        [TestCase("問いを 3 つ考えた")]
        public void ReadQuestions_Unusable_FailsAsUnusableAnswer(string json)
        {
            var error = Assert.Throws<LlmException>(() => ReflectionQuestionPrompt.ReadQuestions(Answer(json)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }

        /// <summary>考えの頼みに、人物像と、問いと、1 から番号を付けた記憶の行が入り、言い直さずに気づきを書くことと、根拠の番号を書くことと、使い方が入る。</summary>
        [Test]
        public void InsightRequest_HasPersonaQuestionAndNumberedMemories()
        {
            var request = ReflectionInsightPrompt.CreateRequest(
                PersonaSamples.Create(PersonaId), "利用者は何が好きか。", new[]
                {
                    Memory(MemorySource.Conversation, "利用者と星の話をした。", At(19, 10)),
                    Reflection("利用者は、星の話になると楽しそうだ", At(19, 15))
                });

            var material = request.Messages[0].Text;
            Assert.That(material, Does.StartWith("# 人物\n"));
            Assert.That(material, Does.Contain("名前: ミナ"));
            Assert.That(material, Does.EndWith(
                "# 問い\n利用者は何が好きか。\n\n" +
                "# 記憶\n" +
                "1. 12/19 10:00 会話: 利用者と星の話をした。\n" +
                "2. 12/19 15:00 考えたこと: 利用者は、星の話になると楽しそうだ"));
            Assert.That(request.Instructions, Does.Contain("1〜2 文"));
            Assert.That(request.Instructions, Does.Contain("言い直さない"));
            Assert.That(request.Instructions, Does.Contain("気づき"));
            Assert.That(request.Instructions, Does.Contain("番号"));
            Assert.That(request.Instructions, Does.Contain(ActionUsage));
            Assert.That(request.Instructions, Does.Contain(ThoughtUsage));
        }

        /// <summary>考えの答えの形は、文の insight と、整数の配列 evidence だけを持つオブジェクトである。</summary>
        [Test]
        public void InsightAnswerFormat_IsInsightAndEvidence()
        {
            var format = ReflectionInsightPrompt.AnswerFormat;

            Assert.That(format.Name, Is.EqualTo("reflection_insight"));
            Assert.That(format.Schema, Does.Contain("\"insight\""));
            Assert.That(format.Schema, Does.Contain("\"evidence\""));
            Assert.That(format.Schema, Does.Contain("\"integer\""));
            Assert.That(format.Schema, Does.Contain("\"additionalProperties\": false"));
        }

        /// <summary>考えの文は前後の空白を除き、根拠の番号は、答えた順に、重なりを除いて読む。</summary>
        [Test]
        public void ReadInsight_TextAndNumbers_AreRead()
        {
            var insight = ReflectionInsightPrompt.ReadInsight(
                Answer("{\"insight\": \" 利用者は、星の話になると楽しそうだ。 \", \"evidence\": [5, 2, 5]}"), 10);

            Assert.That(insight.Text, Is.EqualTo("利用者は、星の話になると楽しそうだ。"));
            Assert.That(insight.Evidence, Is.EqualTo(new[] { 5, 2 }));
        }

        /// <summary>10 件の記憶を渡した頼みの答えでは、1〜10 の整数の番号だけを読む。</summary>
        [Test]
        public void ReadInsight_NumbersOutOfRangeOrNotInteger_AreDropped()
        {
            var insight = ReflectionInsightPrompt.ReadInsight(
                Answer("{\"insight\": \"考え\", \"evidence\": [3, 12, 0, -1, 1.5, \"4\", null, 10]}"), 10);

            Assert.That(insight.Evidence, Is.EqualTo(new[] { 3, 10 }));
        }

        /// <summary>根拠の番号がない答えと、渡していない番号だけの答えは、根拠が空の考えとして読む。</summary>
        /// <param name="evidence">答えの根拠の番号の配列。</param>
        [TestCase("[]")]
        [TestCase("[11, 12]")]
        public void ReadInsight_NoUsableNumber_HasNoEvidence(string evidence)
        {
            var insight = ReflectionInsightPrompt.ReadInsight(Answer($"{{\"insight\": \"考え\", \"evidence\": {evidence}}}"), 10);

            Assert.That(insight.Text, Is.EqualTo("考え"));
            Assert.That(insight.Evidence, Is.Empty);
        }

        /// <summary>考えの文が、空、空白だけ、保存できない文字を含むときと、求めた形に合わない答えは、使えない答えとして読む。</summary>
        /// <param name="json">AI の答え。</param>
        [TestCase("{\"insight\": \"\", \"evidence\": [1]}")]
        [TestCase("{\"insight\": \"  \", \"evidence\": [1]}")]
        [TestCase("{\"insight\": \"壊れた\\u0000考え\", \"evidence\": [1]}")]
        [TestCase("{\"insight\": 5, \"evidence\": [1]}")]
        [TestCase("{\"evidence\": [1]}")]
        [TestCase("{\"insight\": \"考え\"}")]
        [TestCase("{\"insight\": \"考え\", \"evidence\": 1}")]
        [TestCase("考えた")]
        public void ReadInsight_Unusable_FailsAsUnusableAnswer(string json)
        {
            var error = Assert.Throws<LlmException>(() => ReflectionInsightPrompt.ReadInsight(Answer(json), 10));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }

        static LanguageModelAnswer Answer(string json)
        {
            return new LanguageModelAnswer(json, null);
        }

        static MemoryRecord Memory(MemorySource source, string text, DateTime created)
        {
            return new MemoryRecord(PersonaId, MemoryKind.Observation, source, text, created);
        }

        static MemoryRecord Reflection(string text, DateTime created)
        {
            return new MemoryRecord(PersonaId, MemoryKind.Reflection, MemorySource.Reflection, text, created);
        }
    }
}
