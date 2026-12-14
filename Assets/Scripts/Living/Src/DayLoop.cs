using System;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Planning;

namespace Hmcs.Living
{
    /// <summary>キャラクター 1 人の 1 日を回す。計画を用意し、今の予定を行動に分け、行動を順に実行することを、止められるまで続ける。</summary>
    /// <remarks>
    /// どのメンバーもメインスレッドから呼ぶ。知らせも、メインスレッドで起きる。
    /// 回している間は、渡した <see cref="ActionRunner"/> に、ほかから実行を頼まない。
    /// 複数のキャラクターを回すときは、キャラクターごとに、これと <see cref="ActionRunner"/> を作る。
    /// </remarks>
    public sealed class DayLoop
    {
        readonly DailyPlanner planner;
        readonly PlanDecomposer decomposer;
        readonly ActionRegistry actions;
        readonly ActionRunner runner;
        readonly Func<DateTime> clock;
        readonly RetryPace pace = new RetryPace();

        /// <summary>計画を作る部品、予定を分ける部品、行動の登録簿、行動を実行する部品、時計から作る。どれも閉じない。</summary>
        /// <param name="planner">計画を作る部品。</param>
        /// <param name="decomposer">予定を、行動の並びに分ける部品。</param>
        /// <param name="actions">行動の登録簿。</param>
        /// <param name="runner">行動を実行する部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。待っている間は、毎フレーム呼ぶ。</param>
        public DayLoop(
            DailyPlanner planner,
            PlanDecomposer decomposer,
            ActionRegistry actions,
            ActionRunner runner,
            Func<DateTime> clock)
        {
            this.planner = planner ?? throw new ArgumentNullException(nameof(planner));
            this.decomposer = decomposer ?? throw new ArgumentNullException(nameof(decomposer));
            this.actions = actions ?? throw new ArgumentNullException(nameof(actions));
            this.runner = runner ?? throw new ArgumentNullException(nameof(runner));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>計画を用意した。回し始めたときと、日が変わったときに起きる。</summary>
        public event Action<DailyPlan> PlanReady;

        /// <summary>予定を、行動の並びに分けた。</summary>
        public event Action<ActionSchedule> ScheduleReady;

        /// <summary>行動を始める。終わりの時刻が過ぎていて飛ばした行動では、起きない。</summary>
        public event Action<ActionStep> StepStarted;

        /// <summary>行動が終わった。終わり方と、行動が投げた例外は、結果に入っている。</summary>
        public event Action<ActionStep, ActionResult> StepEnded;

        /// <summary>AI に頼めなかったので、頼み直しを待つ。失敗と、次に頼む時刻を渡す。</summary>
        public event Action<LlmException, DateTime> RetryScheduled;

        /// <summary>1 日を回していて、まだ終わっていないか。</summary>
        public bool IsRunning { get; private set; }

        /// <summary>ペルソナの 1 日を回す。取り消されるか、直らない失敗が起きるまで、終わらない。</summary>
        /// <remarks>
        /// AI への頼みが、待てば直る失敗か、使えない答えで終わったときは、間を空けて頼み直す。
        /// 取り消されたら、実行中の行動が終わるのを待ってから、<see cref="OperationCanceledException"/> で終わる。
        /// 知らせを受け取る処理が例外を投げたときも、その例外で終わる。終わったあとは、もう一度呼べる。
        /// </remarks>
        /// <param name="persona">1 日を回すペルソナ。</param>
        /// <param name="cancellationToken">1 日を止めるための、取り消しの合図。</param>
        /// <exception cref="ArgumentNullException">ペルソナがない。</exception>
        /// <exception cref="InvalidOperationException">
        /// メインスレッドの外から呼んだ。すでに回している。または、行動が 1 つも登録されていない。
        /// </exception>
        /// <exception cref="LlmException">AI に頼めず、待っても直らない。利用者の手当てが要るか、頼み方が誤っている。</exception>
        /// <exception cref="IOException">計画の保存先を使えない。</exception>
        public async UniTask RunAsync(Persona persona, CancellationToken cancellationToken)
        {
            RequireMainThread();
            if (persona == null) throw new ArgumentNullException(nameof(persona));

            RequireIdle();
            RequireActions();
            cancellationToken.ThrowIfCancellationRequested();

            IsRunning = true;
            try
            {
                pace.Reset();
                await LiveAsync(persona, cancellationToken);
            }
            finally
            {
                IsRunning = false;
            }
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("1 日を回すのは、メインスレッドから頼んでください。");
        }

        void RequireIdle()
        {
            if (IsRunning) throw new InvalidOperationException("すでに 1 日を回しています。止めてから頼んでください。");
        }

        void RequireActions()
        {
            if (actions.All.Count == 0) throw new InvalidOperationException("行動が 1 つも登録されていません。");
        }

        /// <summary>そのときの時刻から、するべきことを決め直すことを、くり返す。</summary>
        /// <param name="persona">1 日を回すペルソナ。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask LiveAsync(Persona persona, CancellationToken cancellationToken)
        {
            DailyPlan plan = null;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var now = clock();
                if (plan == null || now >= plan.End) plan = await PrepareAsync(persona, now, cancellationToken);
                else if (now < plan.Entries[0].Start) await WaitUntilAsync(plan.Entries[0].Start, cancellationToken);
                else await FollowEntryAsync(persona, plan, now, cancellationToken);
            }
        }

