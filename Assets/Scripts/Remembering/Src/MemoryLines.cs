using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Hmcs.Prompting;

namespace Hmcs.Remembering
{
    /// <summary>記憶を、AI への頼みに入れる行にする。</summary>
    public static class MemoryLines
    {
        /// <summary>記憶を、1 件ずつ「- 月/日 時:分 種類: 文」の行にして、渡した順につなぐ。</summary>
        /// <remarks>
        /// 時刻は、作った時刻である。種類は、始めた行動の記憶が「始めたこと」、会話の記憶が「会話」、
        /// 行動の間の考えと内省の記憶が「考えたこと」である。
        /// </remarks>
        /// <param name="memories">行にする記憶。</param>
        /// <returns>行をつないだ文。記憶がなければ空の文。</returns>
        public static string ToList(IEnumerable<MemoryRecord> memories)
        {
            if (memories == null) throw new ArgumentNullException(nameof(memories));

            return PromptText.ToList(memories.Select(ToLine));
        }

        /// <summary>記憶を、渡した順に 1 から番号を付けて、1 件ずつ「1. 月/日 時:分 種類: 文」の行にしてつなぐ。</summary>
        /// <remarks>時刻と種類は、<see cref="ToList"/> と同じである。</remarks>
        /// <param name="memories">行にする記憶。</param>
        /// <returns>行をつないだ文。記憶がなければ空の文。</returns>
        internal static string ToNumberedList(IReadOnlyList<MemoryRecord> memories)
        {
            if (memories == null) throw new ArgumentNullException(nameof(memories));

            return string.Join("\n", memories.Select((memory, index) => $"{index + 1}. {ToLine(memory)}"));
        }

        static string ToLine(MemoryRecord memory)
        {
            var time = memory.Created.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            return $"{time} {KindOf(memory)}: {memory.Text}";
        }

        static string KindOf(MemoryRecord memory)
        {
            return (memory.Kind, memory.Source) switch
            {
                (MemoryKind.Thought, _) => "考えたこと",
                (_, MemorySource.Action) => "始めたこと",
                (_, MemorySource.Conversation) => "会話",
                (_, MemorySource.Reflection) => "考えたこと",
                _ => throw new ArgumentOutOfRangeException(nameof(memory), memory.Source, null)
            };
        }
    }
}
