using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Conversation
{
    /// <summary>利用者の発言への返事を書いてもらうための、AI への頼みを組み立てる。</summary>
    internal static class ConversationPrompt
    {
        const string Rules = @"あなたは、渡された人物として、利用者と話します。

守ること:
- その人物の一人称と特徴に合う話し方で、その人物の言葉として答える。
- ふだんは 1〜3 文で、短く答える。詳しく聞かれたときだけ、長く答える。
- 話し言葉で書く。見出し、箇条書き、記号での飾りを使わない。
- 「今日の計画」は予定であって、そのとおりに過ごしたとは限らない。していないことを、したことにしない。
- 「前の発言」から時間が空いていたら、続きではなく、改めて話し始めたものとして答える。
- 知らないことは、知らないと答える。";

        /// <summary>材料をまとめて、頼みを作る。</summary>
        /// <param name="persona">返事をするペルソナ。</param>
        /// <param name="plan">今日の計画。なければ null。</param>
        /// <param name="recent">これまでのやり取り。古い順に並べ、最後を、今の利用者の発言にする。</param>
        internal static LanguageModelRequest CreateRequest(Persona persona, DailyPlan plan, IReadOnlyList<ChatUtterance> recent)
        {
            var current = recent[recent.Count - 1];
            var previous = recent.Count > 1 ? recent[recent.Count - 2] : null;
            var instructions = string.Join("\n\n", new[]
            {
                Rules,
                "# 人物\n" + PromptText.Describe(persona),
                "# 今\n" + ToMomentText(current.Time),
                "# 前の発言\n" + (previous == null ? "なし。これが初めての会話である。" : ToMomentText(previous.Time)),
                "# 今日の計画\n" + Describe(plan)
            });
            return new LanguageModelRequest(instructions, recent.Select(ToMessage).ToArray());
        }

        /// <summary>日付、曜日、時刻を文にする。日付は、午前 4 時で区切らない、暦の日付である。</summary>
        /// <param name="time">文にする時刻。</param>
        static string ToMomentText(DateTime time)
        {
            return $"{PromptText.ToDateText(time.Date)} {PromptText.ToClockText(time, time.Date)}";
        }

        static string Describe(DailyPlan plan)
        {
            if (plan == null) return "なし";

            var entries = plan.Entries.Select(entry => $"{PromptText.ToClockText(entry.Start, plan.Date)} {entry.Activity}");
            return $"{PromptText.ToDateText(plan.Date)}の予定。このとおりに過ごしたとは限らない。\n{PromptText.ToList(entries)}";
        }

        static ChatMessage ToMessage(ChatUtterance utterance)
        {
            var role = utterance.Speaker == ChatSpeaker.User ? ChatRole.User : ChatRole.Assistant;
            return new ChatMessage(role, utterance.Text);
        }
    }
}
