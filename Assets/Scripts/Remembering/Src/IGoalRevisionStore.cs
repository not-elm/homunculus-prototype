using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Remembering
{
    /// <summary>目標の書き換えの記録と、その根拠の記憶へのつながりを、キャラクターごとに保存し、読み戻す。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。ほかのスレッドから呼ぶと <see cref="InvalidOperationException"/> になり、何もしない。
    /// 保存先を使えないときと、保存されている値を読めないときは、<see cref="IOException"/> になる。
    /// </remarks>
    public interface IGoalRevisionStore
    {
        /// <summary>
        /// 書き換えの記録と、根拠の記憶へのつながりを残す。目標を書き換えた記録なら、同じ ID のペルソナの「現在の目標」を、あとの目標にする。
        /// 3 つを、どれかだけが残らないように書く。ペルソナのほかの項目には触れない。
        /// </summary>
        /// <param name="revision">残す記録。番号は見ない。</param>
        /// <param name="evidence">
        /// 根拠にした記憶の番号。書き換えた記録なら、そのキャラクターの記憶の番号を 1 つ以上渡す。そのままにした記録なら、空にする。重なりは 1 つにする。
        /// </param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>保存先が付けた番号を入れた記録。</returns>
        /// <exception cref="ArgumentException">
        /// 根拠の番号が記録に合わないか、そのキャラクターの記憶にない番号を含むか、書き換えた記録なのに、そのキャラクターのペルソナが保存されていない。何も書かない。
        /// </exception>
        /// <exception cref="IOException">
        /// 保存先を使えないか、同じキャラクターの、同じ計画の日付の記録が、もう保存されている。何も書かない。
        /// </exception>
        UniTask<GoalRevision> SaveAsync(GoalRevision revision, IReadOnlyList<long> evidence, CancellationToken cancellationToken);

        /// <summary>キャラクターの書き換えの記録のうち、番号のいちばん大きいものを読む。</summary>
        /// <param name="personaId">記録を読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>記録。まだ 1 つもなければ null。</returns>
        UniTask<GoalRevision> ReadLatestAsync(Guid personaId, CancellationToken cancellationToken);

        /// <summary>書き換えの記録が根拠にした記憶を、作った時刻の早い順に、同じ時刻なら足した順に読む。</summary>
        /// <param name="revision">保存してある書き換えの記録。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentException">記録がないか、まだ保存していない。</exception>
        UniTask<IReadOnlyList<MemoryRecord>> ReadEvidenceAsync(GoalRevision revision, CancellationToken cancellationToken);
    }
}
