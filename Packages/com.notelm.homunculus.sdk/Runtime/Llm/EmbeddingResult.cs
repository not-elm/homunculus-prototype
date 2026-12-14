using System.Collections.Generic;

namespace Hmcs.Llm
{
    /// <summary>文章を変えた、埋め込みの並び。</summary>
    public sealed class EmbeddingResult
    {
        /// <summary>埋め込みと使った量から作る。</summary>
        /// <param name="vectors">埋め込み。渡した文章と同じ順番に並べる。</param>
        /// <param name="usage">使った量。接続先が知らせなかったときは null。</param>
        public EmbeddingResult(IReadOnlyList<float[]> vectors, TokenUsage usage)
        {
            Vectors = vectors;
            Usage = usage;
        }

        /// <summary>埋め込み。渡した文章と同じ順番に並ぶ。</summary>
        public IReadOnlyList<float[]> Vectors { get; }

        /// <summary>使った量。接続先が知らせなかったときは null。</summary>
        public TokenUsage Usage { get; }
    }
}
