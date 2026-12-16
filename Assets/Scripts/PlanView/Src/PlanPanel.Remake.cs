using System;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace Hmcs.PlanView
{
    public sealed partial class PlanPanel
    {
        const string RemakeShownClass = "plan-remake--shown";
        const string RemakingClass = "plan-remake--remaking";
        const string NoticeShownClass = "plan-notice--shown";
        const string RemakeText = "作り直す";
        const string RemakingText = "作り直しています…";
        const string DefaultNotice = "計画を作り直せませんでした。";
        const string LogPrefix = "[PlanView]";

        /// <summary>開いた回の番号。知らせの文を、押したときと同じ開き方の間だけ出すために数える。</summary>
        int session;

        /// <summary>この画面から頼んで、まだ終わっていない作り直しの数。</summary>
        int asking;

        /// <summary>出す知らせの文。出さないなら null。</summary>
        string noticeText;

        /// <summary>作り直すボタンと、知らせの文を、今の状態に合わせる。どちらも、「計画」を出しているときにだけ出す。</summary>
        void ShowFooter()
        {
            remake.text = shownIsRemaking ? RemakingText : RemakeText;
            remake.EnableInClassList(RemakingClass, shownIsRemaking);
            remake.EnableInClassList(RemakeShownClass, !showsLog);
            remake.SetEnabled(CanAskRemake());
            notice.text = noticeText ?? string.Empty;
            notice.EnableInClassList(NoticeShownClass, !showsLog && noticeText != null);
        }

        bool CanAskRemake()
        {
            return shownCanRemake && !shownIsRemaking && shownPlan != null;
        }

        void Remake()
        {
            if (!IsOpen || asking > 0 || !CanAskRemake()) return;

            noticeText = null;
            RemakeAsync(source, session).Forget();
        }

        /// <summary>作り直しを頼み、失敗で終わったら、知らせの文を出す。画面を閉じても、「ログ」に切り替えても、取り消さない。</summary>
        /// <param name="owner">作り直しを頼む相手。</param>
        /// <param name="started">頼んだときの、開いた回の番号。</param>
        async UniTaskVoid RemakeAsync(IPlanSource owner, int started)
        {
            asking++;
            isStale = true;
            string failure = null;
            try
            {
                await owner.RemakeAsync(destroyCancellationToken);
            }
            catch (OperationCanceledException)
            {
                // NOTE: 取り消しは、アプリを閉じるときにだけ届く。知らせは出さない。
            }
            catch (PlanRemakeFailedException failed)
            {
                failure = failed.Notice;
            }
            catch (Exception error)
            {
                // NOTE: 失敗の文は、予定の文を含みうる。ログには、種類だけを出す。
                Debug.LogError($"{LogPrefix} 計画を作り直せなかった（{error.GetType().Name}）。");
                failure = DefaultNotice;
            }

            asking--;
            isStale = true;
            if (failure != null && IsOpen && started == session) noticeText = failure;
        }
    }
}
