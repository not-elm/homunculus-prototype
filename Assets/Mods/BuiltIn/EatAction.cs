using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using UnityEngine;

namespace Hmcs.Mods.BuiltIn
{
    /// <summary>ご飯を食べる行動。持ち時間の間、食べるしぐさのアニメーションをくり返す。</summary>
    /// <remarks>自分では終わらない。持ち時間が来るか、止められると、体が食べる前の姿勢に戻って終わる。</remarks>
    [CreateAssetMenu(fileName = "eat", menuName = "Homunculus/Actions/Eat")]
    public sealed class EatAction : ActionDefinition
    {
        [SerializeField] AnimationClip clip;

        /// <inheritdoc />
        public override UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
        {
            return context.Body.PlayLoopAsync(clip, cancellationToken);
        }
    }
}
