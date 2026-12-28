using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Living;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Reacting;
using UnityEngine;

namespace Hmcs.App
{
    public partial class EntryPoint
    {
        /// <summary>話しかけの吹き出しを横に出す、キャラクターの頭と胴の当たり判定。メニューをつなぐまで null。</summary>
        IReadOnlyList<Collider> talkTrunk;

        /// <summary>1 日を回している間だけ、始めた行動と考えたことに反応する。1 日が止まったら、途中の判断もやめる。</summary>
        /// <param name="runDay">1 日を、取り消されるか失敗するまで回す処理。</param>
        /// <param name="startReacting">渡した合図が出るまで、反応する部品を動かし始める処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        static async UniTask RunWithReactionsAsync(
            Func<UniTask> runDay, Action<CancellationToken> startReacting, CancellationToken cancellationToken)
        {
            // NOTE: 止めたあとも、途中の判断がこの合図を見るので、using で閉じない。
            var reacting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            startReacting(reacting.Token);
            try
            {
                await runDay();
            }
            finally
            {
                reacting.Cancel();
            }
        }

        /// <summary>始めた行動と考えたことに反応する部品を作って始める。</summary>
        /// <param name="parts">きっかけを知らせる部品と、判断に使う記憶を選ぶ部品。</param>
        /// <param name="history">発言の保存先。</param>
        /// <param name="model">反応の判断を頼む AI。</param>
        /// <param name="recorder">話しかけたことを記録する部品。</param>
        /// <param name="cancellationToken">1 日を回すのをやめたら取り消される合図。</param>
        void StartReacting(
            RememberingParts parts, IChatHistoryStore history, ILanguageModel model, ActivityRecorder recorder,
            CancellationToken cancellationToken)
        {
            var stage = new ReactionStage(planKeeper, talkPartner, recorder, CanShowSpeech, ShowSpeech);
            new Reactor(parts.Keeper, parts.ObservationRecall, history, model, stage, () => DateTime.Now, cancellationToken).Start();
        }

        /// <summary>会話の画面が、キャラクターから話しかけた文を出せるかを調べる。</summary>
        bool CanShowSpeech()
        {
            return talkView != null && talkTrunk != null && Camera.main != null && talkView.CanSpeak;
        }

        /// <summary>話しかけた文を、キャラクターの横の吹き出しに出す。</summary>
        /// <param name="speech">話しかけた文。</param>
        void ShowSpeech(string speech)
        {
            talkView.Speak(talkTrunk, Camera.main, speech, talkPartner.ReplyAsync);
        }
    }
}
