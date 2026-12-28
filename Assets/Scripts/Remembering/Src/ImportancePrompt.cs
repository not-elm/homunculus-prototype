using System;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Remembering
{
    /// <summary>記憶の重要度を決めてもらうための、AI への頼みを組み立てる。</summary>
    /// <remarks>
    /// 基準の例は、Generative Agents の公式の実装にならい、出来事の記憶と会話の記憶で分ける。行動の間の考えと内省の記憶には、考えの例を使う。
    /// </remarks>
    internal static class ImportancePrompt
    {
        const string InstructionsTemplate = @"あなたは、渡された人物として、自分の記憶を振り返ります。
その記憶が、自分の心にどれだけ残るものかを、1 から 10 の整数で決めます。

基準:
- 1 は、{0}のような、ありふれた{1}である。
- 10 は、{2}のような、心に強く残る{1}である。

決めた整数を、importance に入れて答えます。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""importance"": { ""type"": ""integer"" }
  },
  ""required"": [""importance""],
  ""additionalProperties"": false
}";

        /// <summary>行動の間の考えと、内省の記憶の、重要度を決めてもらう指示。</summary>
        static string ThoughtInstructions => string.Format(
            InstructionsTemplate, "「朝の散歩は気持ちがいい」", "考え", "「自分がいちばん大事にしているのは、利用者と過ごす時間だ」");

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("memory_importance", Schema);

        /// <summary>人物像と記憶の文をまとめて、頼みを作る。</summary>
        /// <param name="persona">記憶を持つペルソナ。</param>
        /// <param name="memory">重要度を決める記憶。種類と出どころで、基準の例を選ぶ。</param>
        internal static LanguageModelRequest CreateRequest(Persona persona, MemoryRecord memory)
        {
            var material = "# 人物\n" + PromptText.Describe(persona) + "\n\n# 記憶\n" + memory.Text;
            return new LanguageModelRequest(InstructionsFor(memory), new[] { new ChatMessage(ChatRole.User, material) });
        }

        static string InstructionsFor(MemoryRecord memory)
        {
            return (memory.Kind, memory.Source) switch
            {
                (MemoryKind.Thought, _) => ThoughtInstructions,
                (_, MemorySource.Action) => string.Format(InstructionsTemplate, "歯をみがく、ベッドを整える", "出来事", "別れ、合格"),
                (_, MemorySource.Conversation) => string.Format(InstructionsTemplate, "朝のあいさつ", "会話", "別れ話、けんか"),
                (_, MemorySource.Reflection) => ThoughtInstructions,
                _ => throw new ArgumentOutOfRangeException(nameof(memory), memory.Source, null)
            };
        }
    }
}
