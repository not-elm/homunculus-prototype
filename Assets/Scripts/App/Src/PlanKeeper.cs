using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Living;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Planning;
using Hmcs.PlanView;
using UnityEngine;

namespace Hmcs.App
{
    /// <summary>キャラクターの計画、今している行動、今日の記録の持ち主。計画の画面に見せ、計画の作り直しを、きっかけによらず、ここで受ける。</summary>
    /// <remarks>
    /// 作った時点では、計画も記録もない。<see cref="Follow"/> で 1 日を回す役につなぐと、知らせを受けて中身を替える。
    /// サインアウトしたら <see cref="Clear"/> で空に戻し、次の 1 日に、もう一度つなぐ。
    /// どのメンバーも、メインスレッドから呼ぶ。理由の文、予定の文、行動の文、記録の文は、ログに出さない。
    /// </remarks>
    internal sealed class PlanKeeper : IPlanSource
    {
        const string LogPrefix = "[App]";

        readonly Func<DateTime> clock;
        DayLoop loop;
        ActivityRecorder recorder;
        IReadOnlyList<ActionStep> scheduled = Array.Empty<ActionStep>();
        IReadOnlyList<PlanStep> steps = Array.Empty<PlanStep>();
        int currentStep = -1;
        IReadOnlyList<ActivityRecord> records = Array.Empty<ActivityRecord>();

        /// <summary><see cref="records"/> が、どの日付の 1 日の記録か。</summary>
        DateTime recordsDate;

        /// <summary>頼んで、まだ終わっていない作り直しの数。</summary>
        int remaking;

        /// <summary>いちばん新しい計画に替わる前の計画。作り直す前の、これからの予定を数えるために覚える。</summary>
        DailyPlan replaced;

        /// <summary>今の時刻の読み方を決めて作る。</summary>
        /// <param name="clock">今の時刻を、PC の現地の時刻で返す。</param>
        internal PlanKeeper(Func<DateTime> clock)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            recordsDate = DailyPlan.DateAt(clock());
        }

        /// <inheritdoc />
        /// <remarks>1 日が止まったあとも、残す。</remarks>
        public DailyPlan Plan { get; private set; }

        /// <inheritdoc />
        /// <remarks>計画の日が終わって、次の計画がまだないときは、偽である。</remarks>
        public bool CanRemake => IsDayRunning && Plan != null && clock() < DailyPlan.EndOf(Plan.Date);

        /// <inheritdoc />
        public bool IsRemaking => remaking > 0;

        /// <inheritdoc />
        /// <remarks>1 日が止まっている間は、空である。</remarks>
        public IReadOnlyList<PlanStep> Steps => IsDayRunning ? steps : Array.Empty<PlanStep>();

        /// <inheritdoc />
        public int CurrentStep => IsDayRunning ? currentStep : -1;

        /// <summary>今している行動。1 日が止まっているか、行動と行動の間なら null。</summary>
        internal ActionStep CurrentAction => CurrentStep >= 0 ? scheduled[CurrentStep] : null;

        /// <inheritdoc />
        public IReadOnlyList<ActivityRecord> Records
        {
            get
            {
                DropRecordsOfPastDays();
                return records;
            }
        }

        /// <inheritdoc />
        /// <remarks>1 日が止まっている間は、null である。</remarks>
        public ActivityRecord RunningStart => IsDayRunning ? recorder.RunningStart : null;

        bool IsDayRunning => loop != null && loop.IsRunning;

        /// <summary>今日の記録を、保存先から読む。1 日を回し始める前に、1 回呼ぶ。</summary>
        /// <remarks>回し始めてから読むと、読んでいる間に足された記録が、読んだ結果にも入り、2 回出る。</remarks>
        /// <param name="store">記録の保存先。</param>
        /// <param name="personaId">記録を読むキャラクターの ID。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="IOException">保存先を読めない。または、保存されている値が記録の決まりに合わない。</exception>
        internal async UniTask LoadAsync(IActivityLogStore store, Guid personaId, CancellationToken cancellationToken)
        {
            var date = DailyPlan.DateAt(clock());
            records = await store.ReadAsync(personaId, StartOf(date), DailyPlan.EndOf(date), cancellationToken);
            recordsDate = date;
        }

        /// <summary>1 日を回す役と、記録する部品につなぐ。計画、行動の並び、今の行動、記録を、知らせで受け取る。</summary>
        /// <param name="loop">キャラクターの 1 日を回す役。</param>
        /// <param name="recorder">起きたことを記録する部品。</param>
        internal void Follow(DayLoop loop, ActivityRecorder recorder)
        {
            this.loop = loop ?? throw new ArgumentNullException(nameof(loop));
            this.recorder = recorder ?? throw new ArgumentNullException(nameof(recorder));
            loop.PlanReady += UsePlan;
            loop.ScheduleReady += UseSchedule;
            loop.StepStarted += StartStep;
            loop.StepEnded += EndStep;
            recorder.Recorded += AddRecord;
        }

