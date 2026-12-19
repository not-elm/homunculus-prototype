using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;
using Hmcs.Remembering;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>決めておいた記憶を返す、偽の取り出し。渡された発言を残し、取り消されるまで待たせることもできる。</summary>
    internal sealed class FakeReplyRecall : IReplyRecall
    {
        readonly List<ChatUtterance[]> calls = new List<ChatUtterance[]>();

        bool holding;

        /// <summary>選んだことにして返す記憶。</summary>
        internal List<MemoryRecord> Memories { get; } = new List<MemoryRecord>();

        /// <summary>これまでの頼みで渡された発言。頼まれた順に並ぶ。</summary>
        internal IReadOnlyList<ChatUtterance[]> Calls => calls;

        /// <summary>これからの頼みを、取り消されるまで返さないようにする。</summary>
        internal void HoldUntilCanceled()
        {
            holding = true;
        }

        /// <inheritdoc />
        public async UniTask<IReadOnlyList<MemoryRecord>> RecallAsync(
            Persona persona, IReadOnlyList<ChatUtterance> recent, CancellationToken cancellationToken)
        {
            calls.Add(recent.ToArray());
            await UniTask.Yield();
            if (holding) await UniTask.WaitUntilCanceled(cancellationToken);

            cancellationToken.ThrowIfCancellationRequested();
            return Memories.ToArray();
        }
    }
}
