using System;
using System.IO;
using System.Linq;
using System.Threading;
using Cysharp.Threading.Tasks;
using Hmcs.Actions.Host;
using Hmcs.Llm;
using Hmcs.Memory;
using Hmcs.Planning;
using Hmcs.Remembering;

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
        readonly IGoalReviser goalReviser;
        readonly RetryPace pace = new RetryPace();

        /// <summary>回しているペルソナ。回していない間は null。</summary>
        Persona persona;

        /// <summary>今、沿っている計画。まだ用意していなければ null。作り直しで差し替わる。</summary>
        DailyPlan plan;

        /// <summary>今の回りを止めて、計画から決め直させるための合図。回りの外では null。</summary>
        CancellationTokenSource roundStop;

        /// <summary>回し始めた回数。作り直しの答えが、頼んだときと同じ回のものかを見分ける。</summary>
        int runCount;

        /// <summary>計画を作る部品、予定を分ける部品、行動の登録簿、行動を実行する部品、時計、目標を書き換える部品から作る。どれも閉じない。</summary>
        /// <param name="planner">計画を作る部品。</param>
        /// <param name="decomposer">予定を、行動の並びに分ける部品。</param>
        /// <param name="actions">行動の登録簿。</param>
        /// <param name="runner">行動を実行する部品。</param>
        /// <param name="clock">PC の現地の時刻を返す。待っている間は、毎フレーム呼ぶ。</param>
        /// <param name="goalReviser">今日の計画を新しく作る前に、目標の書き換えを頼む部品。null なら、書き換えを頼まない。</param>
        public DayLoop(
            DailyPlanner planner,
            PlanDecomposer decomposer,
            ActionRegistry actions,
            ActionRunner runner,
            Func<DateTime> clock,
            IGoalReviser goalReviser = null)
        {
            this.planner = planner ?? throw new ArgumentNullException(nameof(planner));
            this.decomposer = decomposer ?? throw new ArgumentNullException(nameof(decomposer));
            this.actions = actions ?? throw new ArgumentNullException(nameof(actions));
            this.runner = runner ?? throw new ArgumentNullException(nameof(runner));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.goalReviser = goalReviser;
        }

        /// <summary>計画を用意した。回し始めたとき、日が変わったとき、作り直した計画に乗り換えたときに起きる。</summary>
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
        /// 目標を書き換える部品を渡してあれば、今日の計画を新しく作る前に、目標の書き換えを頼み、そのあとは返ったペルソナで頼む。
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
            runCount++;
            this.persona = persona;
            plan = null;
            try
            {
                pace.Reset();
                await LiveAsync(cancellationToken);
            }
            finally
            {
                IsRunning = false;
                this.persona = null;
            }
        }

        /// <summary>今日の計画の、今の時刻より後を作り直し、できた計画に乗り換える。</summary>
        /// <remarks>
        /// 新しい計画ができるまでは、今の計画と、実行中の行動を続ける。できたら、<see cref="PlanReady"/> で知らせ、
        /// 実行中の行動を止め、それが終わってから、そのときの時刻を含む予定を分け直す。止めた行動は、終わったとは知らせない。
        /// 失敗しても、1 日を回すのは止まらない。頼み直しもしない。
        /// </remarks>
        /// <param name="reason">作り直す理由の文。null か空白だけなら、利用者に頼まれて考え直すものとして扱う。</param>
        /// <param name="cancellationToken">作り直しの頼みをやめるための、取り消しの合図。1 日を回すのは止めない。</param>
        /// <returns>
        /// 乗り換えた計画。今日の計画がなくて作り直さなかったときと、答えが届いたときに、計画の日が終わっていたか、
        /// 1 日を回すのが終わっていて乗り換えなかったときは、null。
        /// </returns>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。または、1 日を回していない。</exception>
        /// <exception cref="LlmException">AI に計画を作り直してもらえない。</exception>
        /// <exception cref="IOException">計画の保存先を使えない。</exception>
        public async UniTask<DailyPlan> ReplanAsync(string reason, CancellationToken cancellationToken)
        {
            RequireMainThread();
            RequireRunning();

            var run = runCount;
            var remade = await planner.ReplanAsync(persona, DescribeAbilities(), reason, clock(), cancellationToken);
            if (remade == null || !CanSwitchTo(remade, run)) return null;

            plan = remade;
            PlanReady?.Invoke(remade);
            roundStop?.Cancel();
            return remade;
        }

        /// <summary>作り直した計画に、乗り換えてよいか。</summary>
        /// <param name="remade">作り直した計画。</param>
        /// <param name="run">作り直しを頼んだときの、回し始めた回数。</param>
        /// <returns>頼んだときの回がまだ続いていて、計画の日が終わっていなければ、真。</returns>
        bool CanSwitchTo(DailyPlan remade, int run)
        {
            return IsRunning && run == runCount && clock() < remade.End;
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

        void RequireRunning()
        {
            if (!IsRunning) throw new InvalidOperationException("1 日を回していないので、計画を作り直せません。");
        }

        /// <summary>そのときの時刻から、するべきことを決め直すことを、くり返す。</summary>
        /// <remarks>
        /// 1 回りは、乗り換えの合図のもとで行う。合図で止まったら、次の回りで、差し替わった計画から決め直す。
        /// </remarks>
        /// <param name="cancellationToken">1 日を止めるための、取り消しの合図。</param>
        async UniTask LiveAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                using var round = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                roundStop = round;
                try
                {
                    await LiveOneRoundAsync(round.Token);
                }
                catch (OperationCanceledException) when (IsSwitching(round, cancellationToken))
                {
                    // NOTE: 乗り換えで止まっただけなので、終わらずに、次の回りへ進む。
                }
                finally
                {
                    roundStop = null;
                }
            }
        }

        /// <summary>取り消しが、乗り換えの合図によるものか。</summary>
        /// <remarks>
        /// AI への頼みは、接続が途中で閉じたときも、取り消しとして終わる。合図を見ずに受けると、そのときに、終わらずに回り続ける。
        /// </remarks>
        /// <param name="round">今の回りの、乗り換えの合図。</param>
        /// <param name="cancellationToken">1 日を止めるための、取り消しの合図。</param>
        static bool IsSwitching(CancellationTokenSource round, CancellationToken cancellationToken)
        {
            return round.IsCancellationRequested && !cancellationToken.IsCancellationRequested;
        }

        /// <summary>今の時刻から、するべきことを 1 つ決めて、それが終わるまで行う。</summary>
        /// <param name="cancellationToken">この回りを止めるための、取り消しの合図。</param>
        async UniTask LiveOneRoundAsync(CancellationToken cancellationToken)
        {
            var now = clock();
            if (plan == null || now >= plan.End) plan = await PrepareAsync(now, cancellationToken);
            else if (now < plan.Entries[0].Start) await WaitUntilAsync(plan.Entries[0].Start, cancellationToken);
            else await FollowEntryAsync(plan, now, cancellationToken);
        }

        /// <summary>その時刻の 1 日の計画を用意する。</summary>
        /// <param name="now">今の時刻。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        /// <returns>用意した計画。頼み直しを待ったなら null。</returns>
        async UniTask<DailyPlan> PrepareAsync(DateTime now, CancellationToken cancellationToken)
        {
            await ReviseGoalAsync(now, cancellationToken);
            var prepared = await AskAsync(
                () => planner.GetOrCreateAsync(persona, DescribeAbilities(), now, cancellationToken), cancellationToken);
            if (prepared != null) PlanReady?.Invoke(prepared);

            return prepared;
        }

        /// <summary>今日の計画がまだ保存されていなければ、計画を頼む前に、目標の書き換えを頼み、返ったペルソナに替える。</summary>
        /// <remarks>書き換えの部品は、失敗しても例外を投げずに、渡したペルソナを返す。同じ計画の日付では、1 回しか書き換えない。</remarks>
        /// <param name="now">今の時刻。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask ReviseGoalAsync(DateTime now, CancellationToken cancellationToken)
        {
            if (goalReviser == null) return;
            if (await planner.FindTodayAsync(persona, now, cancellationToken) != null) return;

            persona = await goalReviser.ReviseAsync(persona, DailyPlan.DateAt(now), cancellationToken);
        }

        string[] DescribeAbilities()
        {
            return actions.All.Select(action => action.Description).ToArray();
        }

        /// <summary>その時刻を含む予定を、行動の並びに分け、並びの行動を順に実行する。</summary>
        /// <param name="current">今の時刻を含む計画。</param>
        /// <param name="now">今の時刻。</param>
        /// <param name="cancellationToken">取り消しの合図。</param>
        async UniTask FollowEntryAsync(DailyPlan current, DateTime now, CancellationToken cancellationToken)
        {
            var schedule = await AskAsync(
                () => decomposer.DecomposeAsync(persona, current, actions.All, now, cancellationToken), cancellationToken);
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
            return error.Kind is LlmFailureKind.Temporary or LlmFailureKind.UnusableAnswer or LlmFailureKind.UsageLimitReached;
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
            var result = await runner.RunAsync(step.Action, step.Detail, step.End, cancellationToken);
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
