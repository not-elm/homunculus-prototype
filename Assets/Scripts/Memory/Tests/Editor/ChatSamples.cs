using System;
using System.Collections.Generic;
using System.Linq;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テストで使う、2026 年 12 月の発言を作る。</summary>
    internal static class ChatSamples
    {
        /// <summary>利用者の発言を作る。</summary>
        internal static ChatUtterance User(Guid personaId, string text, DateTime time)
        {
            return new ChatUtterance(personaId, ChatSpeaker.User, text, time);
        }

        /// <summary>キャラクターの発言を作る。</summary>
        internal static ChatUtterance Character(Guid personaId, string text, DateTime time)
        {
            return new ChatUtterance(personaId, ChatSpeaker.Character, text, time);
        }

        /// <summary>12 月の、指定した日と時刻を、秒まで指定して返す。</summary>
        internal static DateTime AtSecond(int day, int hour, int minute, int second)
        {
            return new DateTime(2026, 12, day, hour, minute, second);
        }

        /// <summary>比べやすいように、発言を、キャラクター、話し手、文、時刻の組にする。</summary>
        internal static (Guid PersonaId, ChatSpeaker Speaker, string Text, DateTime Time)[] ToTuples(
            IEnumerable<ChatUtterance> utterances)
        {
            return utterances
                .Select(utterance => (utterance.PersonaId, utterance.Speaker, utterance.Text, utterance.Time))
                .ToArray();
        }
    }
}
