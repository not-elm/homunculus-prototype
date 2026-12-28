using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Conversation;
using Hmcs.Living;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Remembering;
using Hmcs.Talk;
using UnityEngine;

namespace Hmcs.App
{
    /// <summary>会話の画面から届いた発言に、キャラクターとして答え、キャラクターから話しかける相手。会話の部品、ペルソナ、いちばん新しい計画をまとめる。</summary>
    /// <remarks>
    /// 作った時点では、まだ答えられない。キャラクターから話しかけるのは、<see cref="JudgeWith"/> のあとにする。
    /// <see cref="Use"/> か <see cref="GiveUp"/> が呼ばれるまで、届いた発言は待つ。
    /// サインアウトしたら <see cref="Withdraw"/> で取り下げ、もう一度サインインしたら <see cref="Prepare"/> から始め直す。
    /// 発言の文と返事の文は、ログに出さない。
    /// </remarks>
    internal sealed class TalkPartner
    {
        const string LogPrefix = "[App]";

        readonly Func<DateTime> clock;
        UniTaskCompletionSource settled = new UniTaskCompletionSource();
        CancellationTokenSource withdrawal = new CancellationTokenSource();
        Conversationalist conversationalist;
        Persona persona;
        Exception failure;
        DailyPlan plan;
        ReplyJudge judge;
        PlanKeeper planKeeper;
        ConversationMemorizer memorizer;
        CancellationToken judgeStop;

        /// <summary>いちばん新しい話しかけ。利用者が発言したら、忘れる。</summary>
        ChatUtterance unanswered;

        /// <summary>利用者から届いた発言の数。話しかけた文を残している間に届いたかを見るのに使う。</summary>
        int received;

        /// <summary>今の時刻の読み方を決めて作る。</summary>
        /// <param name="clock">今の時刻を、PC の現地の時刻で返す。</param>
        internal TalkPartner(Func<DateTime> clock)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>まだ返事をしていない、キャラクターからの話しかけの文。なければ null。話しかけてから 4 時間たつと、ないことになる。</summary>
        internal string UnansweredSpeech =>
            unanswered != null && clock() - unanswered.Time < TalkView.SpeechLifetime ? unanswered.Text : null;

        /// <summary>答えるための材料がそろったことを知らせる。待っていた発言に、答え始める。</summary>
        /// <param name="conversationalist">返事を作る、会話の部品。</param>
        /// <param name="persona">返事をするペルソナ。</param>
        internal void Use(Conversationalist conversationalist, Persona persona)
        {
            this.conversationalist = conversationalist ?? throw new ArgumentNullException(nameof(conversationalist));
            this.persona = persona ?? throw new ArgumentNullException(nameof(persona));
            failure = null;
            settled.TrySetResult();
        }

        /// <summary>答えるための材料を用意できなかったことを知らせる。待っていた発言も、このあとの発言も、この失敗で終わる。</summary>
        /// <remarks>もう用意できているか、取り下げたあとなら、何もしない。</remarks>
        /// <param name="error">用意できなかった理由。</param>
        internal void GiveUp(Exception error)
        {
            if (conversationalist != null || failure != null) return;

            failure = error ?? throw new ArgumentNullException(nameof(error));
            settled.TrySetResult();
        }

        /// <summary>取り下げたあとで、材料をもう一度用意し始めたことを知らせる。<see cref="Use"/> か <see cref="GiveUp"/> まで、届いた発言は待つ。</summary>
        internal void Prepare()
        {
            if (failure == null) return;

            failure = null;
            settled = new UniTaskCompletionSource();
        }

        /// <summary>サインアウトしたので、会話の相手を取り下げる。待っている発言も、途中の返事も、このあとの発言も、つながりを確かめるよう促す知らせで終わる。</summary>
        internal void Withdraw()
        {
            conversationalist = null;
            persona = null;
            plan = null;
            judge = null;
            unanswered = null;
            failure = new LlmException(LlmFailureKind.NeedsUserAction, "ChatGPT にサインインしていません。");
            settled.TrySetResult();

            var withdrawn = withdrawal;
            withdrawal = new CancellationTokenSource();
            withdrawn.Cancel();
            withdrawn.Dispose();
        }

