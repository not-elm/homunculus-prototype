using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using UnityEngine;

namespace Hmcs.Mods.BuiltIn
{
    /// <summary>考えごとをする行動。持ち時間の間、考えるしぐさのアニメーションをくり返しながら、することについて考える。</summary>
    /// <remarks>自分では終わらない。持ち時間が来るか、止められると、体が考える前の姿勢に戻って終わる。</remarks>
    [CreateAssetMenu(fileName = "think", menuName = "Homunculus/Actions/Think")]
    public sealed class ThinkAction : ActionDefinition
    {
        [SerializeField] AnimationClip clip;

        /// <inheritdoc />
        public override async UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
        {
            using var gestureEnded = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var pondering = new Pondering(context, WaitAsync).RunAsync(gestureEnded.Token).SuppressCancellationThrow();
            try
            {
                await context.Body.PlayLoopAsync(clip, cancellationToken);
            }
            finally
            {
                gestureEnded.Cancel();
                await pondering;
            }
        }

        static UniTask WaitAsync(TimeSpan duration, CancellationToken cancellationToken)
        {
            return UniTask.Delay(duration, DelayType.Realtime, cancellationToken: cancellationToken);
        }
    }
}
