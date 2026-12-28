using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Memory;

namespace Hmcs.Reacting
{
    /// <summary>反応の判断が見る、キャラクターの今の様子と、反応としてできること。</summary>
    /// <remarks>どのメンバーも、メインスレッドから呼ばれる。</remarks>
    public interface IReactionStage
    {
        /// <summary>1 日を回している間の、今日の計画。1 日を回していないか、今日の計画がなければ null。</summary>
        DailyPlan Plan { get; }

        /// <summary>今している行動の文。何もしていなければ null。</summary>
        string CurrentAction { get; }

        /// <summary>眠る行動をしているか。</summary>
        bool IsSleeping { get; }

        /// <summary>会話と画面の様子から見て、今、話しかけてよいか。話しかける間隔は、ここには含まない。</summary>
        bool CanSpeak { get; }

        /// <summary>今日の計画を作り直せて、ほかの作り直しの途中でもないか。</summary>
        bool CanReplan { get; }

        /// <summary>利用者に話しかける。利用者への返事を作っている間は、終わるのを待つ。</summary>
        /// <param name="text">話しかける文。</param>
        /// <param name="canStillSpeak">番が来たときに、まだ話しかけてよいかを確かめる処理。false なら、何も残さずにやめる。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>話しかけたら true。もう話しかけられなくなっていて、やめたら false。</returns>
        UniTask<bool> SpeakAsync(
            string text, Func<CancellationToken, UniTask<bool>> canStillSpeak, CancellationToken cancellationToken);

        /// <summary>理由を付けて、今日の計画の、今の時刻より後を作り直す。</summary>
        /// <param name="reason">作り直す理由の文。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask ReplanAsync(string reason, CancellationToken cancellationToken);
    }
}