        /// <summary>その時刻の 1 日の計画を用意する。</summary>
        /// <param name="persona">計画を立てるペルソナ。</param>
        /// <param name="now">今の時刻。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>用意した計画。頼み直しを待ったなら null。</returns>
        async UniTask<DailyPlan> PrepareAsync(Persona persona, DateTime now, CancellationToken cancellationToken)
        {
            var abilities = actions.All.Select(action => action.Description).ToArray();
            var plan = await AskAsync(
                () => planner.GetOrCreateAsync(persona, abilities, now, cancellationToken), cancellationToken);
            if (plan != null) PlanReady?.Invoke(plan);

            return plan;
        }

        /// <summary>その時刻を含む予定を、行動の並びに分け、並びの行動を順に実行する。</summary>
        /// <param name="persona">予定を持つペルソナ。</param>
        /// <param name="plan">今の時刻を含む計画。</param>
        /// <param name="now">今の時刻。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask FollowEntryAsync(Persona persona, DailyPlan plan, DateTime now, CancellationToken cancellationToken)
        {
            var schedule = await AskAsync(
                () => decomposer.DecomposeAsync(persona, plan, actions.All, now, cancellationToken), cancellationToken);
            if (schedule == null) return;

            ScheduleReady?.Invoke(schedule);
            foreach (var step in schedule.Steps) await PerformAsync(step, cancellationToken);
        }

        /// <summary>AI に頼む。頼み直せる失敗なら、間を空けて待ってから、null を返す。</summary>
        /// <remarks>待ったあとは、同じ頼みを送り直さない。待っている間に、予定や日が変わっているかもしれない。</remarks>
        /// <param name="ask">AI に頼む処理。</param>
        /// <param name="cancellationToken">頼み直しを待つのをやめるための、取り消しの合図。</param>
        async UniTask<T> AskAsync<T>(Func<UniTask<T>> ask, CancellationToken cancellationToken) where T : class
        {
            try
            {
                var answer = await ask();
                pace.Reset();
                return answer;
            }
            catch (LlmException error) when (IsWorthRetrying(error))
            {
                await WaitToRetryAsync(error, cancellationToken);
                return null;
            }
        }

        static bool IsWorthRetrying(LlmException error)
        {
            return error.Kind is LlmFailureKind.Temporary or LlmFailureKind.UnusableAnswer;
        }

        async UniTask WaitToRetryAsync(LlmException error, CancellationToken cancellationToken)
        {
            var retryAt = clock() + pace.Next(error.RetryAfter);
            RetryScheduled?.Invoke(error, retryAt);
            await WaitUntilAsync(retryAt, cancellationToken);
        }

        /// <summary>行動を、その終わりの時刻まで実行する。終わりの時刻が過ぎていたら、何もしない。</summary>
        /// <remarks>
        /// 行動が早く終わっても、例外で終わっても、終わりの時刻まで待つ。やり直すと、すぐ終わる行動が、毎フレーム実行され続ける。
        /// </remarks>
        /// <param name="step">実行する行動。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask PerformAsync(ActionStep step, CancellationToken cancellationToken)
        {
            if (clock() >= step.End) return;

            StepStarted?.Invoke(step);
            var result = await runner.RunAsync(step.Action, step.End, cancellationToken);
            StepEnded?.Invoke(step, result);
            await WaitUntilAsync(step.End, cancellationToken);
        }

        /// <summary>時計がその時刻になるまで、毎フレーム時計を読んで待つ。</summary>
        /// <param name="time">待つのを終える時刻。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask WaitUntilAsync(DateTime time, CancellationToken cancellationToken)
        {
            while (clock() < time) await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
        }
    }
}
