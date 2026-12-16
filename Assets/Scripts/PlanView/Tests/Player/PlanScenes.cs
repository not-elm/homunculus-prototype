using System;
using System.Linq;
using Hmcs.Memory;

namespace Hmcs.PlanView.Tests.Player
{
    /// <summary>テストで使う、12 月 13 日の計画、行動、記録を作る。</summary>
    internal static class PlanScenes
    {
        static readonly Guid PersonaId = new Guid("4f0c0a52-1c59-4a39-9c5e-3d5b7a3f6f11");

        /// <summary>12 月の、指定した日と時刻を返す。</summary>
        /// <param name="day">12 月の日。</param>
        /// <param name="hour">時。</param>
        /// <param name="minute">分。</param>
        internal static DateTime At(int day, int hour, int minute = 0)
        {
            return new DateTime(2026, 12, day, hour, minute, 0);
        }

        /// <summary>計画を作る。</summary>
        /// <param name="entries">始まる時刻と、することの文の組。早い順に並べる。</param>
        internal static DailyPlan Plan(params (DateTime Start, string Activity)[] entries)
        {
            return PlanOn(13, entries);
        }

        /// <summary>12 月の、指定した日の計画を作る。</summary>
        /// <param name="day">計画の日付の日。</param>
        /// <param name="entries">始まる時刻と、することの文の組。早い順に並べる。</param>
        internal static DailyPlan PlanOn(int day, params (DateTime Start, string Activity)[] entries)
        {
            return new DailyPlan(
                PersonaId, At(day, 0), entries.Select(entry => new PlanEntry(entry.Start, entry.Activity)).ToArray());
        }

        /// <summary>9 時「本を読む」、12 時「昼食にパスタを作る」、15 時「散歩する」の計画を作る。呼ぶたびに、新しいインスタンスを返す。</summary>
        internal static DailyPlan ThreeEntries()
        {
            return Plan((At(13, 9), "本を読む"), (At(13, 12), "昼食にパスタを作る"), (At(13, 15), "散歩する"));
        }

        /// <summary>1 時間おきの予定を並べた計画を作る。最初の予定は、4 時に始まる。</summary>
        /// <param name="count">予定の数。20 まで。</param>
        internal static DailyPlan Hourly(int count)
        {
            return Plan(Enumerable.Range(0, count).Select(index => (At(13, 4 + index), $"予定 {index + 1}")).ToArray());
        }

        /// <summary>12 時の予定を分けた、5 つの行動を作る。3 つ目が、13 時 10 分から 13 時 40 分までの「ソースを煮詰める」である。</summary>
        internal static PlanStep[] LunchSteps()
        {
            return Steps(
                At(13, 15),
                (At(13, 12), "材料を切る"),
                (At(13, 12, 25), "パスタをゆでる"),
                (At(13, 13, 10), "ソースを煮詰める"),
                (At(13, 13, 40), "盛り付けて食べる"),
                (At(13, 14, 30), "皿を洗う"));
        }

        /// <summary>行動の並びを作る。行動は、次の行動が始まる時刻まで続く。</summary>
        /// <param name="end">最後の行動が終わる時刻。</param>
        /// <param name="steps">始まる時刻と、することの文の組。早い順に並べる。</param>
        internal static PlanStep[] Steps(DateTime end, params (DateTime Start, string Detail)[] steps)
        {
            return steps
                .Select((step, index) =>
                    new PlanStep(step.Start, index + 1 < steps.Length ? steps[index + 1].Start : end, step.Detail))
                .ToArray();
        }

        /// <summary>記録を作る。</summary>
        /// <param name="time">起きた時刻。</param>
        /// <param name="summary">要約。</param>
        /// <param name="note">補足。</param>
        /// <param name="tone">調子。</param>
        /// <param name="details">詳しい中身。見出しと文の組。</param>
        internal static ActivityRecord Record(
            DateTime time,
            string summary,
            string note = "",
            ActivityTone tone = ActivityTone.Normal,
            params (string Label, string Text)[] details)
        {
            var kind = details.Length > 0 ? ActivityKinds.Plan : ActivityKinds.Action;
            return new ActivityRecord(
                PersonaId, time, kind, tone, summary, note,
                details.Select(detail => new ActivityDetail(detail.Label, detail.Text)).ToArray());
        }

        /// <summary>
        /// 8 時 52 分の「今日の計画を作った」、9 時の「開始: ご飯を食べる」、9 時 40 分の「終了: ご飯を食べる」、
        /// 12 時 45 分の「計画を作り直した」の記録を作る。
        /// </summary>
        internal static ActivityRecord[] MorningRecords()
        {
            return new[]
            {
                Record(At(13, 8, 52), "今日の計画を作った", "予定 3 件"),
                Record(At(13, 9), "開始: ご飯を食べる"),
                Record(At(13, 9, 40), "終了: ご飯を食べる", "終えた・40 分"),
                Record(
                    At(13, 12, 45), "計画を作り直した", "会話から・残り 2 件 → 2 件", ActivityTone.Normal,
                    ("", "16 時に一緒に絵を描く約束をした"), ("15:00", "近所を散歩する"), ("16:00", "一緒に絵を描く"))
            };
        }

        /// <summary>13 時 10 分の「開始: ご飯を食べる」の記録を作る。呼ぶたびに、新しいインスタンスを返す。</summary>
        internal static ActivityRecord LunchStart()
        {
            return Record(At(13, 13, 10), "開始: ご飯を食べる");
        }

        /// <summary>5 分おきの、行動の記録を並べる。最初の記録は、9 時である。</summary>
        /// <param name="count">記録の数。</param>
        internal static ActivityRecord[] ManyRecords(int count)
        {
            return Enumerable.Range(0, count)
                .Select(index => Record(At(13, 9).AddMinutes(5 * index), $"行動 {index + 1}", "終えた・5 分"))
                .ToArray();
        }
    }
}
