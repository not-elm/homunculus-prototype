using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>ほかの保存先に頼みをそのまま渡し、選ぶ候補を読んだ回数と、最後に使った時刻を書いた頼みを数える保存先。</summary>
    internal sealed class CountingMemoryStore : IMemoryStore
    {
        readonly IMemoryStore inner;
        readonly List<long[]> lastUsedWrites = new List<long[]>();

        /// <summary>頼みを渡す保存先から作る。</summary>
        /// <param name="inner">頼みを渡す保存先。</param>
        internal CountingMemoryStore(IMemoryStore inner)
        {
            this.inner = inner;
        }

        /// <summary>選ぶ候補を読んだ回数。</summary>
        internal int RetrievableReads { get; private set; }

        /// <summary>最後に使った時刻を書いた頼み。1 回の頼みで渡された記憶の番号を、1 つの要素にする。頼まれた順に並ぶ。</summary>
        internal IReadOnlyList<long[]> LastUsedWrites => lastUsedWrites;

        /// <inheritdoc />
        public UniTask<MemoryRecord> AddAsync(MemoryRecord memory, CancellationToken cancellationToken)
        {
            return inner.AddAsync(memory, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<MemoryRecord> AddConversationAsync(MemoryRecord memory, CancellationToken cancellationToken)
        {
            return inner.AddConversationAsync(memory, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return inner.ReadAsync(personaId, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadUnfilledAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return inner.ReadUnfilledAsync(personaId, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask UpdateImportanceAndEmbeddingAsync(MemoryRecord memory, CancellationToken cancellationToken)
        {
            return inner.UpdateImportanceAndEmbeddingAsync(memory, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<NumberedUtterance>> ReadUnsummarizedUtterancesAsync(
            Guid personaId, CancellationToken cancellationToken)
        {
            return inner.ReadUnsummarizedUtterancesAsync(personaId, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask AddConversationEndsAsync(
            ChatUtterance reply, bool newConversationStarted, bool conversationEnded, CancellationToken cancellationToken)
        {
            return inner.AddConversationEndsAsync(reply, newConversationStarted, conversationEnded, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask EndOpenConversationAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return inner.EndOpenConversationAsync(personaId, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<ChatUtterance>> ReadSummarizedUtterancesAsync(
            MemoryRecord memory, CancellationToken cancellationToken)
        {
            return inner.ReadSummarizedUtterancesAsync(memory, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadRetrievableAsync(
            Guid personaId, string embeddingModelName, CancellationToken cancellationToken)
        {
            RetrievableReads++;
            return inner.ReadRetrievableAsync(personaId, embeddingModelName, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadEmbeddedByOtherModelsAsync(
            Guid personaId, string embeddingModelName, CancellationToken cancellationToken)
        {
            return inner.ReadEmbeddedByOtherModelsAsync(personaId, embeddingModelName, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask UpdateLastUsedAsync(
            IReadOnlyList<MemoryRecord> memories, DateTime lastUsed, CancellationToken cancellationToken)
        {
            lastUsedWrites.Add(memories.Select(memory => memory.Seq).ToArray());
            return inner.UpdateLastUsedAsync(memories, lastUsed, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadLatestAsync(Guid personaId, int count, CancellationToken cancellationToken)
        {
            return inner.ReadLatestAsync(personaId, count, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<long> ReadLastSeqAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return inner.ReadLastSeqAsync(personaId, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadReflectionsAsync(
            Guid personaId, long afterSeq, long upToSeq, int count, CancellationToken cancellationToken)
        {
            return inner.ReadReflectionsAsync(personaId, afterSeq, upToSeq, count, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<UnreflectedImportance> ReadUnreflectedAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return inner.ReadUnreflectedAsync(personaId, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<MemoryRecord> AddReflectionAsync(
            MemoryRecord reflection, IReadOnlyList<long> evidence, long countedUpTo, CancellationToken cancellationToken)
        {
            return inner.AddReflectionAsync(reflection, evidence, countedUpTo, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(MemoryRecord reflection, CancellationToken cancellationToken)
        {
            return inner.ReadEvidenceAsync(reflection, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask<RelationshipSummary> ReadRelationshipAsync(Guid personaId, CancellationToken cancellationToken)
        {
            return inner.ReadRelationshipAsync(personaId, cancellationToken);
        }

        /// <inheritdoc />
        public UniTask SaveRelationshipAsync(RelationshipSummary summary, CancellationToken cancellationToken)
        {
            return inner.SaveRelationshipAsync(summary, cancellationToken);
        }
    }
}