        /// <summary>つないでいた 1 日から離れ、計画、行動、記録を空に戻す。つないでいなくても、呼んでよい。</summary>
        /// <remarks>途中の作り直しは、数に入れたまま残す。それぞれが終わるときに、自分のぶんを数から引く。</remarks>
        internal void Clear()
        {
            Unfollow();
            Plan = null;
            replaced = null;
            scheduled = Array.Empty<ActionStep>();
            steps = Array.Empty<PlanStep>();
            currentStep = -1;
            records = Array.Empty<ActivityRecord>();
        }

        void Unfollow()
        {
            if (loop == null) return;

            loop.PlanReady -= UsePlan;
            loop.ScheduleReady -= UseSchedule;
            loop.StepStarted -= StartStep;
            loop.StepEnded -= EndStep;
            recorder.Recorded -= AddRecord;
            loop = null;
            recorder = null;
        }

        /// <inheritdoc />
        public async UniTask RemakeAsync(CancellationToken cancellationToken)
        {
            try
            {
                await RemakeFromAsync(ReplanTrigger.UserRequest, null, cancellationToken);
            }
            catch (Exception error) when (NoticeFor(error) is { } notice)
            {
                throw new PlanRemakeFailedException(notice, error);
            }
        }

        /// <summary>会話や反応の中で出た理由を付けて、計画の、今の時刻より後を作り直す。AI と保存の失敗、断られた頼みは、ログに出して、投げない。</summary>
        /// <remarks>取り消しと、思わぬ失敗は、そのまま通す。</remarks>
        /// <param name="trigger">作り直すことになった、きっかけ。</param>
        /// <param name="reason">作り直す理由の文。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <exception cref="OperationCanceledException">取り消された。</exception>
        internal async UniTask RemakeForAsync(ReplanTrigger trigger, string reason, CancellationToken cancellationToken)
        {
            try
            {
                await RemakeFromAsync(trigger, reason, cancellationToken);
            }
            catch (Exception error) when (NoticeFor(error) != null)
            {
                // NOTE: 失敗は、RemakeFromAsync がログに出してある。会話や反応から始まった作り直しの失敗は、画面には知らせない。
            }
        }

        /// <summary>作り直しを頼み、終わり方を、ログと記録に残す。頼んでいる間は、作り直している数に入れる。</summary>
        /// <param name="trigger">作り直すことになった、きっかけ。</param>
        /// <param name="reason">作り直す理由の文。なければ null。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask RemakeFromAsync(ReplanTrigger trigger, string reason, CancellationToken cancellationToken)
        {
            var requestedAt = clock();
            remaking++;
            Debug.Log($"{LogPrefix} 計画の作り直しを頼んだ（きっかけ: {Describe(trigger)}）。");
            DailyPlan remade;
            try
            {
                remade = await AskLoopAsync(reason, cancellationToken);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                ReportFailure(error);
                throw;
            }
            finally
            {
                remaking--;
            }

            ReportRemade(trigger, reason, remade, requestedAt);
        }

        /// <summary>1 日を回す役に、作り直しを頼む。つないでいなければ、回していないときと同じ例外で断る。</summary>
        /// <param name="reason">作り直す理由の文。なければ null。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        UniTask<DailyPlan> AskLoopAsync(string reason, CancellationToken cancellationToken)
        {
            if (loop == null) throw new InvalidOperationException("1 日を回していません。");

            return loop.ReplanAsync(reason, cancellationToken);
        }

        /// <summary>作り直しが成功で終わったことを、ログに出し、乗り換えたなら、記録を頼む。</summary>
        /// <remarks>
        /// 作り直す前の予定は、この計画に替わる前の計画から数える。作り直しが重なったとき、あとの作り直しは、
        /// 頼んだときの計画ではなく、先の作り直しの結果を、作り直している。
        /// </remarks>
        /// <param name="trigger">作り直すことになった、きっかけ。</param>
        /// <param name="reason">作り直す理由の文。なければ null。</param>
        /// <param name="remade">乗り換えた計画。作り直さなかったら null。</param>
        /// <param name="requestedAt">作り直しを頼んだ時刻。</param>
        void ReportRemade(ReplanTrigger trigger, string reason, DailyPlan remade, DateTime requestedAt)
        {
            if (remade == null)
            {
                Debug.Log($"{LogPrefix} 計画を作り直さなかった。今日の計画がないか、答えが届く前に 1 日が終わった。");
                return;
            }

            Debug.Log($"{LogPrefix} 計画を作り直した: 予定は {remade.Entries.Count} 個。");
            recorder.RecordRemade(trigger, reason, CountAhead(replaced, requestedAt), remade, requestedAt);
        }

