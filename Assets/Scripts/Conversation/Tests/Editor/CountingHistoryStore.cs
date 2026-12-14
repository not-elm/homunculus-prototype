using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Conversation.Tests.Editor
{
    /// <summary>呼ばれた回数を数えるだけの、偽の保存先。どのスレッドからの呼び出しも断らない。</summary>
    internal sealed class CountingHistoryStore : IChatHistoryStore
    {
        int calls;

        /// <summary>これまでに呼ばれた回数。</summary>
        internal int Calls => calls;

        /// <inheritdoc />
        public UniTask AppendAsync(ChatUtterance utterance, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref calls);
            return UniTask.CompletedTask;
        }

        /// <inheritdoc />
        public UniTask<IReadOnlyList<ChatUtterance>> ReadLatestAsync(
            Guid personaId, int count, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref calls);
            return UniTask.FromResult<IReadOnlyList<ChatUtterance>>(Array.Empty<ChatUtterance>());
        }
    }
}
