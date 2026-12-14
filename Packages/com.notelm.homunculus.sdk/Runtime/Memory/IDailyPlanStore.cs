using System;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Memory
{
    /// <summary>1 日の計画を、ペルソナと日付の組ごとに 1 つずつ保存し、読み戻す。</summary>
    /// <remarks>呼ぶスレッド、頼んだ順番、取り消し、閉じた保存先の扱いは <see cref="IPersonaStore"/> と同じである。</remarks>
    public interface IDailyPlanStore
    {
        /// <summary>計画を保存する。同じペルソナの同じ日の計画があれば、予定をすべて置き換える。</summary>
        /// <param name="plan">保存する計画。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentNullException">計画が null である。</exception>
        /// <exception cref="IOException">保存先に書けない。前の計画は、そのまま残る。</exception>
        UniTask SaveAsync(DailyPlan plan, CancellationToken cancellationToken);

        /// <summary>指定した日と、それより前の計画のうち、いちばん新しいものを読む。</summary>
        /// <param name="personaId">計画を読むペルソナの ID。</param>
        /// <param name="date">指定する日の日付。これより後の日の計画は読まない。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>いちばん新しい計画。1 つもなければ null。指定した日の計画かどうかは、<see cref="DailyPlan.Date"/> で見分ける。</returns>
        /// <exception cref="IOException">保存先を読めない。または、保存されている値が計画の決まりに合わない。</exception>
        UniTask<DailyPlan> FindLatestAsync(Guid personaId, DateTime date, CancellationToken cancellationToken);
    }
}
