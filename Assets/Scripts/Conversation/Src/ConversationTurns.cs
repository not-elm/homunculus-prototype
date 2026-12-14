using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Conversation
{
    /// <summary>同じペルソナへの発言を、届いた順に 1 つずつ通す。メインスレッドからだけ使う。</summary>
    /// <remarks>
    /// <see cref="SemaphoreSlim"/> は、待っている順に通すことを約束していないので、使わない。
    /// 発言ごとに「終わりの合図」を作り、次の発言は、前の発言の合図を待つ。
    /// </remarks>
    internal sealed class ConversationTurns
    {
        /// <summary>ペルソナごとの、最後に並んだ発言の、終わりの合図。</summary>
        readonly Dictionary<Guid, UniTaskCompletionSource> lastEnds = new Dictionary<Guid, UniTaskCompletionSource>();

        /// <summary>列の最後に並び、前の発言が終わるのを待つ。返したものを閉じると、次の発言が進む。</summary>
        /// <param name="personaId">発言が向けられたペルソナの ID。列は、ペルソナごとに分かれている。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="OperationCanceledException">待っている間に取り消された。順番は、前の発言が終わってから次へ渡る。</exception>
        internal async UniTask<IDisposable> WaitAsync(Guid personaId, CancellationToken cancellationToken)
        {
            lastEnds.TryGetValue(personaId, out var previousEnd);
            var end = new UniTaskCompletionSource();
            lastEnds[personaId] = end;
            if (previousEnd == null) return new Turn(end);

            try
            {
                await previousEnd.Task.AttachExternalCancellation(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                PassOnAfterAsync(previousEnd, end).Forget();
                throw;
            }

            return new Turn(end);
        }

        /// <summary>取り消された発言の順番を、前の発言が終わってから、次の発言に渡す。</summary>
        /// <remarks>すぐに渡すと、後ろの発言が、まだ終わっていない前の発言を追い越す。</remarks>
        /// <param name="previousEnd">前の発言の、終わりの合図。</param>
        /// <param name="end">取り消された発言の、終わりの合図。</param>
        static async UniTaskVoid PassOnAfterAsync(UniTaskCompletionSource previousEnd, UniTaskCompletionSource end)
        {
            await previousEnd.Task;
            end.TrySetResult();
        }

        /// <summary>1 つの発言の順番。閉じると、終わりの合図を出す。</summary>
        sealed class Turn : IDisposable
        {
            readonly UniTaskCompletionSource end;

            /// <summary>終わりの合図から作る。</summary>
            /// <param name="end">この発言の、終わりの合図。</param>
            internal Turn(UniTaskCompletionSource end)
            {
                this.end = end;
            }

            /// <summary>終わりの合図を出して、次の発言を進める。</summary>
            public void Dispose()
            {
                end.TrySetResult();
            }
        }
    }
}
