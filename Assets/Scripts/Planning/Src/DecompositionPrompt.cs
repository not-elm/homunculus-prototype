using System.Collections.Generic;
using System.Linq;
using Hmcs.Actions;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Planning
{
    /// <summary>予定を行動の並びに分けてもらうための、AI への頼みを組み立てる。</summary>
    internal static class DecompositionPrompt
    {
        const string Instructions = @"あなたは、渡された人物になりきって、その人物の予定の 1 つを、行動の並びに分けます。

守ること:
- 「分ける予定」を、「分ける範囲」の始まりから終わりまで、行動の並びに分ける。
- 行動は、「使える行動」の中からだけ選ぶ。action_id には、選んだ行動の識別子を、書かれているとおりに写す。
- 同じ行動を、何度使ってもよい。眠るような、ひと続きのことは、1 つの行動でよい。
- 1 つの行動は 5 分以上にし、数は 1〜8 個にする。範囲が短ければ、少なくてよい。
- 人物の特徴、ライフスタイル、現在の目標に合わせる。今日の計画の、前後の予定とつながるようにする。
- 行動は、次の行動が始まるまで続く。始まる時刻の早い順に並べる。最初の行動は、範囲の始まりの時刻にする。
- start_time は、行動が始まる時刻を、24 時間表記の HH:mm で書く。0 時を過ぎた時刻も、01:00 のように書く。
- detail は、その行動で具体的にすることを、日本語の 1 文で書く。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""steps"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""properties"": {
          ""start_time"": { ""type"": ""string"" },
          ""action_id"": { ""type"": ""string"" },
          ""detail"": { ""type"": ""string"" }
        },
        ""required"": [""start_time"", ""action_id"", ""detail""],
        ""additionalProperties"": false
      }
    }
  },
  ""required"": [""steps""],
  ""additionalProperties"": false
}";

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("action_steps", Schema);

        /// <summary>分ける材料をまとめて、頼みを作る。</summary>
        /// <param name="persona">予定を持つペルソナ。</param>
        /// <param name="plan">分ける予定を含む、今日の計画。</param>
        /// <param name="range">分ける予定と、分ける時刻の範囲。</param>
        /// <param name="actions">使える行動。この順に並べて渡す。</param>
        internal static LanguageModelRequest CreateRequest(
            Persona persona, DailyPlan plan, DecompositionRange range, IReadOnlyList<ActionDefinition> actions)
        {
            var date = plan.Date;
            var material = string.Join("\n\n", new[]
            {
                "# 人物\n" + PromptText.Describe(persona),
                "# 日付\n" + PromptText.ToDateText(date),
                "# 今日の計画\n" + Describe(plan),
                "# 分ける予定\n" + range.Entry.Activity,
                $"# 分ける範囲\n始まり: {PromptText.ToClockText(range.Start, date)}\n終わり: {PromptText.ToClockText(range.End, date)}",
                "# 使える行動\n" + PromptText.ToList(actions.Select(action => $"{action.Id}: {action.Description}"))
            });
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        static string Describe(DailyPlan plan)
        {
            return PromptText.ToList(
                plan.Entries.Select(entry => $"{PromptText.ToClockText(entry.Start, plan.Date)} {entry.Activity}"));
        }
    }
}
