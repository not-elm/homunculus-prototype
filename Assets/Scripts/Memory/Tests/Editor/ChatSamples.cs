using System;
using System.Collections.Generic;
using System.Linq;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テストで使う、2026 年 12 月の発言を作る。</summary>
    internal static class ChatSamples
    {
        /// <summary>利用者の発言を作る。</summary>
        /// <param name="personaId">やり取りをしているキャラクターの ID。</param>
        /// <param name="text">発言の文。</param>
        /// <param name="time">発言の時刻。</param>
        internal static ChatUtterance User(Guid personaId, string text, DateTime time)
        {
            return new ChatUtterance(personaId, ChatSpeaker.User, text, time);
        }

        /// <summary>キャラクターの発言を作る。</summary>
        /// <param name="personaId">やり取りをしているキャラクターの ID。</param>
        /// <param name="text">発言の文。</param>
        /// <param name="time">発言の時刻。</param>
        internal static ChatUtterance Character(Guid personaId, string text, DateTime time)
        {
            return new ChatUtterance(personaId, ChatSpeaker.Character, text, time);
        }

        /// <summary>12 月の、指定した日と時刻を、秒まで指定して返す。</summary>
        /// <param name="day">12 月の日。</param>
        /// <param name="hour">時。</param>
        /// <param name="minute">分。</param>
        /// <param name="second">秒。</param>
        internal static DateTime AtSecond(int day, int hour, int minute, int second)
        {
            return new DateTime(2026, 12, day, hour, minute, second);
        }

        /// <summary>比べやすいように、発言を、キャラクター、話し手、文、時刻の組にする。</summary>
        /// <param name="utterances">組にする発言。</param>
        internal static (Guid PersonaId, ChatSpeaker Speaker, string Text, DateTime Time)[] ToTuples(
            IEnumerable<ChatUtterance> utterances)
        {
            return utterances
                .Select(utterance => (utterance.PersonaId, utterance.Speaker, utterance.Text, utterance.Time))
                .ToArray();
        }
    }
}
