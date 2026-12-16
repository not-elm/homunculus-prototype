using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Memory
{
    /// <summary>記録を、キャラクターごとに足し、起きた時刻の順に読み戻す。足した記録は、書き換えない。</summary>
    /// <remarks>呼ぶスレッド、頼んだ順番、取り消し、閉じた保存先の扱いは <see cref="IPersonaStore"/> と同じである。</remarks>
    public interface IActivityLogStore
    {
        /// <summary>記録を 1 つ足す。詳しい中身も、一緒に足す。</summary>
        /// <param name="record">足す記録。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentNullException">記録が null である。</exception>
        /// <exception cref="IOException">保存先に書けない。記録は、詳しい中身も含めて、足されない。</exception>
        UniTask AppendAsync(ActivityRecord record, CancellationToken cancellationToken);

        /// <summary>そのキャラクターの、起きた時刻が範囲に入る記録を読む。</summary>
        /// <param name="personaId">記録を読むキャラクターの ID。</param>
        /// <param name="from">範囲の始まり。この時刻の記録は、範囲に入る。</param>
        /// <param name="to">範囲の終わり。この時刻の記録は、範囲に入らない。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>記録の一覧。起きた時刻の早い順に、同じ時刻は足した順に並ぶ。1 つもなければ空。</returns>
        /// <exception cref="IOException">保存先を読めない。または、保存されている値が記録の決まりに合わない。</exception>
        UniTask<IReadOnlyList<ActivityRecord>> ReadAsync(
            Guid personaId, DateTime from, DateTime to, CancellationToken cancellationToken);
    }
}
