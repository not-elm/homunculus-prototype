using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Newtonsoft.Json.Linq;

namespace Hmcs.Planning
{
    /// <summary>AI の答えから、1 日の計画を作る。</summary>
    internal static class DailyPlanAnswer
    {
        /// <summary>答えの中の使える予定だけで、始まりから次の午前 4 時まで、隙間のない計画を作る。</summary>
        /// <param name="answer">AI の答え。</param>
        /// <param name="personaId">計画を立てるペルソナの ID。</param>
        /// <param name="start">計画の始まり。分までにする。</param>
        /// <exception cref="LlmException">使える予定が 1 つもない。</exception>
        internal static DailyPlan ToPlan(LanguageModelAnswer answer, Guid personaId, DateTime start)
        {
            var date = DailyPlan.DateAt(start);
            return new DailyPlan(personaId, date, ToEntries(answer, date, start));
        }

        /// <summary>答えの中の使える予定だけを、始まりから隙間なく続く並びにして返す。</summary>
        /// <param name="answer">AI の答え。</param>
        /// <param name="date">計画の日付。</param>
        /// <param name="start">並びの始まり。分までにする。</param>
        /// <exception cref="LlmException">使える予定が 1 つもない。</exception>
        internal static PlanEntry[] ToEntries(LanguageModelAnswer answer, DateTime date, DateTime start)
        {
            var entries = FillFrom(start, ReadEntries(answer.Text, date));
            if (entries.Length == 0) throw NoUsableEntry(answer.Usage);

            return entries;
        }

        /// <summary>使える予定だけを、答えの順に読む。</summary>
        /// <param name="json">AI の答えの文。</param>
        /// <param name="date">計画の日付。</param>
        static IEnumerable<PlanEntry> ReadEntries(string json, DateTime date)
        {
            var items = PlanJson.ReadObject(json)?["entries"] as JArray ?? new JArray();
            return items.OfType<JObject>().Select(item => ReadEntry(item, date)).Where(entry => entry != null);
        }

        /// <summary>予定を 1 つ読む。使えなければ null。</summary>
        /// <param name="item">予定 1 つ分の JSON。</param>
        /// <param name="date">計画の日付。</param>
        static PlanEntry ReadEntry(JObject item, DateTime date)
        {
            if (!PlanJson.TryReadTime(item["start_time"], date, out var start)) return null;

            try
            {
                return new PlanEntry(start, PlanJson.ReadCleanText(item["activity"]));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        /// <summary>予定を始まる時刻の順に並べ、始まりから隙間なく続くようにする。</summary>
        /// <remarks>
        /// 予定は次の予定まで続くので、始まりより前の予定は、最後の 1 つだけがまだ続いている。
        /// 始まる時刻を計画の始まりにそろえ、同じ時刻の予定のうち最後のものを残すと、その 1 つが残る。
        /// </remarks>
        /// <param name="start">計画の始まり。</param>
        /// <param name="entries">使える予定。答えの順に並べる。</param>
        static PlanEntry[] FillFrom(DateTime start, IEnumerable<PlanEntry> entries)
        {
            var filled = entries
                .OrderBy(entry => entry.Start)
                .GroupBy(entry => entry.Start < start ? start : entry.Start)
                .Select(sameStart => new PlanEntry(sameStart.Key, sameStart.Last().Activity))
                .ToArray();
            if (filled.Length > 0) filled[0] = new PlanEntry(start, filled[0].Activity);

            return filled;
        }

        static LlmException NoUsableEntry(TokenUsage usage)
        {
            return new LlmException(LlmFailureKind.UnusableAnswer, "AI の答えに、使える予定がありませんでした。", usage: usage);
        }
    }
}
