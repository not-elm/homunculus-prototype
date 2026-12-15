using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.Actions.Tests.Editor
{
    /// <summary>テスト用の体。何も動かさず、再生を頼まれた回数とクリップを覚え、止められるまで待つ。</summary>
    internal sealed class FakeBody : ICharacterBody
    {
        /// <summary>再生を頼まれた回数。</summary>
        internal int Plays { get; private set; }

        /// <summary>最後に頼まれたクリップ。まだ頼まれていなければ null。</summary>
        internal AnimationClip LastClip { get; private set; }

        /// <inheritdoc />
        public async UniTask PlayLoopAsync(AnimationClip clip, CancellationToken cancellationToken)
        {
            Plays++;
            LastClip = clip;
            await UniTask.WaitUntilCanceled(cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
        }
    }
}
