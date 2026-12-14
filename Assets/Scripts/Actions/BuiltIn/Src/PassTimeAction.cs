using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Actions.BuiltIn
{
    /// <summary>体を動かさずに、時間を過ごす行動。止められるまで続く。</summary>
    /// <remarks>
    /// 何もせずに過ごす、考えごとをする、眠る、のように、過ごし方ごとにアセットを作り、識別子と説明を変える。
    /// </remarks>
    [CreateAssetMenu(fileName = "pass-time", menuName = "Homunculus/Actions/Pass Time")]
    public sealed class PassTimeAction : ActionDefinition
    {
        /// <inheritdoc />
        public override UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
        {
            return UniTask.WaitUntilCanceled(cancellationToken);
        }
    }
}
