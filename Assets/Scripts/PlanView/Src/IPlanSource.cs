using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.PlanView
{
    /// <summary>計画の画面が読む、計画と、今の行動と、記録の持ち主。</summary>
    /// <remarks>どのメンバーも、メインスレッドから呼ばれる。画面は、開いている間、毎フレーム読む。</remarks>
    public interface IPlanSource
    {
        /// <summary>いちばん新しい計画。まだなければ null。計画が変わるときは、新しいインスタンスにする。</summary>
        DailyPlan Plan { get; }

        /// <summary>計画を作り直せるか。1 日を回していて、計画があるときに、真。</summary>
        bool CanRemake { get; }

        /// <summary>計画を作り直している途中か。きっかけが何であっても、真。</summary>
        bool IsRemaking { get; }

        /// <summary>いちばん新しく分けた予定の、行動の並び。分けていなければ空。並びが替わるときは、新しいインスタンスにする。</summary>
        IReadOnlyList<PlanStep> Steps { get; }

        /// <summary>今している行動の、<see cref="Steps"/> の中の番号。行動をしていなければ -1。</summary>
        int CurrentStep { get; }

        /// <summary>
        /// 今日（午前 4 時から次の午前 4 時まで）の記録。起きた順に並べる。増えるときと、日が変わったときは、新しいインスタンスにする。
        /// </summary>
        IReadOnlyList<ActivityRecord> Records { get; }

        /// <summary>今している行動を始めたことの記録。<see cref="Records"/> の中の、同じオブジェクトである。行動をしていなければ null。</summary>
        /// <remarks>記録の並びからは推し量らず、1 日の今の状態から決める。そのため、途中で閉じた行動の記録は、これにならない。</remarks>
        ActivityRecord RunningStart { get; }

        /// <summary>理由を付けずに、計画の、今の時刻より後を作り直す。</summary>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="PlanRemakeFailedException">作り直せなかった。画面に出す知らせの文を持つ。</exception>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        UniTask RemakeAsync(CancellationToken cancellationToken);
    }
}
