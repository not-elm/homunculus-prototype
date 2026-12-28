using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>キャラクターが、したことや考えたことに反応するかを決める前に、思い出す記憶を選ぶ。</summary>
    /// <remarks>メインスレッドから呼ぶ。</remarks>
    public interface IObservationRecall
    {
        /// <summary>判断する観察をもとに、判断に使う記憶を選ぶ。判断する観察そのものは、選んだ記憶から除く。</summary>
        /// <remarks>取り消しのほかの失敗では、例外を投げず、何も選ばずに返る。</remarks>
        /// <param name="persona">判断するペルソナ。</param>
        /// <param name="observations">判断する観察。保存してあるものを渡す。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>選んだ記憶。作った時刻の古い順、同じ時刻なら足した順に並ぶ。選べなければ空。</returns>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        UniTask<IReadOnlyList<MemoryRecord>> RecallAsync(
            Persona persona, IReadOnlyList<MemoryRecord> observations, CancellationToken cancellationToken);
    }
}
