using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Living;
using Hmcs.Memory;
using Hmcs.Planning;
using Hmcs.PlanView;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        /// <summary>メニューの「計画を見る」で開く、計画の画面。シーンでつなぐ。</summary>
        [SerializeField] PlanPanel planPanel;

        readonly PlanKeeper planKeeper = new PlanKeeper(() => DateTime.Now);

        /// <summary>メニューに「計画を見る」を足す。計画の画面がつながれていないか、API キーがなければ、ログで知らせて、足さない。</summary>
        /// <param name="trunk">キャラクターの頭と胴の当たり判定。計画の画面を、この横に出す。</param>
        void AddPlanItem(IReadOnlyList<Collider> trunk)
        {
            if (CanShowPlan()) menu.AddItem("計画を見る", () => OpenPlan(trunk));
        }

        bool CanShowPlan()
        {
            if (planPanel == null)
            {
                Debug.LogWarning($"{LogPrefix} 計画の画面がつながれていないので、メニューに「計画を見る」を出さない。");
                return false;
            }

            if (ApiKeySource.Find() != null) return true;

            Debug.LogWarning(
                $"{LogPrefix} API キーが見つからないので、メニューに「計画を見る」を出さない。環境変数 {ApiKeySource.VariableName} に入れる。");
            return false;
        }

        void OpenPlan(IReadOnlyList<Collider> trunk)
        {
            var eventCamera = Camera.main;
            if (eventCamera == null)
            {
                Debug.LogWarning($"{LogPrefix} キャラクターを映すカメラが見つからないので、計画の画面を開かない。");
                return;
            }

            planPanel.Open(trunk, eventCamera, planKeeper);
        }

        /// <summary>計画の持ち主を、1 日を回す役と、起きたことを記録する部品につなぎ、今日の記録を読む。1 日を回し始める前に呼ぶ。</summary>
        /// <remarks>記録を読めなかったときは、ログに種類を出し、記録なしで続ける。</remarks>
        /// <param name="planner">計画を作る部品。計画を新しく作ったことを、記録する部品に知らせる。</param>
        /// <param name="loop">これから回す、キャラクターの 1 日。</param>
        /// <param name="recorder">起きたことを記録する部品。行動が書いた文も、これが受け取る。</param>
        /// <param name="store">記録の保存先。今日の記録を読む。</param>
        /// <param name="persona">1 日を回すペルソナ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask KeepPlanAsync(
            DailyPlanner planner,
            DayLoop loop,
            ActivityRecorder recorder,
            IActivityLogStore store,
            Persona persona,
            CancellationToken cancellationToken)
        {
            recorder.Follow(planner, loop);
            planKeeper.Follow(loop, recorder);
            try
            {
                await planKeeper.LoadAsync(store, persona.Id, cancellationToken);
            }
            catch (IOException error)
            {
                Debug.LogWarning($"{LogPrefix} 今日の記録を読めなかった（{error.GetType().Name}）。記録なしで続ける。");
            }
        }
    }
}
