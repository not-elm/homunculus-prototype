using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>キャラクターが返事をする前に、思い出す記憶を選ぶ。</summary>
    /// <remarks>メインスレッドから呼ぶ。</remarks>
    public interface IReplyRecall
    {
        /// <summary>直前の発言をもとに、返事に使う記憶を選ぶ。</summary>
        /// <remarks>取り消しのほかの失敗では、例外を投げず、何も選ばずに返る。</remarks>
        /// <param name="persona">返事をするペルソナ。</param>
        /// <param name="recent">直前の発言。古い順に並べ、最後を、今の利用者の発言にする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>選んだ記憶。作った時刻の古い順、同じ時刻なら足した順に並ぶ。選べなければ空。</returns>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        UniTask<IReadOnlyList<MemoryRecord>> RecallAsync(
            Persona persona, IReadOnlyList<ChatUtterance> recent, CancellationToken cancellationToken);
    }
}
