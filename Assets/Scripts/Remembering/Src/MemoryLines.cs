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
        /// <remarks>時刻は、作った時刻である。種類は、行動の記憶が「始めたこと」、会話の記憶が「会話」である。</remarks>
        /// <param name="memories">行にする記憶。</param>
        /// <returns>行をつないだ文。記憶がなければ空の文。</returns>
        public static string ToList(IEnumerable<MemoryRecord> memories)
        {
            if (memories == null) throw new ArgumentNullException(nameof(memories));

            return PromptText.ToList(memories.Select(ToLine));
        }

        static string ToLine(MemoryRecord memory)
        {
            var time = memory.Created.ToString("MM/dd HH:mm", CultureInfo.InvariantCulture);
            return $"{time} {KindOf(memory.Source)}: {memory.Text}";
        }

        static string KindOf(MemorySource source)
        {
            return source switch
            {
                MemorySource.Action => "始めたこと",
                MemorySource.Conversation => "会話",
                _ => throw new ArgumentOutOfRangeException(nameof(source), source, null)
            };
        }
    }
}
