using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Remembering
{
    /// <summary>区切った 1 つの会話を、キャラクターの記憶としてまとめてもらうための、AI への頼みを組み立てる。</summary>
    internal static class ConversationSummaryPrompt
    {
        const string Instructions = @"あなたは、渡された人物として、利用者との会話を振り返り、自分の記憶として残す文を書きます。

守ること:
- 自分の側から見た文を、2〜3 文で書く。主語の「私」は省いてよい。
- 相手は「利用者」と書く。
- 何について話したかに加えて、利用者が話したことのうち、あとで覚えておくこと（好み、予定、約束、利用者について知ったこと）を入れる。
- 書いた文を、summary に入れて答える。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""summary"": { ""type"": ""string"" }
  },
  ""required"": [""summary""],
  ""additionalProperties"": false
}";

        const string UserLabel = "利用者";

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("conversation_summary", Schema);

        /// <summary>人物像と会話のすべての発言をまとめて、頼みを作る。</summary>
        /// <param name="persona">会話をしたペルソナ。</param>
        /// <param name="utterances">まとめる会話の発言。話した順に並べる。</param>
        internal static LanguageModelRequest CreateRequest(Persona persona, IReadOnlyList<ChatUtterance> utterances)
        {
            var lines = utterances.Select(utterance => ToLine(utterance, persona.Name));
            var material = "# 人物\n" + PromptText.Describe(persona) + "\n\n# 会話\n" + string.Join("\n", lines);
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        /// <summary>発言を、時刻、話し手、文の 1 行にする。</summary>
        /// <param name="utterance">行にする発言。</param>
        /// <param name="characterName">キャラクターの発言の、話し手として書く名前。</param>
        static string ToLine(ChatUtterance utterance, string characterName)
        {
            var time = utterance.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
            var speaker = utterance.Speaker == ChatSpeaker.User ? UserLabel : characterName;
            return $"{time} {speaker}: {utterance.Text}";
        }
    }
}
