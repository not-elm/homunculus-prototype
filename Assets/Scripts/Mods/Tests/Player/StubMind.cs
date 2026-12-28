using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions;
using Hmcs.Actions.Host;

namespace Hmcs.Mods.Tests.Player
{
    /// <summary>テスト用の、考えさせる口。考えることを覚え、決めておいた考えを返す。</summary>
    internal sealed class StubMind : IActionMind
    {
        /// <summary>考えさせられたこと。頼まれた順に並ぶ。</summary>
        internal List<string> Topics { get; } = new List<string>();

        /// <summary>返す考え。null なら、考えられなかったことにする。</summary>
        internal string Thought { get; set; }

        /// <summary>true の間は、考えを返さずに待つ。取り消されたら、次のフレームを待たずに、取り消しとして終わる。</summary>
        internal bool IsHeld { get; set; }

        /// <inheritdoc />
        public async UniTask<string> ThinkAsync(
            ActionDefinition action, string detail, string topic, CancellationToken cancellationToken)
        {
            Topics.Add(topic);
            if (IsHeld) await UniTask.Never(cancellationToken);
            return Thought;
        }
    }
}
