using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Llm.Ruri
{
    /// <summary>計算の順番を待つ、1 回の頼み。</summary>
    internal sealed class RuriRequest
    {
        readonly UniTaskCompletionSource<float[][]> completion = new UniTaskCompletionSource<float[][]>();
        readonly CancellationToken stopping;

        /// <summary>変える文章と、やめる合図から作る。</summary>
        /// <param name="texts">頭書きを付けた文章。1 つ以上。</param>
        /// <param name="stopping">頼んだ側が待つのをやめたか、モデルが閉じられた合図。</param>
        internal RuriRequest(IReadOnlyList<string> texts, CancellationToken stopping)
        {
            Texts = texts;
            this.stopping = stopping;
        }

        /// <summary>頭書きを付けた文章。</summary>
        internal IReadOnlyList<string> Texts { get; }

        /// <summary>もう誰も待っていないか。</summary>
        internal bool IsAbandoned => stopping.IsCancellationRequested;

        /// <summary>計算が終わるか、待つのをやめるまで待つ。</summary>
        internal UniTask<float[][]> WaitAsync()
        {
            return completion.Task.AttachExternalCancellation(stopping);
        }

        /// <summary>できた埋め込みを渡す。</summary>
        /// <param name="vectors">埋め込み。文章と同じ順に並べる。</param>
        internal void Complete(float[][] vectors)
        {
            completion.TrySetResult(vectors);
        }

        /// <summary>失敗を渡す。</summary>
        /// <param name="error">失敗の理由。</param>
        internal void Fail(Exception error)
        {
            completion.TrySetException(error);
        }
    }
}
