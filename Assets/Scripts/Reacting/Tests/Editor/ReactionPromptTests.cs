using System;
using System.Linq;
using Hmcs.Memory;
using Hmcs.Memory.Tests.Editor;
using Hmcs.Remembering;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.ChatSamples;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Reacting.Tests.Editor
{
    /// <summary>反応の判断の頼みに、材料がそろうことと、聞くことに合わせて指示と答えの形が変わることを確かめる。</summary>
    public sealed class ReactionPromptTests
    {
        const ReactionQuestions Both = ReactionQuestions.Speech | ReactionQuestions.Replan;

        readonly Persona persona = PersonaSamples.Create();

        /// <summary>ペルソナの 8 つの項目、今の日付と曜日と時刻、今している行動、これからの予定、最近の発言、選んだ記憶、判断する観察が入る。</summary>
        [Test]
        public void CreateRequest_SendsEveryMaterial()
        {
            var text = MaterialOf(CreateMaterial());

            AssertContainsAll(text, "名前: ミナ", "年齢: 20", "女性", "わたし", "物静か", "星に興味がある", "8時に起きて23時に寝る", "星座を覚える");
            AssertContainsAll(
                text,
                "# 今\n2026年12月16日（水曜日） 09:20",
                "# 今していること\n星座の本を開く",
                "# 今日のこれからの計画\n2026年12月16日（水曜日）の計画。\n- 09:00 本を読む\n- 12:00 昼食を作る",
                "# 最近の発言\n12/15 21:00 利用者: おやすみ\n12/15 21:01 私: おやすみ。",
                "# 覚えていること\n- 12/15 20:00 会話: 利用者と星の話をした。",
                "# 受け止めること\n- 12/16 09:20 始めたこと: 星座の本を開く");
        }

        /// <summary>もう終わった予定は入らず、今の予定から後だけが入る。</summary>
        [Test]
        public void CreateRequest_Later_SendsOnlyCurrentAndLaterEntries()
        {
            var text = MaterialOf(CreateMaterial(now: At(16, 13)));

            Assert.That(text, Does.Contain("の計画。\n- 12:00 昼食を作る").And.Not.Contain("09:00 本を読む"));
        }

        /// <summary>日付が変わったあとの夜中は、「次の日」がどの日かを読めるように、前の日の計画であることが入る。</summary>
        [Test]
        public void CreateRequest_AfterMidnight_TellsPlanDate()
        {
            var plan = Create(persona.Id, (At(16, 21), "星を見る"), (At(17, 1), "眠る"));
            var text = MaterialOf(CreateMaterial(now: At(17, 0, 30), plan: plan));

            AssertContainsAll(
                text,
                "# 今\n2026年12月17日（木曜日） 00:30",
                "# 今日のこれからの計画\n2026年12月16日（水曜日）の計画。\n- 21:00 星を見る\n- 次の日の 01:00 眠る");
        }

        /// <summary>今の行動、発言、選んだ記憶がなければ、ないことが入る。</summary>
        [Test]
        public void CreateRequest_WithoutOptionalMaterial_TellsNone()
        {
            var text = MaterialOf(CreateMaterial(action: null, talked: false, remembers: false));

            AssertContainsAll(text, "# 今していること\nなし", "# 最近の発言\nなし。まだ話したことがない。", "# 覚えていること\nなし");
        }

        /// <summary>聞くことが何でも、ふだんは何もしないように頼む。</summary>
        /// <param name="asked">聞くこと。</param>
        [TestCase((int)Both)]
        [TestCase((int)ReactionQuestions.Speech)]
        [TestCase((int)ReactionQuestions.Replan)]
        public void CreateRequest_AlwaysTellsToDoNothingUsually(int asked)
        {
            Assert.That(InstructionsFor((ReactionQuestions)asked), Does.Contain("ふだんは何もしない"));
        }

        /// <summary>話しかけるかを聞くときは、話しかけ方の決まりをすべて指示する。</summary>
        /// <param name="asked">聞くこと。</param>
        [TestCase((int)Both)]
        [TestCase((int)ReactionQuestions.Speech)]
        public void CreateRequest_AsksSpeech_TellsSpeechRules(int asked)
        {
            AssertContainsAll(
                InstructionsFor((ReactionQuestions)asked),
                "伝えたいことか、聞きたいことが、はっきりあるときだけ",
                "くり返さない",
                "返事がなかったことを責めない",
                "返事を急がせない",
                "していないことを、したことにしない",
                "1〜2 文",
                "話し言葉",
                "手伝いを申し出ることを、話の中心にしない",
                "speak",
                "speech");
        }

        /// <summary>計画を変えるかを聞くときは、理由の書き方を指示する。</summary>
        /// <param name="asked">聞くこと。</param>
        [TestCase((int)Both)]
        [TestCase((int)ReactionQuestions.Replan)]
        public void CreateRequest_AsksReplan_TellsReplanRules(int asked)
        {
            AssertContainsAll(
                InstructionsFor((ReactionQuestions)asked), "何を、どの時刻から、どう変えるか", "HH:mm", "明日より先のこと", "replan", "reason");
        }

        /// <summary>聞かないことは、指示にも、答えの形にも書かない。</summary>
        [Test]
        public void CreateRequest_DoesNotMentionWhatIsNotAsked()
        {
            var speechOnly = InstructionsFor(ReactionQuestions.Speech);
            var replanOnly = InstructionsFor(ReactionQuestions.Replan);

            Assert.That(speechOnly, Does.Not.Contain("replan").And.Not.Contain("reason").And.Not.Contain("計画を変える"));
            Assert.That(replanOnly, Does.Not.Contain("speak").And.Not.Contain("speech").And.Not.Contain("話しかけ"));
        }

        /// <summary>答えの形は、聞くことの項目だけを、すべて必須で求め、ほかの項目を断る。</summary>
        /// <param name="asked">聞くこと。</param>
        /// <param name="names">求める項目の名前。</param>
        [TestCase((int)Both, "speak", "speech", "replan", "reason")]
        [TestCase((int)ReactionQuestions.Speech, "speak", "speech")]
        [TestCase((int)ReactionQuestions.Replan, "replan", "reason")]
        public void AnswerFormatFor_RequiresOnlyAskedFields(int asked, params string[] names)
        {
            var schema = JObject.Parse(ReactionPrompt.AnswerFormatFor((ReactionQuestions)asked).Schema);

            Assert.That(((JObject)schema["properties"]).Properties().Select(property => property.Name), Is.EqualTo(names));
            Assert.That(schema["required"].Select(name => (string)name), Is.EqualTo(names));
            Assert.That((bool)schema["additionalProperties"], Is.False);
            Assert.That((string)schema["type"], Is.EqualTo("object"));
            Assert.That(
                ((JObject)schema["properties"]).Properties().Select(property => (string)property.Value["type"]),
                Is.EqualTo(names.Select(name => name == "speak" || name == "replan" ? "boolean" : "string")));
        }

        static void AssertContainsAll(string text, params string[] expected)
        {
            foreach (var part in expected) Assert.That(text, Does.Contain(part));
        }

        static string MaterialOf(ReactionMaterial material)
        {
            return ReactionPrompt.CreateRequest(material, Both).Messages.Single().Text;
        }

        string InstructionsFor(ReactionQuestions asked)
        {
            return ReactionPrompt.CreateRequest(CreateMaterial(), asked).Instructions;
        }

        /// <summary>16 日の 9 時 20 分に「星座の本を開く」を始めたときの材料を作る。</summary>
        /// <param name="now">今の時刻。渡さなければ、9 時 20 分にする。</param>
        /// <param name="action">今している行動の文。</param>
        /// <param name="talked">前の夜に 1 往復話しているか。</param>
        /// <param name="remembers">選んだ記憶が 1 件あるか。</param>
        /// <param name="plan">今日の計画。渡さなければ、9 時と 12 時に始まる予定が 1 つずつあるものにする。</param>
        ReactionMaterial CreateMaterial(
            DateTime? now = null, string action = "星座の本を開く", bool talked = true, bool remembers = true, DailyPlan plan = null)
        {
            var utterances = new[] { User(persona.Id, "おやすみ", At(15, 21)), Character(persona.Id, "おやすみ。", At(15, 21, 1)) };
            var memory = Memory(MemorySource.Conversation, "利用者と星の話をした。", At(15, 20));
            return new ReactionMaterial(
                persona, now ?? At(16, 9, 20), action,
                plan ?? Create(persona.Id, (At(16, 9), "本を読む"), (At(16, 12), "昼食を作る")),
                talked ? utterances : Array.Empty<ChatUtterance>(),
                new[] { Memory(MemorySource.Action, "星座の本を開く", At(16, 9, 20)) },
                remembers ? new[] { memory } : Array.Empty<MemoryRecord>());
        }

        MemoryRecord Memory(MemorySource source, string text, DateTime created)
        {
            return new MemoryRecord(persona.Id, MemoryKind.Observation, source, text, created);
        }
    }
}
