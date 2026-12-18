using System;
using System.Globalization;
using System.IO;
using Hmcs.Remembering;
using SQLite;

namespace Hmcs.Memory.Sqlite
{
    /// <summary>
    /// chat_utterances 表の 1 行から、ペルソナの ID を除いたもの。どのプロパティにも <see cref="ColumnAttribute"/> を付ける。
    /// 付けないと、ビルドのときに、使われていないコードとして削られることがある。
    /// </summary>
    internal sealed class ChatUtteranceRow
    {
        const string TimeFormat = "yyyy-MM-dd'T'HH:mm:ss";

        /// <summary>足した順の番号。読まなかったときは 0。</summary>
        [Column("seq")]
        public long Seq { get; set; }

        /// <summary>話し手。</summary>
        [Column("speaker")]
        public string Speaker { get; set; }

        /// <summary>発言の時刻。</summary>
        [Column("time")]
        public string Time { get; set; }

        /// <summary>発言の文。</summary>
        [Column("text")]
        public string Text { get; set; }

        /// <summary>この発言で会話が区切られているか。区切りも読んだ行のときだけ、意味を持つ。</summary>
        [Column("ends_conversation")]
        public bool EndsConversation { get; set; }

        /// <summary>話し手を、表に入れる文字列にする。</summary>
        /// <param name="speaker">文字列にする話し手。</param>
        internal static string ToText(ChatSpeaker speaker)
        {
            return speaker switch
            {
                ChatSpeaker.User => "user",
                ChatSpeaker.Character => "character",
                _ => throw new ArgumentOutOfRangeException(nameof(speaker), speaker, null)
            };
        }

        /// <summary>時刻を、表に入れる文字列にする。</summary>
        /// <param name="time">文字列にする時刻。</param>
        internal static string ToTimeText(DateTime time)
        {
            return time.ToString(TimeFormat, CultureInfo.InvariantCulture);
        }

        /// <summary>この行を発言にする。</summary>
        /// <param name="personaId">やり取りをしているキャラクターの ID。</param>
        /// <exception cref="IOException">値が発言の決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal ChatUtterance ToUtterance(Guid personaId)
        {
            try
            {
                var time = DateTime.ParseExact(Time, TimeFormat, CultureInfo.InvariantCulture);
                return new ChatUtterance(personaId, ParseSpeaker(Speaker), Text, time);
            }
            catch (Exception error) when (error is ArgumentException or FormatException)
            {
                throw new IOException($"保存されている発言を読めませんでした: {error.Message}", error);
            }
        }

        /// <summary>この行を、番号と区切りの付いた発言にする。seq と ends_conversation の列も読んだ行にだけ使う。</summary>
        /// <param name="personaId">やり取りをしているキャラクターの ID。</param>
        /// <exception cref="IOException">値が発言の決まりに合わない。ほかのツールで書き換えられたときに起きる。</exception>
        internal NumberedUtterance ToNumberedUtterance(Guid personaId)
        {
            var utterance = ToUtterance(personaId);
            return Seq >= 1
                ? new NumberedUtterance(Seq, utterance, EndsConversation)
                : throw new IOException($"保存されている発言の番号 {Seq} が正しくありません。");
        }

        static ChatSpeaker ParseSpeaker(string text)
        {
            return text switch
            {
                "user" => ChatSpeaker.User,
                "character" => ChatSpeaker.Character,
                _ => throw new FormatException($"話し手 '{text}' は、決まっている値ではありません。")
            };
        }
    }
}
