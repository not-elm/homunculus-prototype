using System;
using System.Collections.Generic;
using System.Linq;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テストで使う記録を作る。</summary>
    internal static class ActivitySamples
    {
        /// <summary>行動の、ふつうの調子の記録を作る。渡した項目だけを置き換える。</summary>
        /// <param name="personaId">記録するキャラクターの ID。</param>
        /// <param name="time">起きた時刻。</param>
        /// <param name="summary">要約。</param>
        /// <param name="kind">種類の名前。</param>
        /// <param name="tone">調子。</param>
        /// <param name="note">補足。</param>
        /// <param name="details">詳しい中身。見出しと文の組。</param>
        internal static ActivityRecord Record(
            Guid personaId,
            DateTime time,
            string summary = "本を読む",
            string kind = ActivityKinds.Action,
            ActivityTone tone = ActivityTone.Normal,
            string note = "終えた・40 分",
            params (string Label, string Text)[] details)
        {
            return new ActivityRecord(
                personaId, time, kind, tone, summary, note,
                details.Select(detail => new ActivityDetail(detail.Label, detail.Text)).ToArray());
        }

        /// <summary>比べやすいように、記録を、値の組にする。詳しい中身は、1 つの文にまとめる。</summary>
        /// <param name="records">組にする記録。</param>
        internal static (Guid PersonaId, DateTime Time, string Kind, ActivityTone Tone, string Summary, string Note, string Details)[]
            ToTuples(IEnumerable<ActivityRecord> records)
        {
            return records
                .Select(record => (
                    record.PersonaId, record.Time, record.Kind, record.Tone, record.Summary, record.Note, ToText(record.Details)))
                .ToArray();
        }

        /// <summary>詳しい中身を、「見出し=文」を「|」でつないだ文にする。</summary>
        /// <param name="details">文にする詳しい中身。</param>
        internal static string ToText(IEnumerable<ActivityDetail> details)
        {
            return string.Join("|", details.Select(detail => $"{detail.Label}={detail.Text}"));
        }
    }
}
