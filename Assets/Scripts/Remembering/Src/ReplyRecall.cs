using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>1 人のキャラクターの返事のために、関係のまとめと直前の発言を問いにして、記憶を選ぶ。</summary>
    /// <remarks>どのメンバーもメインスレッドから呼ぶ。</remarks>
    public sealed class ReplyRecall : IReplyRecall
    {
        const string Purpose = "返事";

        /// <summary>利用者の発言の、話し手として書く名前。</summary>
        const string UserLabel = "利用者";

        readonly QueryRecall queryRecall;
        readonly RelationshipKeeper relationship;

        /// <summary>問いの埋め込みを頼むモデル、選ぶ部品、関係のまとめを持つ部品から作る。どれも閉じない。</summary>
        /// <param name="embedder">問いの埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">記憶を選ぶ部品。</param>
        /// <param name="relationship">関係のまとめを持つ部品。記憶を選ぶキャラクターも、この部品のものにする。</param>
        public ReplyRecall(IEmbeddingModel embedder, MemoryRetriever retriever, RelationshipKeeper relationship)
        {
            queryRecall = new QueryRecall(embedder, retriever);
            this.relationship = relationship ?? throw new ArgumentNullException(nameof(relationship));
        }

        /// <inheritdoc />
        public async UniTask<IReadOnlyList<MemoryRecord>> RecallAsync(
            Persona persona, IReadOnlyList<ChatUtterance> recent, CancellationToken cancellationToken)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (recent == null) throw new ArgumentNullException(nameof(recent));

            cancellationToken.ThrowIfCancellationRequested();
            if (persona.Id != relationship.Persona.Id || recent.Count == 0) return Array.Empty<MemoryRecord>();

            return await queryRecall.SelectAsync(persona.Id, CreateQueries(persona, recent), Purpose, cancellationToken);
        }

        /// <summary>関係のまとめ（あれば）と、直前の発言を 1 行ずつ書いた文を、問いにする。</summary>
        /// <param name="persona">返事をするペルソナ。キャラクターの発言の、話し手として書く名前に使う。</param>
        /// <param name="recent">直前の発言。</param>
        string[] CreateQueries(Persona persona, IReadOnlyList<ChatUtterance> recent)
        {
            var lines = recent.Select(utterance =>
                $"{(utterance.Speaker == ChatSpeaker.User ? UserLabel : persona.Name)}: {utterance.Text}");
            var conversation = string.Join("\n", lines);
            var summary = relationship.Summary?.Text;
            return summary == null ? new[] { conversation } : new[] { summary, conversation };
        }
    }
}
