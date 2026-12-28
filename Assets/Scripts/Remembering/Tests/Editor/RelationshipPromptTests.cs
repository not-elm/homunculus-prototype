using System;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>記憶を 1 行にする書き方と、関係のまとめの頼みの中身と、答えの読み方を確かめる。</summary>
    public sealed class RelationshipPromptTests
    {
        static readonly Guid PersonaId = new Guid("6a2f41a3-c54c-fce8-32d2-0324e1c32e22");

        /// <summary>記憶は、作った日付と時刻、種類、文の 1 行にする。行動の記憶は「始めたこと」、会話の記憶は「会話」である。</summary>
        [Test]
        public void MemoryLines_ToList_WritesDateTimeKindAndText()
        {
            var lines = MemoryLines.ToList(new[]
            {
                Memory(MemorySource.Action, "本を読み始めた", new DateTime(2026, 1, 5, 9, 5, 30)),
                Memory(MemorySource.Conversation, "利用者と星の話をした。🌟", new DateTime(2026, 12, 16, 14, 0, 0))
            });

            Assert.That(lines, Is.EqualTo("- 01/05 09:05 始めたこと: 本を読み始めた\n- 12/16 14:00 会話: 利用者と星の話をした。🌟"));
        }

        /// <summary>行動の記憶は「始めたこと」、会話の記憶は「会話」、内省の記憶は「考えたこと」の行になる。</summary>
        [Test]
        public void MemoryLines_ToList_WritesKindOfEachSource()
        {
            var lines = MemoryLines.ToList(new[]
            {
                Memory(MemorySource.Action, "本を読み始めた", At(19, 9)),
                Memory(MemorySource.Conversation, "利用者と星の話をした。", At(19, 10)),
                Reflection("利用者は、星の話になると楽しそうだ", At(19, 15))
            });

            Assert.That(lines, Is.EqualTo(
                "- 12/19 09:00 始めたこと: 本を読み始めた\n" +
                "- 12/19 10:00 会話: 利用者と星の話をした。\n" +
                "- 12/19 15:00 考えたこと: 利用者は、星の話になると楽しそうだ"));
        }

        /// <summary>行動の間の考えは、出どころが行動でも、「始めたこと」ではなく「考えたこと」の行になる。</summary>
        [Test]
        public void MemoryLines_ToList_WritesThoughtAsThought()
        {
            var lines = MemoryLines.ToList(new[] { Thought("環が氷だと知って、少し身近に感じた", At(29, 14)) });

            Assert.That(lines, Is.EqualTo("- 12/29 14:00 考えたこと: 環が氷だと知って、少し身近に感じた"));
        }

        /// <summary>番号付きの行は、渡した順に、1 から番号を付けて「1. 月/日 時:分 種類: 文」の形にする。</summary>
        [Test]
        public void MemoryLines_ToNumberedList_NumbersFromOne()
        {
            var lines = MemoryLines.ToNumberedList(new[]
            {
                Memory(MemorySource.Action, "本を読み始めた", At(19, 9)),
                Reflection("本を読むと落ち着く", At(19, 9, 30)),
                Memory(MemorySource.Conversation, "利用者と星の話をした。", At(19, 10))
            });

            Assert.That(lines, Is.EqualTo(
                "1. 12/19 09:00 始めたこと: 本を読み始めた\n" +
                "2. 12/19 09:30 考えたこと: 本を読むと落ち着く\n" +
                "3. 12/19 10:00 会話: 利用者と星の話をした。"));
        }

        /// <summary>番号付きの行にする記憶がなければ、空の文になる。</summary>
        [Test]
        public void MemoryLines_ToNumberedList_Empty_IsEmptyText()
        {
            Assert.That(MemoryLines.ToNumberedList(Array.Empty<MemoryRecord>()), Is.Empty);
        }

        /// <summary>
        /// 会話の記憶 2 件と内省の記憶 1 件で関係をまとめる頼みに、内省の記憶が「考えたこと」として入り、
        /// 考えたことの使い方（確かめたことではないので、決めつけて書かない）も入る。行動の間の考えも、「考えたこと」として入る。
        /// </summary>
        [Test]
        public void CreateRequest_Reflection_WritesThoughtWithUsage()
        {
            var memories = new[]
            {
                Memory(MemorySource.Conversation, "利用者と星の話をした。", At(19, 10)),
                Memory(MemorySource.Conversation, "利用者とオリオン座を見た。", At(19, 21)),
                Reflection("利用者は、星の話になると楽しそうだ", At(19, 22)),
                Thought("環が氷だと知って、少し身近に感じた", At(19, 23))
            };

            var request = RelationshipPrompt.CreateRequest(PersonaSamples.Create(PersonaId), memories);

            Assert.That(FakeMemoryModel.MaterialOf(request), Does.Contain(
                "- 12/19 22:00 考えたこと: 利用者は、星の話になると楽しそうだ\n" +
                "- 12/19 23:00 考えたこと: 環が氷だと知って、少し身近に感じた"));
            Assert.That(request.Instructions, Does.Contain(
                "「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて書かない。"));
        }

        /// <summary>
        /// 会話の記憶 3 件と行動の記憶 2 件で関係をまとめる頼みに、人物像と、5 件の記憶の日付、時刻、種類、文が古い順に入る。
        /// 指示は、キャラクターの側から 2〜3 文で、相手を「利用者」と書かせる。
        /// </summary>
        [Test]
        public void CreateRequest_ContainsPersonaAndMemoriesOldestFirst()
        {
            var persona = PersonaSamples.Create(PersonaId);
            var memories = new[]
            {
                Memory(MemorySource.Action, "本を読み始めた", At(15, 9)),
                Memory(MemorySource.Conversation, "利用者と朝のあいさつをした。", At(15, 10)),
                Memory(MemorySource.Action, "散歩を始めた", At(15, 16)),
                Memory(MemorySource.Conversation, "利用者は星が好きだと知った。", At(16, 14)),
                Memory(MemorySource.Conversation, "明日、利用者とオリオン座を見る約束をした。", At(16, 21, 30))
            };

            var request = RelationshipPrompt.CreateRequest(persona, memories);
            var material = FakeMemoryModel.MaterialOf(request);

            Assert.That(material, Does.Contain("名前: ミナ"));
            Assert.That(material, Does.Contain(
                "- 12/15 09:00 始めたこと: 本を読み始めた\n" +
                "- 12/15 10:00 会話: 利用者と朝のあいさつをした。\n" +
                "- 12/15 16:00 始めたこと: 散歩を始めた\n" +
                "- 12/16 14:00 会話: 利用者は星が好きだと知った。\n" +
                "- 12/16 21:30 会話: 明日、利用者とオリオン座を見る約束をした。"));
            Assert.That(request.Instructions, Does.Contain("2〜3 文"));
            Assert.That(request.Instructions, Does.Contain("「利用者」"));
            Assert.That(request.Instructions, Does.Contain("自分の側から"));
        }

        /// <summary>答えの形は、まとめの文だけを持つオブジェクトである。</summary>
        [Test]
        public void AnswerFormat_RequiresSummaryText()
        {
            var format = RelationshipPrompt.AnswerFormat;

            Assert.That(format.Name, Is.EqualTo("relationship_summary"));
            Assert.That(format.Schema, Does.Contain("\"summary\""));
            Assert.That(format.Schema, Does.Contain("\"additionalProperties\": false"));
        }

        /// <summary>まとめの文は、前後の空白を除いて読む。</summary>
        [Test]
        public void ReadSummary_Summary_ReturnsTrimmedText()
        {
            var answer = new LanguageModelAnswer("{\"summary\": \" 利用者は星が好きな人だ。\\n約束がある。 \"}", null);

            Assert.That(RelationshipPrompt.ReadSummary(answer), Is.EqualTo("利用者は星が好きな人だ。\n約束がある。"));
        }

        /// <summary>空、空白だけ、保存できない文字を含む答えは、使えない答えとして読む。</summary>
        /// <param name="json">答えの全文。</param>
        [TestCase("{\"summary\": \"\"}")]
        [TestCase("{\"summary\": \" \\u3000\\n\"}")]
        [TestCase("{\"summary\": \"星の\\u0000話\"}")]
        [TestCase("星の話をした")]
        public void ReadSummary_Unusable_FailsAsUnusableAnswer(string json)
        {
            var error = Assert.Throws<LlmException>(() => RelationshipPrompt.ReadSummary(new LanguageModelAnswer(json, null)));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }

        static MemoryRecord Memory(MemorySource source, string text, DateTime created)
        {
            var utterances = source == MemorySource.Conversation ? new UtteranceRange(1, 2) : null;
            return new MemoryRecord(PersonaId, MemoryKind.Observation, source, text, created, utterances);
        }

        static MemoryRecord Reflection(string text, DateTime created)
        {
            return new MemoryRecord(PersonaId, MemoryKind.Reflection, MemorySource.Reflection, text, created);
        }

        static MemoryRecord Thought(string text, DateTime created)
        {
            return new MemoryRecord(PersonaId, MemoryKind.Thought, MemorySource.Action, text, created);
        }
    }
}
