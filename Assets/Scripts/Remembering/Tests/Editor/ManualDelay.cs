using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Remembering.Tests.Editor
{
    /// <summary>頼まれた長さを覚える、偽の待ち。ふだんは次のフレームで終わり、止めている間は、テストが進めるまで終わらない。</summary>
    internal sealed class ManualDelay
    {
        UniTaskCompletionSource held;

        /// <summary>頼まれた待ちの長さ。頼まれた順に並ぶ。</summary>
        internal List<TimeSpan> Requests { get; } = new List<TimeSpan>();

        /// <summary>true にすると、このあとに頼まれた待ちは、<see cref="Pass"/> を呼ぶまで終わらない。</summary>
        internal bool IsHeld { get; set; }

        /// <summary>頼まれた長さを覚えて待つ。</summary>
        /// <param name="duration">待つ長さ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        internal async UniTask WaitAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            Requests.Add(duration);
            if (!IsHeld)
            {
                await UniTask.Yield(cancellationToken);
                return;
            }

            held = new UniTaskCompletionSource();
            await held.Task.AttachExternalCancellation(cancellationToken);
        }

        /// <summary>止めている待ちを、1 つ終わらせる。</summary>
        internal void Pass()
        {
            held.TrySetResult();
        }
    }
}
