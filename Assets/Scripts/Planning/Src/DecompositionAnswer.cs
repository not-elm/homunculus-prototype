using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Actions;
using Hmcs.Llm;
using Newtonsoft.Json.Linq;

namespace Hmcs.Planning
{
    /// <summary>AI の答えから、行動の並びを作る。</summary>
    internal static class DecompositionAnswer
    {
        /// <summary>答えの中の使える行動だけで、範囲の始まりから終わりまで、隙間のない並びを作る。</summary>
        /// <param name="date">計画の日付。</param>
        /// <param name="actions">AI に渡した行動。</param>
        /// <exception cref="LlmException">使える行動が 1 つもない。</exception>
        internal static ActionSchedule ToSchedule(
            LanguageModelAnswer answer, DateTime date, DecompositionRange range, IReadOnlyList<ActionDefinition> actions)
        {
            var drafts = ReadDrafts(answer.Text, date, actions).Where(draft => draft.Start < range.End);
            var steps = Join(FillFrom(range.Start, drafts), range.End);
            if (steps.Length == 0) throw NoUsableStep(answer.Usage);

            return new ActionSchedule(range.Entry, range.Start, range.End, steps);
        }

        /// <summary>使える行動だけを、答えの順に読む。</summary>
        static IEnumerable<Draft> ReadDrafts(string json, DateTime date, IReadOnlyList<ActionDefinition> actions)
        {
            var items = PlanJson.ReadObject(json)?["steps"] as JArray ?? new JArray();
            return items.OfType<JObject>().Select(item => ReadDraft(item, date, actions)).Where(draft => draft != null);
        }

        /// <summary>行動を 1 つ読む。使えなければ null。</summary>
        static Draft ReadDraft(JObject item, DateTime date, IReadOnlyList<ActionDefinition> actions)
        {
            var action = Find(actions, PlanJson.ReadCleanText(item["action_id"]));
            var detail = PlanJson.ReadCleanText(item["detail"]);
            if (action == null || string.IsNullOrWhiteSpace(detail)) return null;

            return PlanJson.TryReadTime(item["start_time"], date, out var start) ? new Draft(start, action, detail) : null;
        }

        /// <summary>識別子が、大文字と小文字まで同じ行動を探す。なければ null。</summary>
        static ActionDefinition Find(IReadOnlyList<ActionDefinition> actions, string id)
        {
            return id == null ? null : actions.FirstOrDefault(action => string.Equals(action.Id, id, StringComparison.Ordinal));
        }

        /// <summary>行動を始まる時刻の順に並べ、範囲の始まりから隙間なく続くようにする。</summary>
        /// <remarks>
        /// 行動は次の行動まで続くので、範囲の始まりより前の行動は、最後の 1 つだけがまだ続いている。
        /// 始まる時刻を範囲の始まりにそろえ、同じ時刻の行動のうち最後のものを残すと、その 1 つが残る。
        /// </remarks>
        static Draft[] FillFrom(DateTime start, IEnumerable<Draft> drafts)
        {
            var filled = drafts
                .OrderBy(draft => draft.Start)
                .GroupBy(draft => draft.Start < start ? start : draft.Start)
                .Select(sameStart => sameStart.Last().StartingAt(sameStart.Key))
                .ToArray();
            if (filled.Length > 0) filled[0] = filled[0].StartingAt(start);

            return filled;
        }

        /// <summary>1 つ 1 つを、次の行動が始まるまで続くようにする。最後は、範囲の終わりまで続く。</summary>
        static ActionStep[] Join(IReadOnlyList<Draft> drafts, DateTime end)
        {
            return drafts
                .Select((draft, index) => draft.Until(index + 1 < drafts.Count ? drafts[index + 1].Start : end))
                .ToArray();
        }

        static LlmException NoUsableStep(TokenUsage usage)
        {
            return new LlmException(LlmFailureKind.UnusableAnswer, "AI の答えに、使える行動がありませんでした。", usage: usage);
        }

        /// <summary>終わる時刻がまだ決まっていない行動。</summary>
        sealed class Draft
        {
            readonly ActionDefinition action;
            readonly string detail;

            /// <summary>始まる時刻、行動、することの文から作る。</summary>
            internal Draft(DateTime start, ActionDefinition action, string detail)
            {
                Start = start;
                this.action = action;
                this.detail = detail;
            }

            /// <summary>始まる時刻。</summary>
            internal DateTime Start { get; }

            /// <summary>始まる時刻だけを変えたものを返す。</summary>
            internal Draft StartingAt(DateTime start)
            {
                return new Draft(start, action, detail);
            }

            /// <summary>終わる時刻を決めて、並びに入れる行動にする。</summary>
            internal ActionStep Until(DateTime end)
            {
                return new ActionStep(action, Start, end, detail);
            }
        }
    }
}
