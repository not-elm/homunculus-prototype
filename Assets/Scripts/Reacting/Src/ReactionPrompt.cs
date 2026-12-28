using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;
using Hmcs.Remembering;

namespace Hmcs.Reacting
{
    /// <summary>反応するかを判断してもらうための、AI への頼みを組み立てる。</summary>
    /// <remarks>聞くことだけを、指示と答えの形に書く。聞かないことは、どちらにも書かない。</remarks>
    internal static class ReactionPrompt
    {
        const string Role = "あなたは、渡された人物として、自分が始めたことや考えたことを受けて、今どうするかを決めます。\n";

        const string CommonRules = @"守ること:
- ふだんは何もしない。たいていのことは、そのまま過ごせばよい。
- 決めるきっかけは、「受け止めること」である。「覚えていること」は、前にあったことを知るために使う。
- 「始めたこと」は、その時刻に始めたことで、終えたとは限らない。
- 「考えたこと」は、自分で振り返って思ったことで、確かめたことではない。";

        const string SpeechRules = @"
- 自分から話しかけるのは、利用者に伝えたいことか、聞きたいことが、はっきりあるときだけにする。あるなら speak を true にし、文を speech に書く。なければ speak を false にし、speech は空にする。
- 文は、その人物の一人称と特徴に合う話し言葉で、1〜2 文にする。見出し、箇条書き、記号での飾りを使わない。
- 「最近の発言」にある話を、くり返さない。
- 返事がなかったことを責めない。返事を急がせない。
- していないことを、したことにしない。「今日のこれからの計画」は予定であって、まだしていない。
- これからすることを話すなら、「今日のこれからの計画」にあることだけにする。
- 利用者について考えたことを、決めつけて話さない。
- 利用者の手伝いを申し出ることを、話の中心にしない。自分の過ごし方や、思ったことから話す。";

        const string ReplanRules = @"
- 今日のこれからの計画を変えるのは、始めたことや考えたことから、今日のうちに別のことをしたくなったときだけにする。今の計画で足りるなら、変えない。
- 変えるなら replan を true にし、理由を reason に 1 文で書く。何を、どの時刻から、どう変えるかを書く。時刻は、「あとで」のような言い方をせず、HH:mm で書く。変えないなら replan を false にし、reason は空にする。
- 明日より先のことは、今日の計画を変える理由にしない。";

        const string SpeechAndReplanRule = @"
- 計画を変えるなら、変えたあとにすることを話してもよい。";

        const string NoUtterances = "なし。まだ話したことがない。";

        /// <summary>求める答えの形を返す。</summary>
        /// <param name="asked">聞くこと。</param>
        internal static JsonAnswerFormat AnswerFormatFor(ReactionQuestions asked)
        {
            var fields = FieldsOf(asked).ToArray();
            var properties = string.Join(", ", fields.Select(field => $"\"{field.Name}\": {{ \"type\": \"{field.Type}\" }}"));
            var required = string.Join(", ", fields.Select(field => $"\"{field.Name}\""));
            return new JsonAnswerFormat(
                "reaction",
                $"{{ \"type\": \"object\", \"properties\": {{ {properties} }}, \"required\": [{required}], \"additionalProperties\": false }}");
        }

        /// <summary>聞くことに要る、答えの項目を、並べる順に返す。</summary>
        /// <param name="asked">聞くこと。</param>
        static IEnumerable<(string Name, string Type)> FieldsOf(ReactionQuestions asked)
        {
            if (asked.HasFlag(ReactionQuestions.Speech))
            {
                yield return ("speak", "boolean");
                yield return ("speech", "string");
            }

            if (asked.HasFlag(ReactionQuestions.Replan))
            {
                yield return ("replan", "boolean");
                yield return ("reason", "string");
            }
        }

        /// <summary>材料をまとめて、頼みを作る。</summary>
        /// <param name="material">判断の材料。</param>
        /// <param name="asked">聞くこと。</param>
        internal static LanguageModelRequest CreateRequest(ReactionMaterial material, ReactionQuestions asked)
        {
            var now = material.Now;
            var text = string.Join(
                "\n\n",
                "# 人物\n" + PromptText.Describe(material.Persona),
                "# 今\n" + $"{PromptText.ToDateText(now.Date)} {PromptText.ToClockText(now, now.Date)}",
                "# 今していること\n" + (material.CurrentAction ?? "なし"),
                "# 今日のこれからの計画\n" + DescribeAhead(material.Plan, now),
                "# 最近の発言\n" + Describe(material.Utterances),
                "# 覚えていること\n" + (material.Memories.Count == 0 ? "なし" : MemoryLines.ToList(material.Memories)),
                "# 受け止めること\n" + MemoryLines.ToList(material.Observations));
            return new LanguageModelRequest(InstructionsFor(asked), new[] { new ChatMessage(ChatRole.User, text) });
        }

        /// <summary>聞くことの決まりだけをつないで、指示にする。</summary>
        /// <param name="asked">聞くこと。</param>
        static string InstructionsFor(ReactionQuestions asked)
        {
            return asked switch
            {
                ReactionQuestions.Speech =>
                    Role + "利用者に自分から話しかけるかを決めます。\n\n" + CommonRules + SpeechRules,
                ReactionQuestions.Replan =>
                    Role + "今日のこれからの計画を変えるかを決めます。\n\n" + CommonRules + ReplanRules,
                ReactionQuestions.Speech | ReactionQuestions.Replan =>
                    Role + "利用者に自分から話しかけるかと、今日のこれからの計画を変えるかを決めます。\n\n"
                         + CommonRules + SpeechRules + ReplanRules + SpeechAndReplanRule,
                _ => throw new ArgumentOutOfRangeException(nameof(asked), asked, "聞くことがありません。")
            };
        }

        /// <summary>計画の日付に続けて、今の時刻を含む予定と、それより後の予定を、箇条書きにする。</summary>
        /// <remarks>日付が変わったあとの夜中は、前の日の計画なので、日付がないと、「次の日」がどの日かを読めない。</remarks>
        /// <param name="plan">今日の計画。</param>
        /// <param name="now">今の時刻。</param>
        static string DescribeAhead(DailyPlan plan, DateTime now)
        {
            var started = plan.Entries.Count(entry => entry.Start <= now);
            var ahead = plan.Entries.Skip(Math.Max(0, started - 1));
            var lines = ahead.Select(entry => $"{PromptText.ToClockText(entry.Start, plan.Date)} {entry.Activity}");
            return $"{PromptText.ToDateText(plan.Date)}の計画。\n{PromptText.ToList(lines)}";
        }

        static string Describe(IReadOnlyList<ChatUtterance> utterances)
        {
            return utterances.Count == 0 ? NoUtterances : string.Join("\n", utterances.Select(ToLine));
        }

        /// <summary>発言を、日付、時刻、話し手、文の 1 行にする。</summary>
        /// <param name="utterance">行にする発言。</param>
        static string ToLine(ChatUtterance utterance)
        {
            var time = utterance.Time.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            var speaker = utterance.Speaker == ChatSpeaker.User ? "利用者" : "私";
            return $"{time} {speaker}: {utterance.Text}";
        }
    }
}
