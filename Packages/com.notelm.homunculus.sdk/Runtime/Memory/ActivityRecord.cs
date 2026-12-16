using System;
using System.Collections.Generic;
using System.Linq;

namespace Hmcs.Memory
{
    /// <summary>キャラクターに起きたことの、1 つの記録。利用者に見せるために保存する。作ったあとは変わらない。</summary>
    /// <remarks>
    /// 種類は名前で持つので、記録するものが増えても、この型は変えない。
    /// 種類ごとに違う中身は、<see cref="Details"/> に、見出しと文の組として入れる。
    /// </remarks>
    public sealed class ActivityRecord
    {
        const int MaxKindLength = 32;

        /// <summary>値を確かめて、記録を作る。</summary>
        /// <param name="personaId">記録するキャラクターの ID。</param>
        /// <param name="time">起きた時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <param name="kind">
        /// 種類の名前。英小文字、数字、-、_ だけの 1〜32 文字で、英小文字で始める。<see cref="ActivityKinds"/> に、決まっている名前がある。
        /// </param>
        /// <param name="tone">調子。</param>
        /// <param name="summary">要約。空や空白だけにはできない。</param>
        /// <param name="note">補足。なければ、空の文か null を渡す。</param>
        /// <param name="details">詳しい中身。見出しと文の組を、出す順に並べる。なければ、空の並びか null を渡す。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public ActivityRecord(
            Guid personaId,
            DateTime time,
            string kind,
            ActivityTone tone,
            string summary,
            string note,
            IReadOnlyList<ActivityDetail> details)
        {
            PersonaId = RequireId(personaId, nameof(personaId));
            Time = RequireLocalTime(time, nameof(time));
            Kind = RequireKind(kind, nameof(kind));
            Tone = RequireDefined(tone, nameof(tone));
            Summary = StorableText.RequireFilled(summary, nameof(summary));
            Note = StorableText.Require(note ?? "", nameof(note));
            Details = RequireDetails(details ?? Array.Empty<ActivityDetail>(), nameof(details));
        }

        /// <summary>記録するキャラクターの ID。</summary>
        public Guid PersonaId { get; }

        /// <summary>起きた時刻。PC の現地の時刻で、秒までである。<see cref="DateTime.Kind"/> はいつも <see cref="DateTimeKind.Unspecified"/> である。</summary>
        public DateTime Time { get; }

        /// <summary>種類の名前。</summary>
        public string Kind { get; }

        /// <summary>調子。</summary>
        public ActivityTone Tone { get; }

        /// <summary>要約。空でも空白だけでもない。</summary>
        public string Summary { get; }

        /// <summary>補足。なければ空の文。null にはならない。</summary>
        public string Note { get; }

        /// <summary>詳しい中身。出す順に並ぶ。なければ空の並び。null にはならない。</summary>
        public IReadOnlyList<ActivityDetail> Details { get; }

        static Guid RequireId(Guid value, string paramName)
        {
            return value != Guid.Empty ? value : throw new ArgumentException("ID が空です。", paramName);
        }

        static DateTime RequireLocalTime(DateTime value, string paramName)
        {
            if (value.Kind == DateTimeKind.Utc) throw new ArgumentException("現地の時刻で渡してください。", paramName);

            return new DateTime(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
        }

        static string RequireKind(string value, string paramName)
        {
            if (value == null) throw new ArgumentNullException(paramName);
            if (IsKindName(value)) return value;

            throw new ArgumentException(
                $"種類の名前は、英小文字、数字、-、_ だけの 1〜{MaxKindLength} 文字で、英小文字で始めてください。", paramName);
        }

        static bool IsKindName(string value)
        {
            return value.Length >= 1
                && value.Length <= MaxKindLength
                && IsLowerLetter(value[0])
                && value.All(character => IsLowerLetter(character) || IsDigit(character) || character == '-' || character == '_');
        }

        static bool IsLowerLetter(char character)
        {
            return character >= 'a' && character <= 'z';
        }

        static bool IsDigit(char character)
        {
            return character >= '0' && character <= '9';
        }

        static ActivityTone RequireDefined(ActivityTone value, string paramName)
        {
            return Enum.IsDefined(typeof(ActivityTone), value)
                ? value
                : throw new ArgumentOutOfRangeException(paramName, value, "決まっている調子ではありません。");
        }

        static IReadOnlyList<ActivityDetail> RequireDetails(IReadOnlyList<ActivityDetail> details, string paramName)
        {
            if (details.Contains(null)) throw new ArgumentException("null の中身が混じっています。", paramName);

            return Array.AsReadOnly(details.ToArray());
        }
    }
}
