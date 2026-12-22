using System;
using System.Collections.Generic;
using Hmcs.Llm;
using Hmcs.Memory.Tests.Editor;
using NUnit.Framework;
using static Hmcs.Memory.Tests.Editor.DailyPlanSamples;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>目標の書き換えの頼みの中身と、答えの読み方を確かめる。</summary>
    public sealed class GoalRevisionPromptTests
    {
        const string CurrentGoal = "星座を覚える";

        const string ThoughtUsage =
            "「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて書かない。";

        const string ActionUsage = "「始めたこと」は、その時刻に始めたことで、終えたとは限らない。";

        static readonly Guid PersonaId = new Guid("5c4d3e2f-0000-4000-8000-000000000031");

        /// <summary>
        /// 頼みに、人物像と、今日の日付と、1 から番号を付けた記憶の行が入る。指示には、そのままにしてよいこと、記憶に理由があるときだけ書き換えること、
        /// 根拠の番号を書くこと、1 つの目標を 1 文で 60 文字までで書くこと、学び考える形にすること、手伝いを中心にしないことと、記憶の使い方が入る。
        /// </summary>
        [Test]
        public void Request_HasPersonaDateMemoriesAndRules()
        {
            var request = GoalRevisionPrompt.CreateRequest(PersonaSamples.Create(PersonaId), At(14, 0), new[]
            {
                new MemoryRecord(PersonaId, MemoryKind.Observation, MemorySource.Action, "月を見た", At(13, 20)),
                new MemoryRecord(PersonaId, MemoryKind.Reflection, MemorySource.Reflection, "月の形が気になっている", At(13, 21))
            });

            var material = request.Messages[0].Text;
            Assert.That(material, Does.StartWith("# 人物\n"));
            Assert.That(material, Does.Contain("名前: ミナ"));
            Assert.That(material, Does.Contain($"現在の目標: {CurrentGoal}"));
            Assert.That(material, Does.EndWith(
                "# 今日\n2026年12月14日（月曜日）\n\n" +
                "# 記憶\n" +
                "1. 12/13 20:00 始めたこと: 月を見た\n" +
                "2. 12/13 21:00 考えたこと: 月の形が気になっている"));
            Assert.That(request.Instructions, Does.Contain("そのままにしてよい"));
            Assert.That(request.Instructions, Does.Contain("記憶に理由があるときだけ"));
            Assert.That(request.Instructions, Does.Contain("番号"));
            Assert.That(request.Instructions, Does.Contain("1 つの目標を、自分の側から 1 文で、60 文字までで書く"));
            Assert.That(request.Instructions, Does.Contain("何について学び、考えるかの形"));
            Assert.That(request.Instructions, Does.Contain("利用者の手伝いを、目標の中心にしない"));
            Assert.That(request.Instructions, Does.Contain(ActionUsage));
            Assert.That(request.Instructions, Does.Contain(ThoughtUsage));
        }

        /// <summary>答えの形は、真偽の change と、文の goal と、整数の配列 evidence だけを持つオブジェクトである。</summary>
        [Test]
        public void AnswerFormat_IsChangeGoalAndEvidence()
        {
            var format = GoalRevisionPrompt.AnswerFormat;

            Assert.That(format.Name, Is.EqualTo("goal_revision"));
            Assert.That(format.Schema, Does.Contain("\"change\": { \"type\": \"boolean\" }"));
            Assert.That(format.Schema, Does.Contain("\"goal\": { \"type\": \"string\" }"));
            Assert.That(format.Schema, Does.Contain("\"evidence\""));
            Assert.That(format.Schema, Does.Contain("\"integer\""));
            Assert.That(format.Schema, Does.Contain("\"required\": [\"change\", \"goal\", \"evidence\"]"));
            Assert.That(format.Schema, Does.Contain("\"additionalProperties\": false"));
        }

        /// <summary>そのままにする答えは、目標や根拠が残っていても、そのままにするものとして読む。</summary>
        /// <param name="json">AI の答え。</param>
        [TestCase("{\"change\": false, \"goal\": \"\", \"evidence\": []}")]
        [TestCase("{\"change\": false, \"goal\": \"月を調べる\", \"evidence\": [1]}")]
        public void ReadAnswer_Keep_ReturnsNull(string json)
        {
            Assert.That(Read(json), Is.Null);
        }

        /// <summary>書き換える答えでは、新しい目標は前後の空白を除き、根拠の番号は、答えた順に、重なりを除いて読む。</summary>
        [Test]
        public void ReadAnswer_Change_ReadsGoalAndNumbers()
        {
            var revision = Read("{\"change\": true, \"goal\": \" 月の満ち欠けを調べる \", \"evidence\": [5, 2, 5]}");

            Assert.That(revision.Value.Goal, Is.EqualTo("月の満ち欠けを調べる"));
            Assert.That(revision.Value.Evidence, Is.EqualTo(new[] { 5, 2 }));
        }

        /// <summary>10 件の記憶を渡した頼みの答えでは、1〜10 の整数の番号だけを読む。</summary>
        [Test]
        public void ReadAnswer_NumbersOutOfRangeOrNotInteger_AreDropped()
        {
            var revision = Read("{\"change\": true, \"goal\": \"月を調べる\", \"evidence\": [3, 12, 0, -1, 1.5, \"4\", null, 10]}");

            Assert.That(revision.Value.Evidence, Is.EqualTo(new[] { 3, 10 }));
        }

        /// <summary>新しい目標が、前後の空白を除くと今の目標と同じ文なら、根拠や長さによらず、そのままにするものとして読む。</summary>
        /// <param name="json">AI の答え。</param>
        [TestCase("{\"change\": true, \"goal\": \" 星座を覚える \", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"星座を覚える\", \"evidence\": []}")]
        public void ReadAnswer_SameAsCurrent_ReturnsNull(string json)
        {
            Assert.That(Read(json), Is.Null);
        }

        /// <summary>新しい目標は、UTF-16 の単位で 60 までなら通り、61 なら使えない答えになる。</summary>
        [Test]
        public void ReadAnswer_GoalLength_IsCountedInUtf16Units()
        {
            var sixty = new string('星', 58) + "🌟";
            var sixtyOne = new string('星', 59) + "🌟";

            Assert.That(Read(ChangeTo(sixty)).Value.Goal, Is.EqualTo(sixty));
            AssertUnusable(ChangeTo(sixtyOne));
            AssertUnusable(ChangeTo(new string('星', 61)));
        }

        /// <summary>
        /// 新しい目標が、空、空白だけ、改行を含む、NUL を含むときと、渡した範囲の根拠の番号がないときと、求めた形に合わない答えは、
        /// 使えない答えとして読む。
        /// </summary>
        /// <param name="json">AI の答え。</param>
        [TestCase("{\"change\": true, \"goal\": \"\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"   \", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"月を\\n調べる\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"月を\\r調べる\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"月を\\u2028調べる\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"月を\\u2029調べる\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"壊れた\\u0000目標\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"月を調べる\", \"evidence\": []}")]
        [TestCase("{\"change\": true, \"goal\": \"月を調べる\", \"evidence\": [11, 12]}")]
        [TestCase("{\"change\": \"true\", \"goal\": \"月を調べる\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": 5, \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"evidence\": [1]}")]
        [TestCase("{\"goal\": \"月を調べる\", \"evidence\": [1]}")]
        [TestCase("{\"change\": true, \"goal\": \"月を調べる\"}")]
        [TestCase("{\"change\": true, \"goal\": \"月を調べる\", \"evidence\": 1}")]
        [TestCase("目標を書き換えた")]
        public void ReadAnswer_Unusable_FailsAsUnusableAnswer(string json)
        {
            AssertUnusable(json);
        }

        /// <summary>新しい目標が、片方だけのサロゲートを含む答えは、使えない答えとして読む。</summary>
        /// <remarks>JSON のエスケープで書くと、読むときに置き換え文字になるので、文字のまま答えに入れる。</remarks>
        [Test]
        public void ReadAnswer_LoneSurrogate_FailsAsUnusableAnswer()
        {
            AssertUnusable(ChangeTo("月を\ud83c調べる"));
        }

        static string ChangeTo(string goal)
        {
            return $"{{\"change\": true, \"goal\": \"{goal}\", \"evidence\": [1]}}";
        }

        static (string Goal, IReadOnlyList<int> Evidence)? Read(string json)
        {
            return GoalRevisionPrompt.ReadAnswer(new LanguageModelAnswer(json, null), CurrentGoal, 10);
        }

        static void AssertUnusable(string json)
        {
            var error = Assert.Throws<LlmException>(() => Read(json));

            Assert.That(error.Kind, Is.EqualTo(LlmFailureKind.UnusableAnswer));
        }
    }
}
