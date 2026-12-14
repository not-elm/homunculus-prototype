using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Llm
{
    /// <summary>文章を、意味の近さを比べるための数値の列（埋め込み）に変える。</summary>
    /// <remarks>
    /// 呼ぶスレッド、取り消し、閉じた接続の扱いは <see cref="ILanguageModel"/> と同じである。
    /// 違うモデルや違う長さで作った埋め込みは、比べられない。
    /// </remarks>
    public interface IEmbeddingModel
    {
        /// <summary>文章を埋め込みに変える。</summary>
        /// <param name="texts">文章。空の並びなら、何も送らずに空の結果を返す。一度に頼める数には、接続先ごとの上限がある。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">並びが null か、空の文章を含んでいる。</exception>
        /// <exception cref="LlmException">埋め込みを受け取れない。</exception>
        UniTask<EmbeddingResult> EmbedAsync(IReadOnlyList<string> texts, CancellationToken cancellationToken);
    }
}
