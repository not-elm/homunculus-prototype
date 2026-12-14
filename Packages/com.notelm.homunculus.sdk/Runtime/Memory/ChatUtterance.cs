using System;

namespace Hmcs.Memory
{
    /// <summary>利用者とキャラクターのやり取りの中の、1 つの発言。作ったあとは変わらない。</summary>
    public sealed class ChatUtterance
    {
        /// <summary>値を確かめて、発言を作る。</summary>
        /// <param name="personaId">やり取りをしているキャラクターの ID。</param>
        /// <param name="speaker">話し手。</param>
        /// <param name="text">発言の文。空や空白だけにはできない。</param>
        /// <param name="time">発言の時刻。PC の現地の時刻で渡す。秒より細かい部分は切り捨てる。</param>
        /// <exception cref="ArgumentException">
        /// 値が決まりに合わない。<see cref="ArgumentException.ParamName"/> が、合わない項目を示す。
        /// </exception>
        public ChatUtterance(Guid personaId, ChatSpeaker speaker, string text, DateTime time)
        {
            PersonaId = RequireId(personaId, nameof(personaId));
            Speaker = RequireDefined(speaker, nameof(speaker));
            Text = StorableText.RequireFilled(text, nameof(text));
            Time = ToWholeSecond(time);
        }

        /// <summary>やり取りをしているキャラクターの ID。</summary>
        public Guid PersonaId { get; }

        /// <summary>話し手。</summary>
        public ChatSpeaker Speaker { get; }

        /// <summary>発言の文。空でも空白だけでもない。</summary>
        public string Text { get; }

        /// <summary>発言の時刻。PC の現地の時刻で、秒までである。<see cref="DateTime.Kind"/> はいつも <see cref="DateTimeKind.Unspecified"/> である。</summary>
        public DateTime Time { get; }

        static Guid RequireId(Guid value, string paramName)
        {
            return value != Guid.Empty ? value : throw new ArgumentException("ID が空です。", paramName);
        }

        static ChatSpeaker RequireDefined(ChatSpeaker value, string paramName)
        {
            return Enum.IsDefined(typeof(ChatSpeaker), value)
                ? value
                : throw new ArgumentOutOfRangeException(paramName, value, "決まっている話し手ではありません。");
        }

        static DateTime ToWholeSecond(DateTime value)
        {
            return new DateTime(value.Ticks - value.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Unspecified);
        }
    }
}
