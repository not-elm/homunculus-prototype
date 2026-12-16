using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Prompting;

namespace Hmcs.Planning
{
    /// <summary>今日の計画を途中から作り直してもらうための、AI への頼みを組み立てる。</summary>
    /// <remarks>答えの形は、計画を作るときと同じ <see cref="DailyPlanPrompt.AnswerFormat"/> を使う。</remarks>
    internal static class ReplanPrompt
    {
        const string InstructionsHead = @"あなたは、渡された人物になりきって、その人物の今日の計画を、途中から立て直します。

守ること:
- これは、今日の計画の作り直しである。「今日のここまでの予定」は変えない。答えにも入れない。
- 計画する範囲の始まりから終わりまでを、予定に分ける。残りの時間が短ければ、少なくてよい。
- 予定は、「できること」だけで組み立てる。できることにないことは、予定にしない。眠ることも、できることに入っていれば予定にする。
- 人物の特徴、ライフスタイル、現在の目標に合わせる。";

        const string RulesWithReason = @"- 「作り直す理由」に合うように、「今日のこれからの予定（作り直す前）」を変える。
- 変える理由のない予定は、時刻もすることも、そのまま残す。";

        const string RulesWithoutReason = @"- 「今日のこれからの予定（作り直す前）」とは違う過ごし方を考える。
- 利用者との約束だと分かる予定は、時刻もすることも、そのまま残す。";

        const string InstructionsTail = @"- 予定は、次の予定が始まるまで続く。始まる時刻の早い順に並べる。
- 最初の予定は、範囲の始まりの時刻にする。
- start_time は、予定が始まる時刻を、24 時間表記の HH:mm で書く。0 時を過ぎた予定も、01:00 のように書く。
- activity は、することを、日本語の 1 文で書く。";

        const string ReasonWhenAsked = "利用者に、これからの計画を考え直すよう頼まれた。";

        /// <summary>作り直しの材料をまとめて、頼みを作る。</summary>
        /// <param name="persona">計画を立てるペルソナ。</param>
        /// <param name="abilities">キャラクターにできること。1 つずつ文で書く。</param>
        /// <param name="plan">作り直す前の、今日の計画。</param>
        /// <param name="start">作り直す範囲の始まり。分までにする。</param>
        /// <param name="reason">作り直す理由。null か空白だけなら、理由なしとして扱う。</param>
        internal static LanguageModelRequest CreateRequest(
            Persona persona, IReadOnlyList<string> abilities, DailyPlan plan, DateTime start, string reason)
        {
            var hasReason = !string.IsNullOrWhiteSpace(reason);
            var material = string.Join("\n\n", new[]
            {
                "# 人物\n" + PromptText.Describe(persona),
                "# 計画する日\n" + PromptText.ToDateText(plan.Date),
                $"# 計画する範囲\n始まり: {PromptText.ToClockText(start, plan.Date)}\n終わり: {PromptText.ToClockText(plan.End, plan.Date)}",
                "# できること\n" + PromptText.ToList(abilities),
                "# 今日のここまでの予定\n" + Describe(plan, plan.Entries.Where(entry => entry.Start < start)),
                "# 今日のこれからの予定（作り直す前）\n" + Describe(plan, plan.Entries.Where(entry => entry.Start >= start)),
                "# 作り直す理由\n" + (hasReason ? reason : ReasonWhenAsked)
            });
            return new LanguageModelRequest(
                ToInstructions(hasReason), new[] { new ChatMessage(ChatRole.User, material) });
        }

        static string Describe(DailyPlan plan, IEnumerable<PlanEntry> entries)
        {
            var lines = entries.Select(entry => $"{PromptText.ToClockText(entry.Start, plan.Date)} {entry.Activity}").ToArray();
            return lines.Length == 0 ? "なし" : PromptText.ToList(lines);
        }

        static string ToInstructions(bool hasReason)
        {
            return string.Join("\n", InstructionsHead, hasReason ? RulesWithReason : RulesWithoutReason, InstructionsTail);
        }
    }
}
