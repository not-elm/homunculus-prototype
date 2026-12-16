using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Conversation;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Talk;
using UnityEngine;

namespace Hmcs.App
{
    /// <summary>会話の画面から届いた発言に、キャラクターとして答える相手。会話の部品、ペルソナ、いちばん新しい計画をまとめる。</summary>
    /// <remarks>
    /// 作った時点では、まだ答えられない。<see cref="Use"/> か <see cref="GiveUp"/> が呼ばれるまで、届いた発言は待つ。
    /// 発言の文、返事の文、API キーは、ログに出さない。
    /// </remarks>
    internal sealed class TalkPartner
    {
        const string LogPrefix = "[App]";

        readonly UniTaskCompletionSource settled = new UniTaskCompletionSource();
        Conversationalist conversationalist;
        Persona persona;
        Exception failure;
        DailyPlan plan;
        ReplanJudge judge;
        PlanKeeper planKeeper;
        CancellationToken judgeStop;

        /// <summary>答えるための材料がそろったことを知らせる。待っていた発言に、答え始める。</summary>
        /// <param name="conversationalist">返事を作る、会話の部品。</param>
        /// <param name="persona">返事をするペルソナ。</param>
        internal void Use(Conversationalist conversationalist, Persona persona)
        {
            this.conversationalist = conversationalist ?? throw new ArgumentNullException(nameof(conversationalist));
            this.persona = persona ?? throw new ArgumentNullException(nameof(persona));
            settled.TrySetResult();
        }

        /// <summary>答えるための材料を用意できなかったことを知らせる。待っていた発言も、このあとの発言も、この失敗で終わる。</summary>
        /// <param name="error">用意できなかった理由。</param>
        internal void GiveUp(Exception error)
        {
            if (conversationalist != null) return;

            failure = error ?? throw new ArgumentNullException(nameof(error));
            settled.TrySetResult();
        }

        /// <summary>返事のあとに、計画を変える必要が出たかを判断し、出たら作り直しを頼むようにする。</summary>
        /// <param name="judge">計画を変える必要が出たかを判断する部品。</param>
        /// <param name="planKeeper">作り直しを頼む先の、計画の持ち主。</param>
        /// <param name="judgeStop">判断と作り直しをやめる合図。会話の画面のものではなく、アプリの終わりの合図を渡す。</param>
        internal void JudgeWith(ReplanJudge judge, PlanKeeper planKeeper, CancellationToken judgeStop)
        {
            this.judge = judge ?? throw new ArgumentNullException(nameof(judge));
            this.planKeeper = planKeeper ?? throw new ArgumentNullException(nameof(planKeeper));
            this.judgeStop = judgeStop;
        }

        /// <summary>ペルソナの今日の計画を、新しいものに入れ替える。次の発言から、返事の材料になる。</summary>
        /// <param name="plan">用意された計画。</param>
        internal void UsePlan(DailyPlan plan)
        {
            this.plan = plan;
        }

        /// <summary>発言に、ペルソナと今日の計画を材料にして答える。会話の画面に渡す、返事の処理である。</summary>
        /// <param name="text">利用者が打ったままの文。</param>
        /// <param name="onText">返事の部分を、届いた順に受け取る処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="TalkFailedException">返事を作れなかった。吹き出しに出す知らせの文を持つ。</exception>
        internal async UniTask ReplyAsync(string text, Action<string> onText, CancellationToken cancellationToken)
        {
            try
            {
                await settled.Task.AttachExternalCancellation(cancellationToken);
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();

                var reply = await conversationalist.ReplyAsync(persona, text, plan, onText, cancellationToken);
                StartJudging(reply);
            }
            catch (Exception error) when (NoticeFor(error) is { } notice)
            {
                Debug.LogWarning($"{LogPrefix} 返事を作れなかった（{KindOf(error)}）。");
                throw new TalkFailedException(notice, error);
            }
        }

        /// <summary>出し終えた返事について、計画を変える必要が出たかの判断を、待たずに始める。1 日を回していないか、今日の計画がなければ、始めない。</summary>
        /// <param name="reply">出し終えた返事。</param>
        void StartJudging(ChatUtterance reply)
        {
            if (judge == null || plan == null || !planKeeper.CanRemake) return;

            JudgeAsync(plan, reply).Forget();
        }

        /// <summary>計画を変える必要が出たかを判断し、出たら、その理由で作り直しを頼む。失敗は、種類だけをログに出す。頼み直さない。</summary>
        /// <param name="judged">判断の材料にする計画。</param>
        /// <param name="reply">出し終えた返事。</param>
        async UniTaskVoid JudgeAsync(DailyPlan judged, ChatUtterance reply)
        {
            try
            {
                var reason = await judge.JudgeAsync(persona, judged, reply, judgeStop);
                if (reason == null)
                {
                    Debug.Log($"{LogPrefix} 会話のあとに、計画を変える必要はないと判断した。");
                    return;
                }

                await planKeeper.RemakeForAsync(reason, judgeStop);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                Debug.LogWarning($"{LogPrefix} 計画を変える必要が出たかを、判断できなかった（{KindOf(error)}）。");
            }
        }

        /// <summary>失敗を、吹き出しに出す知らせの文に替える。</summary>
        /// <param name="error">起きた失敗。</param>
        /// <returns>知らせの文。取り消しと、思わぬ失敗は null。</returns>
        static string NoticeFor(Exception error)
        {
            return error switch
            {
                OperationCanceledException => null,
                LlmException { Kind: LlmFailureKind.Temporary } => "返事を受け取れませんでした。少し待ってから、もう一度送ってください。",
                LlmException { Kind: LlmFailureKind.NeedsUserAction } => "AI に接続できません。API キーと利用状況を確かめてください。",
                LlmException => "返事を受け取れませんでした。",
                IOException => "会話を保存できませんでした。",
                ArgumentException => "この文は送れません。使えない文字が入っています。",
                _ => null
            };
        }

        /// <summary>ログに出す、失敗の種類を返す。失敗の文は、発言を含みうるので使わない。</summary>
        /// <param name="error">起きた失敗。</param>
        static string KindOf(Exception error)
        {
            return error is LlmException llm ? $"{nameof(LlmException)}: {llm.Kind}" : error.GetType().Name;
        }
    }
}
