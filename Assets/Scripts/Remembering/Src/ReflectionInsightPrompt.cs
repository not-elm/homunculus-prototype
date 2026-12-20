using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;
using Newtonsoft.Json.Linq;

namespace Hmcs.Remembering
{
    /// <summary>内省の問いについての考えを、取り出した記憶から書いてもらうための、AI への頼みを組み立て、答えを読む。</summary>
    internal static class ReflectionInsightPrompt
    {
        const string Instructions = @"あなたは、渡された人物として、問いについて、自分の記憶を読み返して考えます。

守ること:
- 記憶から言える考えを 1 つ、自分の側から 1〜2 文で書く。主語の「私」は省いてよい。
- 起きたことや話したことを、言い直さない。いくつかの記憶から言える、利用者や自分についての気づき（好み、気持ち、関係、大事にしていること）を書く。
- 相手は「利用者」と書く。
- 記憶にないことは書かない。
- 「始めたこと」は、その時刻に始めたことで、終えたとは限らない。
- 「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて書かない。
- 書いた考えを insight に、考えの根拠にした記憶の行の番号を evidence に入れて答える。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""insight"": { ""type"": ""string"" },
    ""evidence"": { ""type"": ""array"", ""items"": { ""type"": ""integer"" } }
  },
  ""required"": [""insight"", ""evidence""],
  ""additionalProperties"": false
}";

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("reflection_insight", Schema);

        /// <summary>人物像と、問いと、番号を付けた記憶をまとめて、頼みを作る。</summary>
        /// <param name="persona">内省するペルソナ。</param>
        /// <param name="question">考える問い。</param>
        /// <param name="memories">材料にする記憶。作った時刻の古い順に並べる。前から 1、2、… の番号を付ける。</param>
        internal static LanguageModelRequest CreateRequest(Persona persona, string question, IReadOnlyList<MemoryRecord> memories)
        {
            var material = "# 人物\n" + PromptText.Describe(persona) + "\n\n# 問い\n" + question +
                "\n\n# 記憶\n" + MemoryLines.ToNumberedList(memories);
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        /// <summary>答えから、考えの文と、根拠の記憶の番号を読む。</summary>
        /// <remarks>番号は、1 から渡した件数までの整数だけを、答えた順に、重なりを除いて読む。残る番号がなければ、空にする。</remarks>
        /// <param name="answer">AI から届いた答え。</param>
        /// <param name="memoryCount">頼みで渡した記憶の件数。</param>
        /// <returns>前後の空白を除いた考えの文と、根拠の番号。</returns>
        /// <exception cref="LlmException">答えが求めた形に合わないか、考えの文が空白だけか、保存できない文字を含んでいる。</exception>
        internal static (string Text, IReadOnlyList<int> Evidence) ReadInsight(LanguageModelAnswer answer, int memoryCount)
        {
            var json = AnswerJson.ReadObject(answer.Text);
            var insight = json?["insight"];
            var text = insight?.Type == JTokenType.String ? ((string)insight).Trim() : "";
            if (!SummaryAnswer.IsStorable(text) || !(json["evidence"] is JArray evidence))
            {
                throw new LlmException(
                    LlmFailureKind.UnusableAnswer, "AI の答えから、内省の考えを読めませんでした。", usage: answer.Usage);
            }

            return (text, ReadNumbers(evidence, memoryCount));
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
    }
}
