using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;
using Newtonsoft.Json.Linq;

namespace Hmcs.Remembering
{
    /// <summary>「現在の目標」をそのままにするか書き換えるかを、記憶から選んでもらうための、AI への頼みを組み立て、答えを読む。</summary>
    internal static class GoalRevisionPrompt
    {
        /// <summary>新しい目標の文字数の上限。UTF-16 の単位で数える。</summary>
        internal const int MaxGoalLength = 60;

        const string Instructions = @"あなたは、渡された人物として、今日の始まりに、自分の記憶を読み返して、「現在の目標」を見直します。

守ること:
- 目標は、そのままにしてよい。そのままにするなら、change を false にし、goal を空の文に、evidence を空の配列にする。
- 書き換えるのは、記憶に理由があるときだけにする（目標を果たした、興味が移った、新しく続けたいことができた、など）。
- 書き換えるなら、change を true にし、新しい目標を goal に、書き換える理由にした記憶の行の番号を evidence に入れる。
- 新しい目標は、1 つの目標を、自分の側から 1 文で、60 文字までで書く。主語の「私」は省いてよい。
- 新しい目標は、何について学び、考えるかの形にする。利用者の手伝いを、目標の中心にしない。
- 相手は「利用者」と書く。
- 記憶にないことを、理由にしない。
- 「始めたこと」は、その時刻に始めたことで、終えたとは限らない。
- 「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて書かない。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""change"": { ""type"": ""boolean"" },
    ""goal"": { ""type"": ""string"" },
    ""evidence"": { ""type"": ""array"", ""items"": { ""type"": ""integer"" } }
  },
  ""required"": [""change"", ""goal"", ""evidence""],
  ""additionalProperties"": false
}";

        static readonly char[] LineBreaks = { '\r', '\n', '\u2028', '\u2029' };

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("goal_revision", Schema);

        /// <summary>人物像と、今日の日付と、番号を付けた記憶をまとめて、頼みを作る。</summary>
        /// <param name="persona">目標を見直すペルソナ。</param>
        /// <param name="planDate">見直す計画の日付。</param>
        /// <param name="memories">材料にする記憶。作った時刻の古い順に並べる。前から 1、2、… の番号を付ける。</param>
        internal static LanguageModelRequest CreateRequest(Persona persona, DateTime planDate, IReadOnlyList<MemoryRecord> memories)
        {
            var material = "# 人物\n" + PromptText.Describe(persona) + "\n\n# 今日\n" + PromptText.ToDateText(planDate) +
                "\n\n# 記憶\n" + MemoryLines.ToNumberedList(memories);
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        /// <summary>答えから、そのままにするか、新しい目標と根拠の記憶の番号を読む。</summary>
        /// <remarks>
        /// 新しい目標は、前後の空白を除いて読む。今の目標と同じ文なら、そのままにしたものとする。
        /// 根拠の番号は、1 から渡した件数までの整数だけを、答えた順に、重なりを除いて読む。
        /// </remarks>
        /// <param name="answer">AI から届いた答え。</param>
        /// <param name="currentGoal">今の目標。</param>
        /// <param name="memoryCount">頼みで渡した記憶の件数。</param>
        /// <returns>書き換えるなら、新しい目標と根拠の番号。そのままにするなら null。</returns>
        /// <exception cref="LlmException">
        /// 答えが求めた形に合わないか、新しい目標が、空、改行を含む、60 文字を超える、保存できない文字を含む、のどれかか、渡した範囲の根拠の番号がない。
        /// </exception>
        internal static (string Goal, IReadOnlyList<int> Evidence)? ReadAnswer(
            LanguageModelAnswer answer, string currentGoal, int memoryCount)
        {
            var json = AnswerJson.ReadObject(answer.Text);
            var change = json?["change"];
            var goal = json?["goal"];
            if (change?.Type != JTokenType.Boolean || goal?.Type != JTokenType.String || !(json["evidence"] is JArray evidence))
            {
                throw Unusable(answer, "AI の答えが、目標の書き換えの形になっていません。");
            }

            var text = ((string)goal).Trim();
            if (!(bool)change || text == (currentGoal ?? "").Trim()) return null;

            var numbers = ReadNumbers(evidence, memoryCount);
            if (!IsUsableGoal(text)) throw Unusable(answer, "AI の答えの新しい目標が、決まりに合いません。");
            if (numbers.Count == 0) throw Unusable(answer, "AI の答えに、渡した記憶の根拠の番号がありません。");

            return (text, numbers);
        }

        /// <summary>新しい目標が、空でなく、改行を含まず、上限の文字数までで、保存できる文かを調べる。</summary>
        /// <param name="goal">前後の空白を除いた、新しい目標。</param>
        static bool IsUsableGoal(string goal)
        {
            return goal.Length <= MaxGoalLength && goal.IndexOfAny(LineBreaks) < 0 && SummaryAnswer.IsStorable(goal);
        }

        /// <summary>根拠の番号のうち、1 から件数までの整数だけを、重なりを除いて読む。</summary>
        /// <param name="evidence">答えの根拠の番号の配列。</param>
        /// <param name="memoryCount">頼みで渡した記憶の件数。</param>
        static IReadOnlyList<int> ReadNumbers(JArray evidence, int memoryCount)
        {
            return evidence
                .OfType<JValue>()
                .Where(number => number.Value is long value && value >= 1 && value <= memoryCount)
                .Select(number => (int)(long)number.Value)
                .Distinct()
                .ToArray();
        }

        static LlmException Unusable(LanguageModelAnswer answer, string message)
        {
            return new LlmException(LlmFailureKind.UnusableAnswer, message, usage: answer.Usage);
        }
    }
}
