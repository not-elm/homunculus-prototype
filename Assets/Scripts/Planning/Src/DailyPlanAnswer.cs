using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Hmcs.Llm;
using Hmcs.Memory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Planning
{
    /// <summary>AI の答えから、1 日の計画を作る。</summary>
    internal static class DailyPlanAnswer
    {
        /// <summary>JSON の中の壊れた文字は、読むときにこの文字へ置き換わる。</summary>
        const char ReplacementCharacter = '\uFFFD';

        static readonly string[] TimeFormats = { "HH:mm", "H:mm" };

        /// <summary>答えの中の使える予定だけで、始まりから次の午前 4 時まで、隙間のない計画を作る。</summary>
        /// <param name="start">計画の始まり。分までにする。</param>
        /// <exception cref="LlmException">使える予定が 1 つもない。</exception>
        internal static DailyPlan ToPlan(LanguageModelAnswer answer, Guid personaId, DateTime start)
        {
            var date = DailyPlan.DateAt(start);
            var entries = FillFrom(start, ReadEntries(answer.Text, date));
            if (entries.Length == 0) throw NoUsableEntry(answer.Usage);

            return new DailyPlan(personaId, date, entries);
        }

        /// <summary>使える予定だけを、答えの順に読む。</summary>
        static IEnumerable<PlanEntry> ReadEntries(string json, DateTime date)
        {
            var items = ReadObject(json)?["entries"] as JArray ?? new JArray();
            return items.OfType<JObject>().Select(item => ReadEntry(item, date)).Where(entry => entry != null);
        }

        /// <summary>1 つの JSON のオブジェクトとして読む。読めなければ null。</summary>
        /// <remarks>
        /// 日付の形をした文も、文のまま残す。既定の読み方だと、日付に変えられて、元の文に戻らない。
        /// 読めなかった理由の例外には、答えの一部が入るので、外へ出さない。
        /// </remarks>
        static JObject ReadObject(string json)
        {
            try
            {
                using var reader = new JsonTextReader(new StringReader(json));
                reader.DateParseHandling = DateParseHandling.None;
                return JToken.ReadFrom(reader) as JObject;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>予定を 1 つ読む。使えなければ null。</summary>
        static PlanEntry ReadEntry(JObject item, DateTime date)
        {
            if (!TryReadTime(item["start_time"], out var timeOfDay)) return null;

            try
            {
                return new PlanEntry(ToDateTime(date, timeOfDay), ReadActivity(item["activity"]));
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        static bool TryReadTime(JToken token, out TimeSpan timeOfDay)
        {
            var canRead = DateTime.TryParseExact(
                ReadText(token), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time);
            timeOfDay = time.TimeOfDay;
            return canRead;
        }

        /// <summary>することの文を読む。文でないか、壊れた文字を含んでいれば null。</summary>
        static string ReadActivity(JToken token)
        {
            var activity = ReadText(token);
            return activity?.IndexOf(ReplacementCharacter) >= 0 ? null : activity;
        }

        static string ReadText(JToken token)
        {
            return token?.Type == JTokenType.String ? (string)token : null;
        }

        /// <summary>時と分だけの時刻に、計画の日付か、その次の日の日付を付ける。</summary>
        static DateTime ToDateTime(DateTime date, TimeSpan timeOfDay)
        {
            var time = date + timeOfDay;
            return DailyPlan.DateAt(time) == date ? time : time.AddDays(1);
        }

        /// <summary>予定を始まる時刻の順に並べ、始まりから隙間なく続くようにする。</summary>
        /// <remarks>
        /// 予定は次の予定まで続くので、始まりより前の予定は、最後の 1 つだけがまだ続いている。
        /// 始まる時刻を計画の始まりにそろえ、同じ時刻の予定のうち最後のものを残すと、その 1 つが残る。
        /// </remarks>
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
