using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// activity_records 表の 1 行から、ペルソナの ID を除いたもの。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class ActivityRecordRow
    {
        /// <summary>chat_utterances 表の時刻と同じ書き方。文字の順が、時刻の順になる。</summary>
        const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

        /// <summary>足した順の番号。</summary>
        [Column("seq")]
        public long Seq { get; set; }

        /// <summary>起きた時刻。</summary>
        [Column("time")]
        public string Time { get; set; }

        /// <summary>種類の名前。</summary>
        [Column("kind")]
        public string Kind { get; set; }

        /// <summary>調子。</summary>
        [Column("tone")]
        public string Tone { get; set; }

        /// <summary>要約。</summary>
        [Column("summary")]
        public string Summary { get; set; }

        /// <summary>補足。</summary>
        [Column("note")]
        public string Note { get; set; }

        /// <summary>調子を、表に入れる文字列にする。</summary>
        /// <param name="tone">文字列にする調子。</param>
        internal static string ToText(ActivityTone tone)
        {
            return tone switch
            {
                ActivityTone.Normal => "normal",
                ActivityTone.Quiet => "quiet",
                ActivityTone.Failed => "failed",
                _ => throw new ArgumentOutOfRangeException(nameof(tone), tone, null)
            };
        }

        /// <summary>時刻を、表に入れる文字列にする。</summary>
        /// <param name="time">文字列にする時刻。</param>
        internal static string ToTimeText(DateTime time)
        {
            return time.ToString(TimeFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>この行と、その詳しい中身の行から、記録を作る。</summary>
        /// <param name="personaId">記録するキャラクターの ID。</param>
        /// <param name="details">この記録の詳しい中身の行。出す順に並べる。</param>
        /// <exception cref="IOException">値が記録の決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal ActivityRecord ToRecord(Guid personaId, IEnumerable<ActivityDetailRow> details)
        {
            try
            {
                var time = DateTime.ParseExact(Time, TimeFormat, CultureInfo.InvariantCulture);
                var pairs = new List<ActivityDetail>();
                foreach (var detail in details) pairs.Add(new ActivityDetail(detail.Label, detail.Text));

                return new ActivityRecord(personaId, time, Kind, ParseTone(Tone), Summary, Note, pairs);
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new IOException($"保存されている記録を読めませんでした: {error.Message}", error);
            }
        }

        static ActivityTone ParseTone(string text)
        {
            return text switch
            {
                "normal" => ActivityTone.Normal,
                "quiet" => ActivityTone.Quiet,
                "failed" => ActivityTone.Failed,
                _ => throw new FormatException($"調子 '{text}' は、決まっている値ではありません。")
            };
        }
    }
}
