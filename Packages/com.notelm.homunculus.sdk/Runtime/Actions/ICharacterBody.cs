using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Actions
{
    /// <summary>行動が動かす、キャラクターの体。</summary>
    /// <remarks>
    /// 実装するのはアプリだけである。拡張は、受け取ったものを使うだけにして、自分では実装しない。
    /// アプリは、あとからメンバーを足すことがある。
    /// </remarks>
    public interface ICharacterBody
    {
        /// <summary>ヒューマノイドのアニメーションを、止められるまでくり返し再生する。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。自分では終わらない。止められたら、キャラクターを再生の前の姿勢に戻して、
        /// <see cref="OperationCanceledException"/> で終わる。クリップにくり返しの設定がなくても、くり返す。
        /// 再生している間は、もう 1 つの再生を頼めない。
        /// </remarks>
        /// <param name="clip">再生するクリップ。ヒューマノイドのものを渡す。</param>
        /// <param name="cancellationToken">止める合図。行動が受け取った取り消しの合図を、そのまま渡せばよい。</param>
        /// <exception cref="ArgumentNullException">クリップがない。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。または、ほかのクリップを再生している。</exception>
        UniTask PlayLoopAsync(AnimationClip clip, CancellationToken cancellationToken);
    }
}