        /// <summary>
        /// 返事のあとに、会話の区切りと、計画を変える必要が出たかを判断するようにする。
        /// 区切りは会話をまとめる部品に渡し、計画を変える必要が出たら作り直しを頼む。
        /// </summary>
        /// <param name="judge">返事のあとの判断をする部品。</param>
        /// <param name="planKeeper">作り直しを頼む先の、計画の持ち主。</param>
        /// <param name="memorizer">判断した区切りを渡す先の、会話をまとめる部品。</param>
        /// <param name="judgeStop">判断と作り直しをやめる合図。会話の画面のものではなく、アプリの終わりの合図を渡す。</param>
        internal void JudgeWith(
            ReplyJudge judge, PlanKeeper planKeeper, ConversationMemorizer memorizer, CancellationToken judgeStop)
        {
            this.judge = judge ?? throw new ArgumentNullException(nameof(judge));
            this.planKeeper = planKeeper ?? throw new ArgumentNullException(nameof(planKeeper));
            this.memorizer = memorizer ?? throw new ArgumentNullException(nameof(memorizer));
            this.judgeStop = judgeStop;
        }

        /// <summary>ペルソナの今日の計画を、新しいものに入れ替える。次の発言から、返事の材料になる。</summary>
        /// <param name="plan">用意された計画。</param>
        internal void UsePlan(DailyPlan plan)
        {
            this.plan = plan;
        }

        /// <summary>返事をするペルソナを、目標を書き換えたペルソナに替える。次の返事と判断から、新しいペルソナを使う。</summary>
        /// <remarks>もう始まっている返事と判断は、前のペルソナのまま終わる。</remarks>
        /// <param name="persona">目標を書き換えたペルソナ。</param>
        /// <exception cref="InvalidOperationException">まだ <see cref="Use"/> で、ペルソナを受け取っていない。</exception>
        /// <exception cref="ArgumentException">ほかのキャラクターのペルソナである。</exception>
        internal void UsePersona(Persona persona)
        {
            if (persona == null) throw new ArgumentNullException(nameof(persona));
            if (this.persona == null) throw new InvalidOperationException("まだペルソナを受け取っていません。");
            if (persona.Id != this.persona.Id) throw new ArgumentException("ほかのキャラクターのペルソナです。", nameof(persona));

            this.persona = persona;
        }

        /// <summary>発言に、ペルソナと今日の計画を材料にして答える。会話の画面に渡す、返事の処理である。</summary>
        /// <param name="text">利用者が打ったままの文。</param>
        /// <param name="onText">返事の部分を、届いた順に受け取る処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="TalkFailedException">返事を作れなかった。吹き出しに出す知らせの文を持つ。</exception>
        internal async UniTask ReplyAsync(string text, Action<string> onText, CancellationToken cancellationToken)
        {
            received++;
            unanswered = null;
            try
            {
                await settled.Task.AttachExternalCancellation(cancellationToken);
                if (failure != null) ExceptionDispatchInfo.Capture(failure).Throw();

                var reply = await AnswerAsync(text, onText, cancellationToken);
                StartJudging(reply);
            }
            catch (Exception error) when (NoticeFor(error) is { } notice)
            {
                Debug.LogWarning($"{LogPrefix} 返事を作れなかった（{KindOf(error)}）。");
                throw new TalkFailedException(notice, error);
            }
        }

