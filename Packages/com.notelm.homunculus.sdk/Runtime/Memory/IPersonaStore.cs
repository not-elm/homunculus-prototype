using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Memory
{
    /// <summary>ペルソナを保存し、読み戻す。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。続きもメインスレッドで動く。
    /// ほかのスレッドから呼ぶと <see cref="InvalidOperationException"/> になり、何も変わらない。
    /// 終わるのを待たずに続けて頼んでも、頼んだ順に行う。
    /// 取り消しは始める前にだけ効き、始めたあとは最後まで行って、その結果を返す。
    /// 保存先が閉じたあとに呼ぶと、<see cref="ObjectDisposedException"/> になる。
    /// </remarks>
    public interface IPersonaStore
    {
        /// <summary>ペルソナを保存する。同じ ID のペルソナがあれば上書きし、一覧の順番は変えない。</summary>
        /// <param name="persona">保存するペルソナ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="ArgumentNullException">ペルソナが null である。</exception>
        /// <exception cref="IOException">保存先に書けない。</exception>
        UniTask SaveAsync(Persona persona, CancellationToken cancellationToken);

        /// <summary>ID を指定して、ペルソナを読む。</summary>
        /// <param name="id">読むペルソナの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>その ID のペルソナ。なければ null。</returns>
        /// <exception cref="IOException">保存先を読めない。または、保存されている値がペルソナの決まりに合わない。</exception>
        UniTask<Persona> FindAsync(Guid id, CancellationToken cancellationToken);

        /// <summary>すべてのペルソナを、初めて保存した順に読む。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>ペルソナの一覧。1 体もなければ空。</returns>
        /// <exception cref="IOException">保存先を読めない。または、保存されている値がペルソナの決まりに合わない。</exception>
        UniTask<IReadOnlyList<Persona>> ListAsync(CancellationToken cancellationToken);
    }
}
