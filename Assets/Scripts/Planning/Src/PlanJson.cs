using System;
using System.Globalization;
using System.IO;
using Hmcs.Memory;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hmcs.Planning
{
    /// <summary>AI の JSON の答えから、時刻と文を読む。</summary>
    internal static class PlanJson
    {
        /// <summary>JSON の中の壊れた文字は、読むときにこの文字へ置き換わる。</summary>
        const char ReplacementCharacter = '�';

        static readonly string[] TimeFormats = { "HH:mm", "H:mm" };

        /// <summary>1 つの JSON のオブジェクトとして読む。読めなければ null。</summary>
        /// <remarks>
        /// 日付の形をした文も、文のまま残す。既定の読み方だと、日付に変えられて、元の文に戻らない。
        /// 読めなかった理由の例外には、答えの一部が入るので、外へ出さない。
        /// </remarks>
        /// <param name="json">読む JSON の文。</param>
        internal static JObject ReadObject(string json)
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

        /// <summary>時と分だけの時刻を読み、計画の日付か、その次の日の日付を付ける。</summary>
        /// <param name="token">時刻が入っているはずの値。なければ null。</param>
        /// <param name="date">計画の日付。</param>
        /// <param name="time">日付を付けた時刻。読めなかったときは使わない。</param>
        /// <returns>24 時間表記の時と分として読めたら true。</returns>
        internal static bool TryReadTime(JToken token, DateTime date, out DateTime time)
        {
            var canRead = DateTime.TryParseExact(
                ReadText(token), TimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock);
            time = ToDateTime(date, clock.TimeOfDay);
            return canRead;
        }

        /// <summary>文を読む。文でないか、壊れた文字を含んでいれば null。</summary>
        /// <param name="token">文が入っているはずの値。なければ null。</param>
        internal static string ReadCleanText(JToken token)
        {
            var text = ReadText(token);
            return text?.IndexOf(ReplacementCharacter) >= 0 ? null : text;
        }

        static string ReadText(JToken token)
        {
            return token?.Type == JTokenType.String ? (string)token : null;
        }

        /// <summary>時と分だけの時刻に、計画の日付か、その次の日の日付を付ける。</summary>
        /// <param name="date">計画の日付。</param>
        /// <param name="timeOfDay">時と分だけの時刻。</param>
        static DateTime ToDateTime(DateTime date, TimeSpan timeOfDay)
        {
            var time = date + timeOfDay;
            return DailyPlan.DateAt(time) == date ? time : time.AddDays(1);
        }
    }
}
