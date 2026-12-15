using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;

namespace Hmcs.Mods.Tests.Editor
{
    /// <summary>テスト用の行動。アセットにして、MOD のフォルダーに置くために使う。何もせずに終わる。</summary>
    internal sealed class SampleAction : ActionDefinition
    {
        /// <inheritdoc />
        public override UniTask RunAsync(IActionContext context, CancellationToken cancellationToken)
        {
            return UniTask.CompletedTask;
        }
    }
}