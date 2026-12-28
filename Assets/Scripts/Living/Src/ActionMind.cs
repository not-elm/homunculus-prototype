using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Actions.Host;
using Hmcs.Remembering;

namespace Hmcs.Living
{
    /// <summary>行動が考えさせることを、考える部品に頼む。行動の表示名と、することの文を、「今していること」として渡す。</summary>
    public sealed class ActionMind : IActionMind
    {
        readonly Thinker thinker;

        /// <summary>考える部品から作る。</summary>
        /// <param name="thinker">考える部品。行動をするキャラクターのものを渡す。</param>
        public ActionMind(Thinker thinker)
        {
            this.thinker = thinker ?? throw new ArgumentNullException(nameof(thinker));
        }

        /// <inheritdoc />
        public UniTask<string> ThinkAsync(
            ActionDefinition action, string detail, string topic, CancellationToken cancellationToken)
        {
            return thinker.ThinkAsync(Describe(action, detail), topic, cancellationToken);
        }

        static string Describe(ActionDefinition action, string detail)
        {
            return string.IsNullOrWhiteSpace(detail) ? action.DisplayName : $"{action.DisplayName}: {detail}";
        }
    }
}
