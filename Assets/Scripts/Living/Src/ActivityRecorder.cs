using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Memory;
using Hmcs.Planning;
using Hmcs.Remembering;
using UnityEngine;

namespace Hmcs.Living
{
    /// <summary>1 日を回している間に起きたことを、記録にして、保存先に足す。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。知らせも、メインスレッドで起きる。
    /// 記録は、作ったらすぐに <see cref="Recorded"/> で知らせ、保存は、待たずに、作った順に 1 つずつ行う。
    /// 保存に失敗しても、例外を投げない。開発用のログに、記録の種類までを出して、次へ進む。
    /// 行動は、始めたときと終えたときに、表示名で 1 件ずつ記録する。行動の「することの文」は、記録に入れない。
    /// </remarks>
    public sealed class ActivityRecorder
    {
        const string LogPrefix = "[Living]";
        const string StartedMark = "開始: ";
        const string EndedMark = "終了: ";
        const string Finished = "終えた";
        const string Failed = "失敗した";
        const string Abandoned = "途中でやめた";
        const string PlanCreated = "今日の計画を作った";
        const string PlanRemade = "計画を作り直した";
        const string RemakeFailed = "計画を作り直せなかった";
        const string KeepsCurrentPlan = "今の計画を続ける";
        const string FromConversation = "会話から";
        const string FromUserRequest = "「作り直す」から";
        const string FromReaction = "自分から";
        const string Spoken = "話しかけた";
        const string NextDayMark = "翌 ";
        const string GoalRevised = "目標を書き換えた";
        const string PreviousGoalLabel = "前の目標";
        const string NewGoalLabel = "新しい目標";
        const string Unspecified = "指定なし";

        readonly IActivityLogStore store;
        readonly Func<DateTime> clock;
        readonly Queue<ActivityRecord> unsaved = new Queue<ActivityRecord>();

        /// <summary>行動の記録を付ける、キャラクターの ID。計画が用意されるたびに覚える。</summary>
        Guid personaId;

        /// <summary>始めたまま、まだ終わっていない行動。なければ null。</summary>
        ActionStep running;

        /// <summary><see cref="running"/> を始めたと知らされたときの、時計の時刻。</summary>
        DateTime runningSince;

        bool saving;

        /// <summary>記録の保存先と、時計から作る。保存先は閉じない。</summary>
        /// <param name="store">記録の保存先。</param>
        /// <param name="clock">PC の現地の時刻を返す。記録を作るたびに呼ぶ。</param>
        public ActivityRecorder(IActivityLogStore store, Func<DateTime> clock)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>記録を作った。保存が終わるのを待たずに、作った順に起きる。</summary>
        public event Action<ActivityRecord> Recorded;

        /// <summary>今している行動の、始めたことの記録。行動をしていないか、その記録を作れなかったときは null。</summary>
        /// <remarks>
        /// 始めたことの記録を <see cref="Recorded"/> で知らせる前に入れ、終わりを記録して知らせる前に null に戻す。
        /// 起動し直す前に始めた行動の記録は、持たない。
        /// </remarks>
        public ActivityRecord RunningStart { get; private set; }

        /// <summary>計画を作る部品と、1 日を回す役の知らせを受け取り始める。</summary>
        /// <param name="planner">計画を作る部品。計画を新しく作ったことを受け取る。</param>
        /// <param name="loop">1 日を回す役。行動の始まりと終わり、計画の乗り換えを受け取る。</param>
        public void Follow(DailyPlanner planner, DayLoop loop)
        {
            if (planner == null) throw new ArgumentNullException(nameof(planner));
            if (loop == null) throw new ArgumentNullException(nameof(loop));

            planner.PlanCreated += RecordCreated;
            loop.PlanReady += NoticePlan;
            loop.StepStarted += NoticeStart;
            loop.StepEnded += RecordEnd;
        }

        /// <summary>目標を書き換える部品の知らせを受け取り始める。目標を書き換えて保存するたびに、人物像の記録を足す。</summary>
        /// <param name="reviser">目標を書き換える部品。</param>
        public void Follow(GoalReviser reviser)
        {
            if (reviser == null) throw new ArgumentNullException(nameof(reviser));

            reviser.Revised += RecordRevised;
        }