        /// <summary>作り直しが失敗で終わったことを、種類だけ、ログに出し、記録を頼む。</summary>
        /// <remarks>
        /// 1 日を回していなくて断られたとき（<see cref="InvalidOperationException"/>）は、作り直しを始めていないので、記録を頼まない。
        /// 計画がないときも、誰の記録かが決まらないので、頼まない。計画は、1 日を回す役につないだあとにだけ届く。
        /// </remarks>
        /// <param name="error">起きた失敗。</param>
        void ReportFailure(Exception error)
        {
            Debug.LogWarning($"{LogPrefix} 計画を作り直せなかった（{KindOf(error)}）。");
            if (Plan != null && !(error is InvalidOperationException)) recorder.RecordRemakeFailed(Plan.PersonaId);
        }

        /// <summary>計画の、その時刻より後に始まる予定を数える。秒は切り捨てて比べる。記録する部品と、同じ数え方である。</summary>
        /// <param name="plan">数える計画。なければ null。</param>
        /// <param name="time">比べる時刻。</param>
        static int CountAhead(DailyPlan plan, DateTime time)
        {
            if (plan == null) return 0;

            var minute = time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));
            return plan.Entries.Count(entry => entry.Start >= minute);
        }

        /// <summary>失敗を、計画の画面に出す知らせの文に替える。</summary>
        /// <param name="error">起きた失敗。</param>
        /// <returns>知らせの文。取り消しと、思わぬ失敗は null。</returns>
        static string NoticeFor(Exception error)
        {
            return error switch
            {
                OperationCanceledException => null,
                LlmException { Kind: LlmFailureKind.Temporary } => "計画を作り直せませんでした。少し待ってから、もう一度試してください。",
                LlmException { Kind: LlmFailureKind.UsageLimitReached } => ConnectionNotices.UsageLimit,
                LlmException { Kind: LlmFailureKind.NeedsUserAction } => ConnectionNotices.NeedsCare,
                LlmException => "計画を作り直せませんでした。",
                IOException => "計画を保存できませんでした。",
                InvalidOperationException => "今は、計画を作り直せません。",
                _ => null
            };
        }

        /// <summary>ログに出す、失敗の種類を返す。失敗の文は、予定の文を含みうるので使わない。</summary>
        /// <param name="error">起きた失敗。</param>
        static string KindOf(Exception error)
        {
            return error is LlmException llm ? $"{nameof(LlmException)}: {llm.Kind}" : error.GetType().Name;
        }

        static string Describe(ReplanTrigger trigger)
        {
            return trigger switch
            {
                ReplanTrigger.Conversation => "会話",
                ReplanTrigger.UserRequest => "利用者の操作",
                ReplanTrigger.Reaction => "反応",
                _ => throw new ArgumentOutOfRangeException(nameof(trigger))
            };
        }

        /// <summary>計画を、用意されたものに入れ替える。今の行動は、していないことにする。</summary>
        /// <remarks>
        /// 作り直した計画に乗り換えるとき、1 日を回す役は、実行中の行動を止めるが、終わったとは知らせない。
        /// 行動の並びは、次に予定を分けるまで残す。画面は、今の予定のものでない並びを使わない。
        /// </remarks>
        /// <param name="plan">用意された計画。</param>
        void UsePlan(DailyPlan plan)
        {
            replaced = Plan;
            Plan = plan;
            currentStep = -1;
        }

        void UseSchedule(ActionSchedule schedule)
        {
            scheduled = schedule.Steps;
            steps = schedule.Steps.Select(step => new PlanStep(step.Start, step.End, step.Detail)).ToArray();
            currentStep = -1;
        }

        void StartStep(ActionStep step)
        {
            currentStep = IndexOf(scheduled, step);
        }

        void EndStep(ActionStep step, ActionResult result)
        {
            currentStep = -1;
        }

        static int IndexOf(IReadOnlyList<ActionStep> steps, ActionStep step)
        {
            for (var index = 0; index < steps.Count; index++)
            {
                if (ReferenceEquals(steps[index], step)) return index;
            }

            return -1;
        }

        /// <summary>記録を、起きた時刻の順の所に足す。今日より前の記録は、足さない。</summary>
        /// <remarks>記録は、作った時刻の順に届くが、読み込んだ記録と混ざっても崩れないように、時刻で並べる。</remarks>
        /// <param name="record">足された記録。</param>
        void AddRecord(ActivityRecord record)
        {
            DropRecordsOfPastDays();
            if (record.Time < StartOf(recordsDate)) return;

            var later = records.Count(kept => kept.Time <= record.Time);
            records = records.Take(later).Append(record).Concat(records.Skip(later)).ToArray();
        }

        /// <summary>日が変わっていたら、前の日の記録を除く。変わっていなければ、何もしない。</summary>
        void DropRecordsOfPastDays()
        {
            var date = DailyPlan.DateAt(clock());
            if (date == recordsDate) return;

            recordsDate = date;
            records = records.Where(record => record.Time >= StartOf(date)).ToArray();
        }

        /// <summary>その日付の 1 日が始まる時刻、つまり午前 4 時を返す。</summary>
        /// <param name="date">1 日が始まる日の日付。</param>
        static DateTime StartOf(DateTime date)
        {
            return DailyPlan.EndOf(date).AddDays(-1);
        }
    }
}
