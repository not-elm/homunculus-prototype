using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Remembering
{
    /// <summary>新しい日の計画を作る前に、キャラクターの「現在の目標」を、記憶から見直す口。</summary>
    public interface IGoalReviser
    {
        /// <summary>計画の日付の目標を見直し、そのあとのペルソナを返す。同じ計画の日付では、1 回しか見直さない。</summary>
        /// <remarks>
        /// メインスレッドから呼ぶ。見直さなかったときと、どの段に失敗したときも、例外を投げずに、渡したペルソナを返す。
        /// 取り消されたら、<see cref="OperationCanceledException"/> で終わる。
        /// </remarks>
        /// <param name="persona">目標を見直すペルソナ。</param>
        /// <param name="planDate">これから作る計画の日付。時刻のない日付で渡す。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>目標を書き換えたなら、新しい目標のペルソナ。ほかのときは、渡したペルソナ。</returns>
        /// <exception cref="ArgumentException">ペルソナがないか、日付に時刻がある。</exception>
        UniTask<Persona> ReviseAsync(Persona persona, DateTime planDate, CancellationToken cancellationToken);
    }
}
