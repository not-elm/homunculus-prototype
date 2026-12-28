using System;
using System.Threading;
using Cysharp.Threading.Tasks;

namespace Hmcs.Actions.Host
{
    /// <summary>行動を、1 つずつ実行する。持ち時間が来たら終わらせ、頼まれたら途中で止める。</summary>
    /// <remarks>
    /// キャラクターごとに 1 つ作る。どのメンバーもメインスレッドから呼ぶ。続きもメインスレッドで動く。
    /// 行動に止まるよう伝えたあとは、行動が実際に終わるまで待つ。止まらない行動があると、実行は終わらない。
    /// </remarks>
    public sealed class ActionRunner
    {
        readonly Func<DateTime> clock;
        readonly ICharacterBody body;
        readonly Action<string> writeNote;
        readonly IActionMind mind;

        /// <summary>今の時刻を返す時計、行動をするキャラクターの体、行動が書いた文の書き手、考えさせる口から作る。</summary>
        /// <param name="clock">PC の現地の時刻を返す。持ち時間が来たかを確かめるために、毎フレーム呼ぶ。</param>
        /// <param name="body">実行する行動に渡す、キャラクターの体。</param>
        /// <param name="writeNote">
        /// 実行中の行動が <see cref="IActionContext.LogActivity"/> で書いた文を、メインスレッドで、その場で受け取る。
        /// 文が決まりに合わなければ、<see cref="ArgumentException"/> を投げる。投げた例外は、行動に返る。
        /// </param>
        /// <param name="mind">実行中の行動が <see cref="IActionContext.ThinkAsync"/> で渡したことを、キャラクターに考えさせる口。</param>
        public ActionRunner(Func<DateTime> clock, ICharacterBody body, Action<string> writeNote, IActionMind mind)
        {
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.body = body ?? throw new ArgumentNullException(nameof(body));
            this.writeNote = writeNote ?? throw new ArgumentNullException(nameof(writeNote));
            this.mind = mind ?? throw new ArgumentNullException(nameof(mind));
        }

        /// <summary>行動を実行していて、まだ終わっていないか。</summary>
        public bool IsRunning { get; private set; }

        /// <summary>行動を実行し、終わり方を返す。</summary>
        /// <remarks>
        /// 持ち時間が来たら、行動に取り消しを伝え、終わるのを待って <see cref="ActionOutcome.TimeLimitReached"/> を返す。
        /// 始める前から持ち時間が過ぎていれば、行動を始めずに、同じ結果を返す。
        /// 行動の例外は投げずに、<see cref="ActionOutcome.Failed"/> の結果に入れて返す。
        /// 頼んだ側が取り消したときも、行動が終わるのを待ってから終わる。
        /// </remarks>
        /// <param name="action">実行する行動。</param>
        /// <param name="detail">この実行で、具体的にすること。決まっていなければ空の文。そのまま行動に渡す。</param>
        /// <param name="endsAt">持ち時間の終わり。PC の現地の時刻で渡す。</param>
        /// <param name="cancellationToken">頼んだ側の取り消しの合図。行動にも伝わる。</param>
        /// <exception cref="ArgumentException">行動か、することの文がない。または、持ち時間の終わりが協定世界時である。</exception>
        /// <exception cref="InvalidOperationException">メインスレッドの外から呼んだ。または、ほかの行動を実行している。</exception>
        public async UniTask<ActionResult> RunAsync(
            ActionDefinition action, string detail, DateTime endsAt, CancellationToken cancellationToken)
        {
            RequireMainThread();
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (detail == null) throw new ArgumentNullException(nameof(detail));

            RequireLocalTime(endsAt, nameof(endsAt));
            RequireIdle();
            cancellationToken.ThrowIfCancellationRequested();
            if (clock() >= endsAt) return ActionResult.TimeLimitReached;

            IsRunning = true;
            try
            {
                return await RunToEndAsync(action, detail, endsAt, cancellationToken);
            }
            finally
            {
                IsRunning = false;
            }
        }

        static void RequireMainThread()
        {
            if (PlayerLoopHelper.IsMainThread) return;

            throw new InvalidOperationException("行動は、メインスレッドから実行してください。");
        }

        static void RequireLocalTime(DateTime time, string paramName)
        {
            if (time.Kind == DateTimeKind.Utc) throw new ArgumentException("現地の時刻で渡してください。", paramName);
        }

        void RequireIdle()
        {
            if (IsRunning) throw new InvalidOperationException("ほかの行動を実行しています。終わってから頼んでください。");
        }

        async UniTask<ActionResult> RunToEndAsync(
            ActionDefinition action, string detail, DateTime endsAt, CancellationToken cancellationToken)
        {
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var run = new ActionRun();
            var context = new ActionContext(action, detail, endsAt, body, writeNote, mind, stop.Token);
            WatchAsync(action, context, stop.Token, run).Forget();

            var timeLimitReached = await WaitForEndAsync(run, endsAt, stop);

            cancellationToken.ThrowIfCancellationRequested();
            if (timeLimitReached) return ActionResult.TimeLimitReached;

            return run.Error == null ? ActionResult.Completed : ActionResult.Failed(run.Error);
        }

        static async UniTaskVoid WatchAsync(
            ActionDefinition action, ActionContext context, CancellationToken stop, ActionRun run)
        {
            Exception error = null;
            try
            {
                await action.RunAsync(context, stop);
            }
            catch (Exception caught)
            {
                error = caught;
            }

            await UniTask.SwitchToMainThread();
            context.End();
            run.End(error);
        }

        /// <summary>行動が終わるまで、フレームごとに待つ。持ち時間が来たら、行動に止まるよう伝える。</summary>
        /// <param name="run">終わるのを待つ実行。</param>
        /// <param name="endsAt">持ち時間の終わり。</param>
        /// <param name="stop">行動に止まるよう伝えるときに、取り消すもの。</param>
        /// <returns>持ち時間が来て止めたなら true。</returns>
        async UniTask<bool> WaitForEndAsync(ActionRun run, DateTime endsAt, CancellationTokenSource stop)
        {
            var timeLimitReached = false;
            while (!run.HasEnded)
            {
                if (!stop.IsCancellationRequested && clock() >= endsAt)
                {
                    timeLimitReached = true;
                    stop.Cancel();
                }

                await UniTask.Yield();
            }

            return timeLimitReached;
        }

        /// <summary>1 回の実行の、行動の終わり。メインスレッドからだけ触る。</summary>
        sealed class ActionRun
        {
            /// <summary>行動が終わったか。</summary>
            internal bool HasEnded { get; private set; }

            /// <summary>行動が投げた例外。投げずに終わったなら null。</summary>
            internal Exception Error { get; private set; }

            /// <summary>行動が終わったことを記す。</summary>
            /// <param name="error">行動が投げた例外。投げずに終わったなら null。</param>
            internal void End(Exception error)
            {
                Error = error;
                HasEnded = true;
            }
        }
    }
}
