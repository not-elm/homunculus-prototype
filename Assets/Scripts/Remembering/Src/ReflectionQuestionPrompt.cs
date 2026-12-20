using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;
using Newtonsoft.Json.Linq;

namespace Hmcs.Remembering
{
    /// <summary>内省の問いを、最近の記憶から作ってもらうための、AI への頼みを組み立て、答えを読む。</summary>
    internal static class ReflectionQuestionPrompt
    {
        /// <summary>使う問いの数の上限。</summary>
        internal const int MaxQuestions = 3;

        const string Instructions = @"あなたは、渡された人物として、自分の最近の記憶を読み返し、振り返るための問いを作ります。

守ること:
- 記憶に出てくる人やものごとについて、渡された記憶だけから答えられる、いちばん大事な問いを 3 つ書く。
- 記憶に書いてあることを、そのまま聞く問いにしない。いくつかの記憶を合わせて考えると答えが出る、利用者や自分についての問い（好み、気持ち、関係、大事にしていること）にする。
- 1 つの問いは 1 文にする。
- 相手は「利用者」と書く。
- 「始めたこと」は、その時刻に始めたことで、終えたとは限らない。
- 「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて書かない。
- 書いた問いを、questions に入れて答える。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""questions"": { ""type"": ""array"", ""items"": { ""type"": ""string"" } }
  },
  ""required"": [""questions""],
  ""additionalProperties"": false
}";

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("reflection_questions", Schema);

        /// <summary>人物像と最近の記憶をまとめて、頼みを作る。</summary>
        /// <param name="persona">内省するペルソナ。</param>
        /// <param name="memories">材料にする記憶。作った時刻の古い順に並べる。</param>
        internal static LanguageModelRequest CreateRequest(Persona persona, IReadOnlyList<MemoryRecord> memories)
        {
            var material = "# 人物\n" + PromptText.Describe(persona) + "\n\n# 記憶\n" + MemoryLines.ToList(memories);
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        /// <summary>答えから、使える問いを、前から <see cref="MaxQuestions"/> つまで読む。</summary>
        /// <remarks>文でない問いと、空、空白だけ、保存できない文字を含む問いは除く。</remarks>
        /// <param name="answer">AI から届いた答え。</param>
        /// <returns>前後の空白を除いた、1 つ以上の問い。</returns>
        /// <exception cref="LlmException">答えが求めた形に合わないか、使える問いが 1 つもない。</exception>
        internal static IReadOnlyList<string> ReadQuestions(LanguageModelAnswer answer)
        {
            var questions = AnswerJson.ReadObject(answer.Text)?["questions"] as JArray;
            var usable = (questions ?? new JArray())
                .Where(question => question.Type == JTokenType.String)
                .Select(question => ((string)question).Trim())
                .Where(SummaryAnswer.IsStorable)
                .Take(MaxQuestions)
                .ToArray();
            return usable.Length > 0
                ? usable
                : throw new LlmException(
                    LlmFailureKind.UnusableAnswer, "AI の答えから、内省の問いを読めませんでした。", usage: answer.Usage);
        }
    }
}
