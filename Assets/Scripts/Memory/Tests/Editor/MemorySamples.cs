using System;
using System.Collections.Generic;
using System.Linq;
using Hmcs.Remembering;

namespace Hmcs.Memory.Tests.Editor
{
    /// <summary>テストで使う記憶を作る。</summary>
    internal static class MemorySamples
    {
        /// <summary>行動の観察を作る。重要度と埋め込みは付けない。</summary>
        /// <param name="personaId">どのキャラクターの記憶か。</param>
        /// <param name="created">作った時刻。</param>
        /// <param name="text">記憶の文。</param>
        internal static MemoryRecord Observation(Guid personaId, DateTime created, string text = "星座の本を開く")
        {
            return new MemoryRecord(personaId, MemoryKind.Observation, MemorySource.Action, text, created);
        }

        /// <summary>会話の観察を作る。重要度と埋め込みは付けない。</summary>
        /// <param name="personaId">どのキャラクターの記憶か。</param>
        /// <param name="created">作った時刻。</param>
        /// <param name="first">まとめた最初の発言の番号。</param>
        /// <param name="last">まとめた最後の発言の番号。</param>
        /// <param name="text">記憶の文。</param>
        internal static MemoryRecord Conversation(
            Guid personaId, DateTime created, long first, long last, string text = "利用者と星の話をした。")
        {
            return new MemoryRecord(
                personaId, MemoryKind.Observation, MemorySource.Conversation, text, created, new UtteranceRange(first, last));
        }

        /// <summary>比べやすいように、記憶を、値の組にする。埋め込みは、数値をつないだ文と、モデルの名前にする。</summary>
        /// <param name="memories">組にする記憶。</param>
        internal static
            (Guid PersonaId, MemoryKind Kind, MemorySource Source, string Text, DateTime Created, DateTime LastUsed,
            int? Importance, string Embedding, string Utterances)[] ToTuples(IEnumerable<MemoryRecord> memories)
        {
            return memories
                .Select(memory => (
                    memory.PersonaId, memory.Kind, memory.Source, memory.Text, memory.Created, memory.LastUsed,
                    memory.Importance, Describe(memory.Embedding), Describe(memory.Utterances)))
                .ToArray();
        }

        static string Describe(MemoryEmbedding embedding)
        {
            return embedding == null ? null : $"{embedding.ModelName}:{string.Join(",", embedding.Vector.Select(value => value.ToString("R")))}";
        }

        static string Describe(UtteranceRange range)
        {
            return range == null ? null : $"{range.First}-{range.Last}";
        }
    }
}
