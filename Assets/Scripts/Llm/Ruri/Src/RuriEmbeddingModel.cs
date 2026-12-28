using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Llm.Ruri
{
    /// <summary>決まった頭書きを付けて、文章を埋め込みに変えるよう頼む。</summary>
    internal sealed class RuriEmbeddingModel : IEmbeddingModel
    {
        readonly RuriEngine engine;
        readonly string prefix;

        /// <summary>計算を頼む先と、頭書きを決める。</summary>
        /// <param name="engine">計算を頼む先。閉じない。</param>
        /// <param name="prefix">どの文章の頭にも付ける文。</param>
        internal RuriEmbeddingModel(RuriEngine engine, string prefix)
        {
            this.engine = engine;
            this.prefix = prefix;
        }

        /// <inheritdoc />
        public async UniTask<EmbeddingResult> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken)
        {
            var prefixed = AddPrefix(texts, nameof(texts));
            engine.RequireUsable();
            cancellationToken.ThrowIfCancellationRequested();

            var vectors = prefixed.Length == 0
                ? Array.Empty<float[]>()
                : await engine.EmbedAsync(prefixed, cancellationToken);
            return new EmbeddingResult(vectors, null);
        }

        string[] AddPrefix(IReadOnlyList<string> texts, string paramName)
        {
            if (texts == null) throw new ArgumentNullException(paramName);
            if (texts.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException("空の文章が混じっています。", paramName);

            return texts.Select(text => prefix + text).ToArray();
        }
    }
}
