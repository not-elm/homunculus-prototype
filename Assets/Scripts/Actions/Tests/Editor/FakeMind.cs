using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>テスト用の、考えさせる口。頼まれたことを覚え、決めておいた文を返す。</summary>
    internal sealed class FakeMind : IActionMind
    {
        /// <summary>頼まれたこと。頼まれた順に並ぶ。</summary>
        internal List<(ActionDefinition Action, string Detail, string Topic)> Requests { get; } =
            new List<(ActionDefinition, string, string)>();

        /// <summary>考えとして返す文。考えられなかったことにするときは null にする。</summary>
        internal string Thought { get; set; } = "環が氷だと知って、少し身近に感じた";

        /// <summary>true の間は、考えを返さずに待つ。取り消されたら、取り消しとして終わる。</summary>
        internal bool IsHeld { get; set; }

        /// <summary>取り消しとして終わった回数。</summary>
        internal int Cancellations { get; private set; }

        /// <inheritdoc />
        public async UniTask<string> ThinkAsync(
            ActionDefinition action, string detail, string topic, CancellationToken cancellationToken)
        {
            Requests.Add((action, detail, topic));
            while (IsHeld && !cancellationToken.IsCancellationRequested) await UniTask.Yield();

            if (cancellationToken.IsCancellationRequested) Cancellations++;
            cancellationToken.ThrowIfCancellationRequested();
            return Thought;
        }
    }
}
