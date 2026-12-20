using System.Collections.Generic;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Remembering
{
    /// <summary>キャラクターから見た、利用者との関係を、記憶からまとめてもらうための、AI への頼みを組み立て、答えを読む。</summary>
    internal static class RelationshipPrompt
    {
        const string Instructions = @"あなたは、渡された人物として、自分の記憶を読み返し、利用者との関係をまとめます。

守ること:
- 自分の側から見た文を、2〜3 文で書く。主語の「私」は省いてよい。
- 相手は「利用者」と書く。
- 利用者との関係（どんな相手か、どう感じているか）と、利用者について知っていること（好み、予定、約束など）を書く。
- 記憶にないことは書かない。
- 「始めたこと」は、その時刻に始めたことで、終えたとは限らない。
- 「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。利用者について考えたことを、決めつけて書かない。
- 書いた文を、summary に入れて答える。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""summary"": { ""type"": ""string"" }
  },
  ""required"": [""summary""],
  ""additionalProperties"": false
}";

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("relationship_summary", Schema);

        /// <summary>人物像と記憶をまとめて、頼みを作る。</summary>
        /// <param name="persona">まとめるペルソナ。</param>
        /// <param name="memories">材料にする記憶。作った時刻の古い順に並べる。</param>
        internal static LanguageModelRequest CreateRequest(Persona persona, IReadOnlyList<MemoryRecord> memories)
        {
            var material = "# 人物\n" + PromptText.Describe(persona) + "\n\n# 記憶\n" + MemoryLines.ToList(memories);
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        /// <summary>答えから、まとめの文を読む。</summary>
        /// <param name="answer">AI から届いた答え。</param>
        /// <returns>前後の空白を除いた、まとめの文。</returns>
        /// <exception cref="LlmException">答えが求めた形に合わないか、文が空白だけか、保存できない文字を含んでいる。</exception>
        internal static string ReadSummary(LanguageModelAnswer answer)
        {
            return SummaryAnswer.Read(answer, "利用者との関係のまとめ");
        }
    }
}
