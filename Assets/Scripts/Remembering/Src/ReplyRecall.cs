using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Hmcs.Memory;
using Debug = UnityEngine.Debug;

namespace Hmcs.Remembering
{
    /// <summary>1 人のキャラクターの返事のために、関係のまとめと直前の発言を問いにして、記憶を選ぶ。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。2 つの問いは、1 回の頼みで埋め込みにし、問いごとに 15 件を選ぶ。
    /// 失敗しても頼み直さない。開発用のログに、失敗の種類までを出す。
    /// </remarks>
    public sealed class ReplyRecall : IReplyRecall
    {
        const string LogPrefix = "[Memory]";

        /// <summary>問いごとに選ぶ、記憶の件数。</summary>
        const int CountPerQuery = 15;

        /// <summary>利用者の発言の、話し手として書く名前。</summary>
        const string UserLabel = "利用者";

        readonly IEmbeddingModel embedder;
        readonly MemoryRetriever retriever;
        readonly RelationshipKeeper relationship;

        /// <summary>問いの埋め込みを頼むモデル、選ぶ部品、関係のまとめを持つ部品から作る。どれも閉じない。</summary>
        /// <param name="embedder">問いの埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">記憶を選ぶ部品。</param>
        /// <param name="relationship">関係のまとめを持つ部品。記憶を選ぶキャラクターも、この部品のものにする。</param>
        public ReplyRecall(IEmbeddingModel embedder, MemoryRetriever retriever, RelationshipKeeper relationship)
        {
            this.embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
            this.retriever = retriever ?? throw new ArgumentNullException(nameof(retriever));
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

            MemorySelection selection = null;
            var recalled = await Attempts.TryAsync(
                async () => selection = await SelectAsync(persona, recent, cancellationToken), "返事のための記憶を選べなかった",
                cancellationToken);
            return recalled ? selection.Memories : Array.Empty<MemoryRecord>();
        }

        /// <summary>問いを作って埋め込みにし、記憶を選ぶ。かかった時間と数を、開発用のログに出す。</summary>
        /// <param name="persona">返事をするペルソナ。</param>
        /// <param name="recent">直前の発言。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask<MemorySelection> SelectAsync(
            Persona persona, IReadOnlyList<ChatUtterance> recent, CancellationToken cancellationToken)
        {
            var queries = CreateQueries(persona, recent);
            var watch = Stopwatch.StartNew();
            var embedded = await embedder.EmbedAsync(queries, cancellationToken);
            var embedTime = watch.ElapsedMilliseconds;

            watch.Restart();
            var selection = await retriever.SelectAsync(persona.Id, embedded.Vectors, CountPerQuery, cancellationToken);
            Debug.Log(
                $"{LogPrefix} 返事のために記憶を選んだ（問い {queries.Length} 個、候補 {selection.Candidates.Count} 件、" +
                $"選んだ {selection.Memories.Count} 件、埋め込み {embedTime} ms、選び出し {watch.ElapsedMilliseconds} ms）。");
            return selection;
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
