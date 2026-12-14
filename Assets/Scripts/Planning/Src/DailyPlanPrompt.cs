using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Planning
{
    /// <summary>1 日の計画を作ってもらうための、AI への頼みを組み立てる。</summary>
    internal static class DailyPlanPrompt
    {
        const string Instructions = @"あなたは、渡された人物になりきって、その人物の 1 日の大まかな計画を立てます。

守ること:
- 計画する範囲の始まりから終わりまでを、予定に分ける。丸 1 日なら 5〜8 個にする。残りの時間が短ければ、少なくてよい。
- 予定は、「できること」だけで組み立てる。できることにないことは、予定にしない。眠ることも、できることに入っていれば予定にする。
- 人物の特徴、ライフスタイル、現在の目標に合わせる。
- 前回の計画は、予定であって、そのとおりに過ごしたとは限らない。起きたこととして扱わない。同じ計画を繰り返さない。
- 予定は、次の予定が始まるまで続く。始まる時刻の早い順に並べる。最初の予定は、範囲の始まりの時刻にする。
- start_time は、予定が始まる時刻を、24 時間表記の HH:mm で書く。0 時を過ぎた予定も、01:00 のように書く。
- activity は、することを、日本語の 1 文で書く。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""entries"": {
      ""type"": ""array"",
      ""items"": {
        ""type"": ""object"",
        ""properties"": {
          ""start_time"": { ""type"": ""string"" },
          ""activity"": { ""type"": ""string"" }
        },
        ""required"": [""start_time"", ""activity""],
        ""additionalProperties"": false
      }
    }
  },
  ""required"": [""entries""],
  ""additionalProperties"": false
}";

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("daily_plan", Schema);

        /// <summary>計画の材料をまとめて、頼みを作る。</summary>
        /// <param name="persona">計画を立てるペルソナ。</param>
        /// <param name="abilities">キャラクターにできること。1 つずつ文で書く。</param>
        /// <param name="start">計画の始まり。</param>
        /// <param name="previous">前回の計画。なければ null。</param>
        internal static LanguageModelRequest CreateRequest(
            Persona persona, IReadOnlyList<string> abilities, DateTime start, DailyPlan previous)
        {
            var date = DailyPlan.DateAt(start);
            var end = DailyPlan.EndOf(date);
            var material = string.Join("\n\n", new[]
            {
                "# 人物\n" + PromptText.Describe(persona),
                "# 計画する日\n" + PromptText.ToDateText(date),
                $"# 計画する範囲\n始まり: {PromptText.ToClockText(start, date)}\n終わり: {PromptText.ToClockText(end, date)}",
                "# できること\n" + PromptText.ToList(abilities),
                "# 前回の計画\n" + Describe(previous)
            });
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        static string Describe(DailyPlan previous)
        {
            if (previous == null) return "なし";

            var entries = previous.Entries.Select(
                entry => $"{PromptText.ToClockText(entry.Start, previous.Date)} {entry.Activity}");
            return $"{PromptText.ToDateText(previous.Date)}の予定。このとおりに過ごしたとは限らない。\n{PromptText.ToList(entries)}";
        }
    }
}
