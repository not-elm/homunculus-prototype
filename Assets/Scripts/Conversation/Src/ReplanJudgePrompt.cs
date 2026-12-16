using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Conversation
{
    /// <summary>会話の中で、計画を変える必要が出たかを判断してもらうための、AI への頼みを組み立てる。</summary>
    internal static class ReplanJudgePrompt
    {
        const string Instructions = @"あなたは、渡された人物として、利用者との会話の今を振り返ります。
会話の中で、今日のこれからの計画を変える必要が出たかを決めます。

守ること:
- 見るのは、いちばん新しい利用者の発言と、それへの私の返事である。それより前のやり取りは、話の流れを知るためだけに使う。
- 変える必要が出たと言えるのは、時刻の決まった約束をしたとき、これからすることを頼まれて引き受けたとき、などである。
- 「今日のこれからの計画」に、もう入っていることなら、変える必要はない。
- 明日より先のことは、今日の計画を変える理由にしない。
- 変える必要が出たなら、replan を true にし、理由を reason に 1 文で書く。時刻は、「あとで」のような言い方をせず、HH:mm で書く。
- 変える必要がなければ、replan を false にし、reason は空にする。";

        const string Schema = @"{
  ""type"": ""object"",
  ""properties"": {
    ""replan"": { ""type"": ""boolean"" },
    ""reason"": { ""type"": ""string"" }
  },
  ""required"": [""replan"", ""reason""],
  ""additionalProperties"": false
}";

        /// <summary>求める答えの形。</summary>
        internal static JsonAnswerFormat AnswerFormat => new JsonAnswerFormat("replan_judgement", Schema);

        /// <summary>判断の材料をまとめて、頼みを作る。</summary>
        /// <param name="persona">会話をしているペルソナ。</param>
        /// <param name="plan">ペルソナの今日の計画。</param>
        /// <param name="now">今の時刻。</param>
        /// <param name="utterances">判断する返事までの発言。古い順に並べる。</param>
        internal static LanguageModelRequest CreateRequest(
            Persona persona, DailyPlan plan, DateTime now, IReadOnlyList<ChatUtterance> utterances)
        {
            var material = string.Join("\n\n", new[]
            {
                "# 人物\n" + PromptText.Describe(persona),
                "# 今\n" + $"{PromptText.ToDateText(now.Date)} {PromptText.ToClockText(now, now.Date)}",
                "# 今日のこれからの計画\n" + DescribeAhead(plan, now),
                "# 会話\n" + Describe(utterances)
            });
            return new LanguageModelRequest(Instructions, new[] { new ChatMessage(ChatRole.User, material) });
        }

        /// <summary>今の時刻を含む予定と、それより後の予定を、箇条書きにする。</summary>
        /// <param name="plan">ペルソナの今日の計画。</param>
        /// <param name="now">今の時刻。</param>
        static string DescribeAhead(DailyPlan plan, DateTime now)
        {
            var started = plan.Entries.Count(entry => entry.Start <= now);
            var ahead = plan.Entries.Skip(Math.Max(0, started - 1));
            return PromptText.ToList(ahead.Select(entry => $"{PromptText.ToClockText(entry.Start, plan.Date)} {entry.Activity}"));
        }

        static string Describe(IReadOnlyList<ChatUtterance> utterances)
        {
            return utterances.Count == 0 ? "なし" : string.Join("\n", utterances.Select(ToLine));
        }

        static string ToLine(ChatUtterance utterance)
        {
            var time = utterance.Time.ToString("HH:mm", CultureInfo.InvariantCulture);
            var speaker = utterance.Speaker == ChatSpeaker.User ? "利用者" : "私";
            return $"{time} {speaker}: {utterance.Text}";
        }
    }
}