        /// <summary>計画を作り直して、乗り換えたことを記録する。</summary>
        /// <param name="trigger">作り直すことになった、きっかけ。</param>
        /// <param name="reason">作り直した理由の文。null か空白だけなら、詳しい中身に入れない。</param>
        /// <param name="remainingBefore">作り直す前の計画の、頼んだ時刻より後に始まる予定の数。</param>
        /// <param name="plan">乗り換えた計画。</param>
        /// <param name="requestedAt">作り直しを頼んだ時刻。PC の現地の時刻で渡す。</param>
        /// <exception cref="ArgumentNullException">計画がない。</exception>
        /// <exception cref="ArgumentOutOfRangeException">きっかけが決まっていない値である。または、予定の数が負である。</exception>
        public void RecordRemade(
            ReplanTrigger trigger, string reason, int remainingBefore, DailyPlan plan, DateTime requestedAt)
        {
            if (plan == null) throw new ArgumentNullException(nameof(plan));
            if (remainingBefore < 0) throw new ArgumentOutOfRangeException(nameof(remainingBefore));

            var start = ToWholeMinute(requestedAt);
            var ahead = plan.Entries.Where(entry => entry.Start >= start).ToArray();
            var note = $"{Describe(trigger)}・残り {remainingBefore} 件 → {ahead.Length} 件";
            Add(ActivityKinds.Plan, () => new ActivityRecord(
                plan.PersonaId, Now(), ActivityKinds.Plan, ActivityTone.Normal, PlanRemade, note,
                ToReasonDetail(reason).Concat(ToDetails(ahead, plan.Date)).ToArray()));
        }

        /// <summary>頼んだ作り直しが、失敗で終わったことを記録する。</summary>
        /// <param name="personaId">計画を作り直そうとしたキャラクターの ID。</param>
        public void RecordRemakeFailed(Guid personaId)
        {
            Add(ActivityKinds.Plan, () => new ActivityRecord(
                personaId, Now(), ActivityKinds.Plan, ActivityTone.Quiet, RemakeFailed, KeepsCurrentPlan, null));
        }

        /// <summary>キャラクターが、自分から利用者に話しかけたことを記録する。</summary>
        /// <param name="speech">話しかけた発言。起きた時刻は、この発言の時刻にする。</param>
        public void RecordSpoken(ChatUtterance speech)
        {
            if (speech == null) throw new ArgumentNullException(nameof(speech));

            Add(ActivityKinds.Reaction, () => new ActivityRecord(
                speech.PersonaId, ToWholeMinute(speech.Time), ActivityKinds.Reaction, ActivityTone.Normal, Spoken, "",
                new[] { new ActivityDetail("", speech.Text) }));
        }

        /// <summary>実行中の行動が書いた文を、そのまま要約にして記録する。行動をしていなければ、文を見ずに、何もしない。</summary>
        /// <remarks>
        /// 行動に渡すものから、行動を実行している間に呼ばれる。乗り換えで終わりを記録した行動が、止まるまでの間に書いた文は、ここで落ちる。
        /// 文が決まりに合わないときは、記録を作らずに、例外を呼んだ側へ返す。保存の失敗は、返さない。
        /// </remarks>
        /// <param name="text">行動が書いた文。</param>
        /// <exception cref="ArgumentException">文が null、空、空白だけのどれかか、保存できない文字を含んでいる。</exception>
        public void RecordNote(string text)
        {
            if (running == null) return;

            Publish(CreateNote(text));
        }

        /// <summary>行動が書いた文の記録を作る。</summary>
        /// <param name="text">行動が書いた文。</param>
        /// <exception cref="ArgumentException">文が決まりに合わない。引数の名前は <paramref name="text"/> にする。</exception>
        ActivityRecord CreateNote(string text)
        {
            try
            {
                return new ActivityRecord(personaId, Now(), ActivityKinds.ActionNote, ActivityTone.Normal, text, "", null);
            }
            catch (ArgumentException error)
            {
                throw new ArgumentException("ログに書く文は、空や空白だけにできず、保存できない文字（NUL、対になっていないサロゲート）も使えません。", nameof(text), error);
            }
        }

