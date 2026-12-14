using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Memory
{
    /// <summary>発言を、キャラクターごとに、足した順に保存し、読み戻す。</summary>
    /// <remarks>呼ぶスレッド、頼んだ順番、取り消し、閉じた保存先の扱いは <see cref="IPersonaStore"/> と同じである。</remarks>
    public interface IChatHistoryStore
    {
        /// <summary>発言を、そのキャラクターのやり取りの最後に足す。</summary>
        /// <param name="utterance">足す発言。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentNullException">発言が null である。</exception>
        /// <exception cref="IOException">保存先に書けない。</exception>
        UniTask AppendAsync(ChatUtterance utterance, CancellationToken cancellationToken);

        /// <summary>そのキャラクターの発言を、新しいほうから指定した数だけ読む。</summary>
        /// <param name="personaId">発言を読むキャラクターの ID。</param>
        /// <param name="count">読む数。1 以上にする。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>発言の一覧。足した順に、古いものから並ぶ。1 つもなければ空。</returns>
        /// <exception cref="ArgumentOutOfRangeException">読む数が 1 より小さい。</exception>
        /// <exception cref="IOException">保存先を読めない。または、保存されている値が発言の決まりに合わない。</exception>
        UniTask<IReadOnlyList<ChatUtterance>> ReadLatestAsync(Guid personaId, int count, CancellationToken cancellationToken);
    }
}
