using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Llm;
using UnityEngine;

namespace Hmcs.Remembering
{
    /// <summary>今と違うモデルで作った埋め込みの付いた記憶を、今のモデルの埋め込みに付け直す。</summary>
    /// <remarks>
    /// 違うモデルの埋め込みは比べられないので、付け直すまで、その記憶は選ばれない。記憶のほかの部品を始める前に、終わるまで待つ。
    /// <see cref="MemoryKeeper"/> を通さないので、新しい記憶ができたとは扱われず、内省も関係のまとめも頼まれない。
    /// </remarks>
    public sealed class EmbeddingRefresher
    {
        const string LogPrefix = "[Memory]";

        readonly IMemoryStore store;
        readonly IEmbeddingModel embedder;
        readonly string embeddingModelName;

        /// <summary>保存先と、今のモデルから作る。どちらも閉じない。</summary>
        /// <param name="store">記憶の保存先。</param>
        /// <param name="embedder">記憶の文の埋め込みを頼むモデル。</param>
        /// <param name="embeddingModelName">今のモデルの名前。この名前でない埋め込みを、付け直す。</param>
        public EmbeddingRefresher(IMemoryStore store, IEmbeddingModel embedder, string embeddingModelName)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.embedder = embedder ?? throw new ArgumentNullException(nameof(embedder));
            this.embeddingModelName = string.IsNullOrWhiteSpace(embeddingModelName)
                ? throw new ArgumentException("埋め込みのモデルの名前を渡してください。", nameof(embeddingModelName))
                : embeddingModelName;
        }

        /// <summary>違うモデルの埋め込みを、古い記憶から 1 件ずつ付け直す。1 件でも失敗したら、そこでやめる。</summary>
        /// <remarks>失敗は、開発用のログに種類だけを出して、投げない。残りは、次に呼んだときに付け直す。</remarks>
        /// <param name="personaId">記憶を持つキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        public async UniTask RefreshAsync(Guid personaId, CancellationToken cancellationToken)
        {
            IReadOnlyList<MemoryRecord> outdated = null;
            var read = await Attempts.TryAsync(
                async () => outdated = await store.ReadEmbeddedByOtherModelsAsync(personaId, embeddingModelName, cancellationToken),
                "埋め込みを付け直す記憶を読めなかった", cancellationToken);
            if (!read || outdated.Count == 0) return;

            var refreshed = 0;
            while (refreshed < outdated.Count && await TryRefreshAsync(outdated[refreshed], cancellationToken)) refreshed++;
            Debug.Log($"{LogPrefix} 記憶の埋め込みを、今のモデルで付け直した（{outdated.Count} 件のうち {refreshed} 件）。");
        }

        UniTask<bool> TryRefreshAsync(MemoryRecord memory, CancellationToken cancellationToken)
        {
            return Attempts.TryAsync(
                async () =>
                {
                    var result = await embedder.EmbedAsync(new[] { memory.Text }, cancellationToken);
                    var embedding = new MemoryEmbedding(result.Vectors[0], embeddingModelName);
                    await store.UpdateImportanceAndEmbeddingAsync(memory.WithEmbedding(embedding), cancellationToken);
                },
                "記憶の埋め込みを付け直せなかった", cancellationToken);
        }
    }
}
