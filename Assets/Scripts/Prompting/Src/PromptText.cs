using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Memory;

namespace Hmcs.Prompting
{
    /// <summary>人物、日付、時刻を、AI への頼みに入れる文にする。</summary>
    public static class PromptText
    {
        const string Weekdays = "日月火水木金土";

        /// <summary>ペルソナの 8 つの項目を、1 行ずつの文にする。</summary>
        /// <param name="persona">文にするペルソナ。</param>
        public static string Describe(Persona persona)
        {
            return string.Join("\n", new[]
            {
                $"名前: {persona.Name}",
                $"年齢: {persona.Age?.ToString(CultureInfo.InvariantCulture) ?? "不詳"}",
                $"性別: {ToText(persona.Gender)}",
                $"一人称: {persona.FirstPerson}",
                $"先天的な特徴: {OrMissing(persona.InnateTraits)}",
                $"現在の特徴: {OrMissing(persona.CurrentTraits)}",
                $"ライフスタイル: {OrMissing(persona.Lifestyle)}",
                $"現在の目標: {OrMissing(persona.CurrentGoal)}"
            });
        }

        /// <summary>項目を、1 行ずつの箇条書きにする。</summary>
        /// <param name="items">箇条書きにする項目。</param>
        public static string ToList(IEnumerable<string> items)
        {
            return string.Join("\n", items.Select(item => "- " + item));
        }

        /// <summary>日付と曜日を文にする。PC の言語の設定で、暦や曜日の書き方が変わらないようにする。</summary>
        /// <param name="date">文にする日付。</param>
        public static string ToDateText(DateTime date)
        {
            return date.ToString("yyyy年M月d日", CultureInfo.InvariantCulture) + $"（{Weekdays[(int)date.DayOfWeek]}曜日）";
        }

        /// <summary>時刻を文にする。計画の日付の次の日なら、そう分かるように書く。</summary>
        /// <param name="time">文にする時刻。</param>
        /// <param name="planDate">計画の日付。</param>
        public static string ToClockText(DateTime time, DateTime planDate)
        {
            var clock = time.ToString("HH:mm", CultureInfo.InvariantCulture);
            return time.Date == planDate ? clock : "次の日の " + clock;
        }

        static string OrMissing(string text)
        {
            return string.IsNullOrWhiteSpace(text) ? "指定なし" : text;
        }

        static string ToText(PersonaGender gender)
        {
            return gender switch
            {
                PersonaGender.Male => "男性",
                PersonaGender.Female => "女性",
                PersonaGender.Neither => "どちらでもない",
                PersonaGender.Unknown => "不明",
                _ => throw new ArgumentOutOfRangeException(nameof(gender), gender, null)
            };
        }
    }
}
