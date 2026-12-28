using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using Debug = UnityEngine.Debug;

namespace Hmcs.Remembering
{
    /// <summary>問いの文を 1 回の頼みで埋め込みにし、問いごとに 15 件の記憶を選ぶ。</summary>
    /// <remarks>
    /// メインスレッドから呼ぶ。失敗しても頼み直さない。開発用のログに、失敗の種類までを出し、問いの文も記憶の文も出さない。
    /// </remarks>
    internal sealed class QueryRecall
    {
        const string LogPrefix = "[Memory]";

        /// <summary>問いごとに選ぶ、記憶の件数。</summary>
        const int CountPerQuery = 15;

        readonly IEmbeddingModel embedder;
        readonly MemoryRetriever retriever;

        /// <summary>問いの埋め込みを頼むモデルと、選ぶ部品から作る。どちらも閉じない。</summary>
        /// <param name="embedder">問いの埋め込みを頼むモデル。<paramref name="retriever"/> と同じモデルにする。</param>
        /// <param name="retriever">記憶を選ぶ部品。</param>
        internal QueryRecall(IEmbeddingModel embedder, MemoryRetriever retriever)
        {
            this.embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
            this.retriever = retriever ?? throw new ArgumentNullException(nameof(retriever));
        }

        /// <summary>問いに近い記憶を、重なりを除いて、作った時刻の古い順に返す。取り消しのほかの失敗では、空で返る。</summary>
        /// <param name="personaId">記憶を選ぶキャラクターの ID。</param>
        /// <param name="queries">問いの文。</param>
        /// <param name="purpose">何のために選ぶか。開発用のログの文に入れる。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        internal async UniTask<IReadOnlyList<MemoryRecord>> SelectAsync(
            Guid personaId, IReadOnlyList<string> queries, string purpose, CancellationToken cancellationToken)
        {
            MemorySelection selection = null;
            var selected = await Attempts.TryAsync(
                async () => selection = await SelectOrThrowAsync(personaId, queries, purpose, cancellationToken),
                $"{purpose}のための記憶を選べなかった", cancellationToken);
            return selected ? selection.Memories : Array.Empty<MemoryRecord>();
        }

        /// <summary>問いを埋め込みにし、記憶を選ぶ。かかった時間と数を、開発用のログに出す。</summary>
        /// <param name="personaId">記憶を選ぶキャラクターの ID。</param>
        /// <param name="queries">問いの文。</param>
        /// <param name="purpose">何のために選ぶか。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask<MemorySelection> SelectOrThrowAsync(
            Guid personaId, IReadOnlyList<string> queries, string purpose, CancellationToken cancellationToken)
        {
            var watch = Stopwatch.StartNew();
            var embedded = await embedder.EmbedAsync(queries, cancellationToken);
            var embedTime = watch.ElapsedMilliseconds;

            watch.Restart();
            var selection = await retriever.SelectAsync(personaId, embedded.Vectors, CountPerQuery, cancellationToken);
            Debug.Log(
                $"{LogPrefix} {purpose}のために記憶を選んだ（問い {queries.Count} 個、候補 {selection.Candidates.Count} 件、" +
                $"選んだ {selection.Memories.Count} 件、埋め込み {embedTime} ms、選び出し {watch.ElapsedMilliseconds} ms）。");
            return selection;
        }
    }
}
