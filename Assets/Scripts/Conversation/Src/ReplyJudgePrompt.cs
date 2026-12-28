using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Conversation
{
    /// <summary>
    /// 返事のあとに、会話の区切りと、計画を渡したときは計画を変える必要が出たかを判断してもらうための、AI への頼みを組み立てる。
    /// </summary>
    /// <remarks>計画を渡すかどうかで、指示と答えの形を 2 通り持つ。計画を渡さないときは、計画のことを書かない。</remarks>
    internal static class ReplyJudgePrompt
    {
        const string Role = "あなたは、渡された人物として、利用者との会話の今を振り返ります。\n";

        const string BoundaryRules = @"守ること:
- 見るのは、いちばん新しい利用者の発言と、それへの私の返事である。それより前のやり取りは、話の流れと、間があいたかを知るために使う。
- 新しい会話が始まったと言えるのは、間があいて利用者が話しかけたとき、前の話が終わってから別の話を始めたとき、などである。間は、発言の日付と時刻で見る。いちばん新しい利用者の発言より前に発言がなければ、始まっていないと答えてよい。
- 利用者が、私から話しかけた発言に答えているなら、間があいていても、新しい会話ではない。
- 新しい会話が始まったなら、new_conversation を true にする。そうでなければ false にする。
- 会話が終わったと言えるのは、別れのあいさつをしたとき、利用者が出かける、寝る、などと言って話を終えたとき、などである。
- 会話が終わったなら、conversation_ended を true にする。そうでなければ false にする。";

        const string ReplanRules = @"
- 計画を変える必要が出たと言えるのは、時刻の決まった約束をしたとき、これからすることを頼まれて引き受けたとき、などである。
- 「今日のこれからの計画」に、もう入っていることなら、変える必要はない。
- 明日より先のことは、今日の計画を変える理由にしない。
- 変える必要が出たなら、replan を true にし、理由を reason に 1 文で書く。時刻は、「あとで」のような言い方をせず、HH:mm で書く。
- 変える必要がなければ、replan を false にし、reason は空にする。";

        const string InstructionsWithPlan =
            Role + "会話が区切れたかと、今日のこれからの計画を変える必要が出たかを決めます。\n\n" + BoundaryRules + ReplanRules;

        const string InstructionsWithoutPlan = Role + "会話が区切れたかを決めます。\n\n" + BoundaryRules;

        const string SchemaWithPlan = @"{
  ""type"": ""object"",
  ""properties"": {
    ""new_conversation"": { ""type"": ""boolean"" },
    ""conversation_ended"": { ""type"": ""boolean"" },
    ""replan"": { ""type"": ""boolean"" },
    ""reason"": { ""type"": ""string"" }
  },
  ""required"": [""new_conversation"", ""conversation_ended"", ""replan"", ""reason""],
  ""additionalProperties"": false
}";

        const string SchemaWithoutPlan = @"{
  ""type"": ""object"",
  ""properties"": {
    ""new_conversation"": { ""type"": ""boolean"" },
    ""conversation_ended"": { ""type"": ""boolean"" }
  },
  ""required"": [""new_conversation"", ""conversation_ended""],
  ""additionalProperties"": false
}";

        /// <summary>求める答えの形を返す。</summary>
        /// <param name="withPlan">計画を変える必要が出たかも聞くか。</param>
        internal static JsonAnswerFormat AnswerFormatFor(bool withPlan)
        {
            return withPlan
                ? new JsonAnswerFormat("reply_judgement", SchemaWithPlan)
                : new JsonAnswerFormat("conversation_judgement", SchemaWithoutPlan);
        }

        /// <summary>判断の材料をまとめて、頼みを作る。</summary>
        /// <param name="persona">会話をしているペルソナ。</param>
        /// <param name="plan">ペルソナの今日の計画。null なら、計画のことは書かず、聞かない。</param>
        /// <param name="now">今の時刻。</param>
        /// <param name="utterances">判断する返事までの発言。古い順に並べる。</param>
        internal static LanguageModelRequest CreateRequest(
            Persona persona, DailyPlan plan, DateTime now, IReadOnlyList<ChatUtterance> utterances)
        {
            var sections = new List<string>
            {
                "# 人物\n" + PromptText.Describe(persona),
                "# 今\n" + $"{PromptText.ToDateText(now.Date)} {PromptText.ToClockText(now, now.Date)}"
            };
            if (plan != null) sections.Add("# 今日のこれからの計画\n" + DescribeAhead(plan, now));
            sections.Add("# 会話\n" + Describe(utterances));

            var instructions = plan != null ? InstructionsWithPlan : InstructionsWithoutPlan;
            var material = string.Join("\n\n", sections);
            return new LanguageModelRequest(instructions, new[] { new ChatMessage(ChatRole.User, material) });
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

        /// <summary>発言を、日付、時刻、話し手、文の 1 行にする。日をまたいで間があいたことが分かるように、日付も書く。</summary>
        /// <param name="utterance">行にする発言。</param>
        static string ToLine(ChatUtterance utterance)
        {
            var time = utterance.Time.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            var speaker = utterance.Speaker == ChatSpeaker.User ? "利用者" : "私";
            return $"{time} {speaker}: {utterance.Text}";
        }
    }
}