        /// <summary>記録に付ける、今の時刻。秒を切り捨てる。</summary>
        DateTime Now()
        {
            return ToWholeMinute(clock());
        }

        static string Describe(ReplanTrigger trigger)
        {
            return trigger switch
            {
                ReplanTrigger.Conversation => FromConversation,
                ReplanTrigger.UserRequest => FromUserRequest,
                ReplanTrigger.Reaction => FromReaction,
                _ => throw new ArgumentOutOfRangeException(nameof(trigger))
            };
        }

        static DateTime ToWholeMinute(DateTime time)
        {
            return time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));
        }

        static IEnumerable<ActivityDetail> ToReasonDetail(string reason)
        {
            return string.IsNullOrWhiteSpace(reason)
                ? Enumerable.Empty<ActivityDetail>()
                : new[] { new ActivityDetail("", reason.Trim()) };
        }

        /// <summary>予定を、始まる時刻を見出しにした、詳しい中身にする。</summary>
        /// <param name="entries">詳しい中身にする予定。</param>
        /// <param name="date">計画の日付。次の日に始まる予定を見分ける。</param>
        static IEnumerable<ActivityDetail> ToDetails(IEnumerable<PlanEntry> entries, DateTime date)
        {
            return entries.Select(entry => new ActivityDetail(ToLabel(entry.Start, date), entry.Activity));
        }

        static string ToLabel(DateTime start, DateTime date)
        {
            return start.Date > date.Date ? $"{NextDayMark}{start:HH:mm}" : $"{start:HH:mm}";
        }

        /// <summary>目標を書き換えたことを記録する。</summary>
        /// <param name="revision">保存した、書き換えの記録。</param>
        /// <param name="persona">新しい目標のペルソナ。</param>
        void RecordRevised(GoalRevision revision, Persona persona)
        {
            Add(ActivityKinds.Persona, () => CreateRevised(revision));
        }

        /// <summary>目標を書き換えたことの記録を、書き換えた時刻で作る。詳しい中身は、前の目標と新しい目標である。</summary>
        /// <remarks>前の目標が空か空白だけなら、詳しい中身の文を空にできないので、「指定なし」と書く。</remarks>
        /// <param name="revision">保存した、書き換えの記録。</param>
        static ActivityRecord CreateRevised(GoalRevision revision)
        {
            var previous = string.IsNullOrWhiteSpace(revision.PreviousGoal) ? Unspecified : revision.PreviousGoal;
            var details = new[]
            {
                new ActivityDetail(PreviousGoalLabel, previous), new ActivityDetail(NewGoalLabel, revision.Goal)
            };
            return new ActivityRecord(
                revision.PersonaId, ToWholeMinute(revision.RevisedAt), ActivityKinds.Persona, ActivityTone.Normal,
                GoalRevised, "", details);
        }

        void RecordCreated(DailyPlan plan)
        {
            var note = $"予定 {plan.Entries.Count} 件";
            Add(ActivityKinds.Plan, () => new ActivityRecord(
                plan.PersonaId, Now(), ActivityKinds.Plan, ActivityTone.Normal, PlanCreated, note,
                ToDetails(plan.Entries, plan.Date).ToArray()));
        }

        /// <summary>計画が用意されたことを受け取る。行動の途中なら、乗り換えで止められる行動として、その終わりを記録する。</summary>
        /// <remarks>乗り換えのときは、行動を止める合図より先に、計画が用意されたと知らされる。止めた行動が終わったとは、知らされない。</remarks>
        /// <param name="plan">用意された計画。</param>
        void NoticePlan(DailyPlan plan)
        {
            personaId = plan.PersonaId;
            if (running == null) return;

            RecordStep(ActivityTone.Quiet, $"{Abandoned}・{DescribeTimeTaken()}");
        }

        /// <summary>行動を始めたことを受け取り、その行動を覚えて、始めたことを記録する。</summary>
        /// <param name="step">始めた行動。</param>
        void NoticeStart(ActionStep step)
        {
            running = step;
            runningSince = clock();
            RunningStart = null;
            if (!TryCreate(ActivityKinds.Action, () => CreateStart(step), out var record)) return;

            RunningStart = record;
            Publish(record);
        }

        /// <summary>覚えている行動を始めたことの記録を作る。時刻は、始めた時刻である。</summary>
        /// <param name="step">始めた行動。</param>
        ActivityRecord CreateStart(ActionStep step)
        {
            return new ActivityRecord(
                personaId, ToWholeMinute(runningSince), ActivityKinds.Action, ActivityTone.Normal,
                $"{StartedMark}{step.Action.DisplayName}", "", null);
        }

        void RecordEnd(ActionStep step, ActionResult result)
        {
            if (!ReferenceEquals(step, running)) return;

            if (result.Outcome == ActionOutcome.Failed) RecordStep(ActivityTone.Failed, Failed);
            else RecordStep(ActivityTone.Normal, $"{Finished}・{DescribeTimeTaken()}");
        }

        /// <summary>覚えている行動の終わりを、今の時刻で記録して、忘れる。</summary>
        /// <param name="tone">記録の調子。</param>
        /// <param name="note">記録の補足。</param>
        void RecordStep(ActivityTone tone, string note)
        {
            var step = running;
            running = null;
            RunningStart = null;
            Add(ActivityKinds.Action, () => new ActivityRecord(
                personaId, Now(), ActivityKinds.Action, tone, $"{EndedMark}{step.Action.DisplayName}", note, null));
        }

        /// <summary>覚えている行動を始めてから今までの時間を、分を切り捨てて、文にする。</summary>
        string DescribeTimeTaken()
        {
            var minutes = (int)Math.Floor((clock() - runningSince).TotalMinutes);
            if (minutes < 1) return "1 分未満";
            if (minutes < 60) return $"{minutes} 分";

            return minutes % 60 == 0 ? $"{minutes / 60} 時間" : $"{minutes / 60} 時間 {minutes % 60} 分";
        }

        /// <summary>記録を作り、知らせて、保存の順番に並べる。記録を作れなければ、ログに種類を出して、何もしない。</summary>
        /// <remarks>AI が書いた文と、行動の表示名には、保存できない文字が入りうる。記録を作れなくても、1 日を回すのは止めない。</remarks>
        /// <param name="kind">作る記録の種類。作れなかったときに、ログに出す。</param>
        /// <param name="create">記録を作る処理。</param>
        void Add(string kind, Func<ActivityRecord> create)
        {
            if (TryCreate(kind, create, out var record)) Publish(record);
        }

        /// <summary>作った記録を知らせて、保存の順番に並べる。保存は待たない。</summary>
        /// <param name="record">作った記録。</param>
        void Publish(ActivityRecord record)
        {
            Recorded?.Invoke(record);
            unsaved.Enqueue(record);
            if (!saving) SaveUnsavedAsync().Forget();
        }

        static bool TryCreate(string kind, Func<ActivityRecord> create, out ActivityRecord record)
        {
            try
            {
                record = create();
                return true;
            }
            catch (ArgumentException error)
            {
                // NOTE: 例外の文には、記録の文が入りうるので、型の名前だけを出す。
                Debug.LogWarning($"{LogPrefix} 記録を作れなかった（種類: {kind}、{error.GetType().Name}）。");
                record = null;
                return false;
            }
        }

        async UniTaskVoid SaveUnsavedAsync()
        {
            saving = true;
            try
            {
                while (unsaved.Count > 0) await SaveAsync(unsaved.Dequeue());
            }
            finally
            {
                saving = false;
            }
        }

        /// <summary>記録を 1 つ保存する。保存できなくても、例外を投げない。</summary>
        /// <param name="record">保存する記録。</param>
        async UniTask SaveAsync(ActivityRecord record)
        {
            try
            {
                await store.AppendAsync(record, CancellationToken.None);
            }
            catch (Exception error)
            {
                // NOTE: 例外の文には、記録の文が入りうるので、型の名前だけを出す。
                Debug.LogWarning($"{LogPrefix} 記録を保存できなかった（種類: {record.Kind}、{error.GetType().Name}）。");
            }
        }
    }
}
