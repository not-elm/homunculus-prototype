using System;
using System.Collections.Generic;
using System.Linq;

namespace Hmcs.Memory
{
    /// <summary>キャラクター 1 体の、1 日の大まかな計画。作ったあとは変わらない。</summary>
    /// <remarks>1 日は、PC の現地の時刻で、午前 4 時に始まり、次の午前 4 時に終わる。</remarks>
    public sealed class DailyPlan
    {
        /// <summary>1 日が始まる時刻。</summary>
        static readonly TimeSpan DayStart = TimeSpan.FromHours(4);

        /// <summary>値を確かめて、計画を作る。</summary>
        /// <param name="personaId">計画を立てたペルソナの ID。</param>
        /// <param name="date">1 日が始まる日の日付。時刻は含めない。</param>
        /// <param name="entries">予定。1 つ以上を、始まる時刻の早い順に並べる。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public DailyPlan(Guid personaId, DateTime date, IReadOnlyList<PlanEntry> entries)
        {
            PersonaId = RequireId(personaId, nameof(personaId));
            Date = RequireDate(date, nameof(date));
            Entries = RequireEntries(entries, nameof(entries));
        }

        /// <summary>計画を立てたペルソナの ID。</summary>
        public Guid PersonaId { get; }

        /// <summary>1 日が始まる日の日付。</summary>
        public DateTime Date { get; }

        /// <summary>計画の終わり。最後の予定はここまで続き、ここから次の日の計画になる。</summary>
        public DateTime End => EndOf(Date);

        /// <summary>予定。始まる時刻の早い順に並び、どれも次の予定が始まるまで続く。</summary>
        public IReadOnlyList<PlanEntry> Entries { get; }

        /// <summary>その時刻が、どの日付の 1 日に入るかを返す。午前 4 時より前は、前の日に入る。</summary>
        /// <param name="localTime">PC の現地の時刻。</param>
        public static DateTime DateAt(DateTime localTime)
        {
            return DateTime.SpecifyKind((localTime - DayStart).Date, DateTimeKind.Unspecified);
        }

        /// <summary>その日付の 1 日が終わる時刻、つまり次の日の午前 4 時を返す。</summary>
        /// <param name="date">1 日が始まる日の日付。</param>
        public static DateTime EndOf(DateTime date)
        {
            return date.AddDays(1) + DayStart;
        }

        static Guid RequireId(Guid value, string paramName)
        {
            return value != Guid.Empty ? value : throw new ArgumentException("ID が空です。", paramName);
        }

        static DateTime RequireDate(DateTime value, string paramName)
        {
            return value.TimeOfDay == TimeSpan.Zero
                ? DateTime.SpecifyKind(value, DateTimeKind.Unspecified)
                : throw new ArgumentException("日付に時刻を含めないでください。", paramName);
        }

        IReadOnlyList<PlanEntry> RequireEntries(IReadOnlyList<PlanEntry> entries, string paramName)
        {
            if (entries == null) throw new ArgumentNullException(paramName);
            if (entries.Count == 0) throw new ArgumentException("予定が 1 つ以上要ります。", paramName);
            if (entries.Contains(null)) throw new ArgumentException("null の予定が混じっています。", paramName);
            if (!AreInOrder(entries)) throw new ArgumentException("予定は、始まる時刻の早い順に、重ねずに並べてください。", paramName);
            if (!AreWithinDay(entries)) throw new ArgumentException("この日の外に始まる予定があります。", paramName);

            return Array.AsReadOnly(entries.ToArray());
        }

        static bool AreInOrder(IReadOnlyList<PlanEntry> entries)
        {
            return entries.Zip(entries.Skip(1), (entry, next) => entry.Start < next.Start).All(isInOrder => isInOrder);
        }

        bool AreWithinDay(IReadOnlyList<PlanEntry> entries)
        {
            return entries.All(entry => Date + DayStart <= entry.Start && entry.Start < End);
        }
    }
}
