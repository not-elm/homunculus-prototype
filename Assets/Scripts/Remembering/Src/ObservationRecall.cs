using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>1 人のキャラクターの反応の判断のために、関係のまとめと、判断する観察を問いにして、記憶を選ぶ。</summary>
    /// <remarks>どのメンバーもメインスレッドから呼ぶ。</remarks>
    public sealed class ObservationRecall : IObservationRecall
    {
        const string Purpose = "反応の判断";

        readonly QueryRecall recall;
        readonly RelationshipKeeper relationship;

        /// <summary>問いの埋め込みを頼むモデル、選ぶ部品、関係のまとめを持つ部品から作る。どれも閉じない。</summary>
        /// <param name="embedder">問いの埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">記憶を選ぶ部品。</param>
        /// <param name="relationship">関係のまとめを持つ部品。記憶を選ぶキャラクターも、この部品のものにする。</param>
        public ObservationRecall(IEmbeddingModel embedder, MemoryRetriever retriever, RelationshipKeeper relationship)
        {
            recall = new QueryRecall(embedder, retriever);
            this.relationship = relationship ?? throw new ArgumentNullException(nameof(relationship));
        }

        /// <inheritdoc />
        public async UniTask<IReadOnlyList<MemoryRecord>> RecallAsync(
            Persona persona, IReadOnlyList<MemoryRecord> observations, CancellationToken cancellationToken)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (observations == null) throw new ArgumentNullException(nameof(observations));

            cancellationToken.ThrowIfCancellationRequested();
            if (persona.Id != relationship.Persona.Id || observations.Count == 0) return Array.Empty<MemoryRecord>();

            var selected = await recall.SelectAsync(persona.Id, CreateQueries(observations), Purpose, cancellationToken);
            var judged = observations.Select(observation => observation.Seq).ToHashSet();
            return selected.Where(memory => !judged.Contains(memory.Seq)).ToArray();
        }

        /// <summary>関係のまとめ（あれば）と、観察を 1 行ずつ書いた文を、問いにする。</summary>
        /// <param name="observations">判断する観察。</param>
        string[] CreateQueries(IReadOnlyList<MemoryRecord> observations)
        {
            var observed = string.Join("\n", observations.Select(observation => observation.Text));
            var summary = relationship.Summary?.Text;
            return summary == null ? new[] { observed } : new[] { summary, observed };
        }
    }
}
