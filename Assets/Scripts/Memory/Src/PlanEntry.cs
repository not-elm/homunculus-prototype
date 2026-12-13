using System;

namespace Hmcs.Memory
{
    /// <summary>計画の中の、1 つの予定。終わりの時刻は持たず、次の予定が始まるまで続く。作ったあとは変わらない。</summary>
    public sealed class PlanEntry
    {
        /// <summary>値を確かめて、予定を作る。</summary>
        /// <param name="start">始まる時刻。PC の現地の時刻を、分までで渡す。</param>
        /// <param name="activity">することの文。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public PlanEntry(DateTime start, string activity)
        {
            Start = RequireWholeMinute(start, nameof(start));
            Activity = StorableText.RequireFilled(activity, nameof(activity));
        }

        /// <summary>始まる時刻。PC の現地の時刻で、<see cref="DateTime.Kind"/> はいつも <see cref="DateTimeKind.Unspecified"/> である。</summary>
        public DateTime Start { get; }

        /// <summary>することの文。</summary>
        public string Activity { get; }

        static DateTime RequireWholeMinute(DateTime value, string paramName)
        {
            return value.Ticks % TimeSpan.TicksPerMinute == 0
                ? DateTime.SpecifyKind(value, DateTimeKind.Unspecified)
                : throw new ArgumentException("時刻は分までにします。", paramName);
        }
    }
}