        /// <summary>キャラクターから話しかける。前の会話を区切ってから、文をやり取りに残し、返事を待つ話しかけとして覚える。</summary>
        /// <remarks>返事を作っている間は、終わるのを待つ。前の会話を区切れなくても、話しかける。</remarks>
        /// <param name="text">話しかける文。</param>
        /// <param name="canStillSpeak">番が来たときに、まだ話しかけてよいかを確かめる処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>残した発言。会話の相手がいないか、もう話しかけられなくなっていたら null。</returns>
        /// <exception cref="IOException">発言を保存できない。</exception>
        internal async UniTask<ChatUtterance> SpeakAsync(
            string text, Func<CancellationToken, UniTask<bool>> canStillSpeak, CancellationToken cancellationToken)
        {
            if (conversationalist == null) return null;

            var before = received;
            var speech = await conversationalist.OpenAsync(
                persona, text, token => PrepareToSpeakAsync(canStillSpeak, token), cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (speech != null && before == received) unanswered = speech;
            return speech;
        }

        /// <summary>話しかける番が来たときに、まだ話しかけてよければ、前の会話を区切る。</summary>
        /// <param name="canStillSpeak">まだ話しかけてよいかを確かめる処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>話しかけてよいか。</returns>
        async UniTask<bool> PrepareToSpeakAsync(
            Func<CancellationToken, UniTask<bool>> canStillSpeak, CancellationToken cancellationToken)
        {
            if (!await canStillSpeak(cancellationToken)) return false;

            await memorizer.CloseOpenConversationAsync(cancellationToken);
            return true;
        }

        /// <summary>会話の部品に返事を頼む。途中で取り下げられたら、頼みを取り消し、サインインしていない失敗で終わる。</summary>
        /// <param name="text">利用者が打ったままの文。</param>
        /// <param name="onText">返事の部分を、届いた順に受け取る処理。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask<ChatUtterance> AnswerAsync(string text, Action<string> onText, CancellationToken cancellationToken)
        {
            var withdrawn = withdrawal.Token;
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, withdrawn);
            try
            {
                return await conversationalist.ReplyAsync(persona, text, plan, onText, stop.Token);
            }
            catch (Exception) when (withdrawn.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
            {
                throw new LlmException(LlmFailureKind.NeedsUserAction, "返事の途中で、ChatGPT からサインアウトしました。");
            }
        }

        /// <summary>
        /// 出し終えた返事について、返事のあとの判断を、待たずに始める。
        /// 1 日を回していて、今日の計画があるときだけ、計画を変える必要が出たかも聞く。
        /// </summary>
        /// <param name="reply">出し終えた返事。</param>
        void StartJudging(ChatUtterance reply)
        {
            if (judge == null) return;

            JudgeAsync(planKeeper.CanRemake ? plan : null, reply).Forget();
        }

        /// <summary>
        /// 返事のあとの判断をして、区切りを会話をまとめる部品に渡し、作り直す理由があれば、その理由で作り直しを頼む。
        /// 失敗は、種類だけをログに出す。頼み直さない。
        /// </summary>
        /// <param name="judged">判断の材料にする計画。計画のことを聞かないなら null。</param>
        /// <param name="reply">出し終えた返事。</param>
        async UniTaskVoid JudgeAsync(DailyPlan judged, ChatUtterance reply)
        {
            try
            {
                var judgement = await judge.JudgeAsync(persona, judged, reply, judgeStop);
                LogJudgement(judgement, judged != null);
                memorizer.NoteJudgement(reply, judgement.NewConversationStarted, judgement.ConversationEnded);
                if (judgement.ReplanReason != null) await planKeeper.RemakeForAsync(ReplanTrigger.Conversation, judgement.ReplanReason, judgeStop);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                Debug.LogWarning($"{LogPrefix} 返事のあとの判断ができなかった（{KindOf(error)}）。");
            }
        }

        /// <summary>判断の答えのうち、区切りと、作り直すかどうかだけをログに出す。作り直す理由の文は、AI が書いたので出さない。</summary>
        /// <param name="judgement">判断の答え。</param>
        /// <param name="askedReplan">計画を変える必要が出たかも聞いたか。</param>
        static void LogJudgement(ReplyJudgement judgement, bool askedReplan)
        {
            var replan = !askedReplan ? "聞いていない" : judgement.ReplanReason != null ? "要る" : "要らない";
            Debug.Log(
                $"{LogPrefix} 返事のあとに判断した（新しい会話: {judgement.NewConversationStarted}、" +
                $"会話の終わり: {judgement.ConversationEnded}、計画の作り直し: {replan}）。");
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
                LlmException { Kind: LlmFailureKind.UsageLimitReached } => ConnectionNotices.UsageLimit,
                LlmException { Kind: LlmFailureKind.NeedsUserAction } => ConnectionNotices.NeedsCare,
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
