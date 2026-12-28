using Hmcs.Llm;
using NUnit.Framework;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>反応の判断の答えの読み方と、使えない答えを断ることを確かめる。</summary>
    public sealed class ReactionAnswerTests
    {
        const ReactionQuestions Both = ReactionQuestions.Speech | ReactionQuestions.Replan;

        /// <summary>話しかけて、計画も変えるという答えなら、文と理由を、前後の空白を除いて返す。</summary>
        [Test]
        public void Read_SpeaksAndReplans_ReturnsBoth()
        {
            var reaction = Read(
                "{\"speak\": true, \"speech\": \" 半分まで読めたよ。 \", \"replan\": true, \"reason\": \" 15:00 から本を読む \"}", Both);

            Assert.That((reaction.Speech, reaction.ReplanReason), Is.EqualTo(("半分まで読めたよ。", "15:00 から本を読む")));
        }

        /// <summary>何もしないという答えなら、文や理由が書かれていても、どちらも null にする。</summary>
        /// <param name="json">答えの全文。</param>
        [TestCase("{\"speak\": false, \"speech\": \"\", \"replan\": false, \"reason\": \"\"}")]
        [TestCase("{\"speak\": false, \"speech\": \"やあ\", \"replan\": false, \"reason\": \"なんとなく\"}")]
        [TestCase("{\"speak\": false, \"replan\": false}")]
        public void Read_DoesNothing_ReturnsNulls(string json)
        {
            var reaction = Read(json, Both);

            Assert.That((reaction.Speech, reaction.ReplanReason), Is.EqualTo(((string)null, (string)null)));
        }

        /// <summary>聞いていないことが書かれていても、読まない。書かれていなくても、断らない。</summary>
        [Test]
        public void Read_IgnoresWhatWasNotAsked()
        {
            const string All = "{\"speak\": true, \"speech\": \"やあ\", \"replan\": true, \"reason\": \"15:00 から本を読む\"}";

            Assert.That(Read(All, ReactionQuestions.Replan).Speech, Is.Null);
            Assert.That(Read(All, ReactionQuestions.Replan).ReplanReason, Is.EqualTo("15:00 から本を読む"));
            Assert.That(Read(All, ReactionQuestions.Speech).ReplanReason, Is.Null);
            Assert.That(Read("{\"speak\": true, \"speech\": \"やあ\"}", ReactionQuestions.Speech).Speech, Is.EqualTo("やあ"));
        }

        /// <summary>形に合わない答え、文のない話しかけ、理由のない作り直しは、もう片方が正しくても、すべて断る。例外の文に、答えを入れない。</summary>
        /// <param name="json">答えの全文。</param>
        [TestCase(null)]
        [TestCase("")]
        [TestCase("やあ")]
        [TestCase("[]")]
        [TestCase("{\"replan\": false, \"reason\": \"\"}")]
        [TestCase("{\"speak\": false, \"speech\": \"\"}")]
        [TestCase("{\"speak\": \"true\", \"speech\": \"やあ\", \"replan\": false}")]
        [TestCase("{\"speak\": true, \"replan\": false}")]
        [TestCase("{\"speak\": true, \"speech\": \"\", \"replan\": true, \"reason\": \"やあ\"}")]
        [TestCase("{\"speak\": true, \"speech\": \"  \\n\", \"replan\": true, \"reason\": \"やあ\"}")]
        [TestCase("{\"speak\": true, \"speech\": 3, \"replan\": false}")]
        [TestCase("{\"speak\": true, \"speech\": \"やあ\\u0000\", \"replan\": false}")]
        [TestCase("{\"speak\": true, \"speech\": \"やあ\", \"replan\": true, \"reason\": \" \"}")]
        [TestCase("{\"speak\": true, \"speech\": \"やあ\", \"replan\": true}")]
        [TestCase("{\"speak\": true, \"speech\": \"やあ\", \"replan\": 1, \"reason\": \"本を読む\"}")]
        public void Read_UnusableAnswer_Throws(string json)
        {
            var error = Assert.Throws<LlmException>(() => Read(json, Both));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
            Assert.That(error.ToString(), Does.Not.Contain("やあ"));
        }

        static Reaction Read(string json, ReactionQuestions asked)
        {
            return ReactionAnswer.Read(new LanguageModelAnswer(json, null), asked);
        }
    }
}
