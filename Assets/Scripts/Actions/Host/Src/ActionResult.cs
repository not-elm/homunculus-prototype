using System;

namespace Hmcs.Actions.Host
{
    /// <summary>行動を 1 回実行した結果。作ったあとは変わらない。</summary>
    public sealed class ActionResult
    {
        ActionResult(ActionOutcome outcome, Exception error)
        {
            Outcome = outcome;
            Error = error;
        }

        /// <summary>行動が自分で終わったときの結果。</summary>
        internal static ActionResult Completed => new ActionResult(ActionOutcome.Completed, null);

        /// <summary>持ち時間が来て終わらせたときの結果。</summary>
        internal static ActionResult TimeLimitReached => new ActionResult(ActionOutcome.TimeLimitReached, null);

        /// <summary>終わり方。</summary>
        public ActionOutcome Outcome { get; }

        /// <summary>行動が投げた例外。終わり方が <see cref="ActionOutcome.Failed"/> のときだけ入り、ほかは null である。</summary>
        public Exception Error { get; }

        /// <summary>行動が例外で終わったときの結果を作る。</summary>
        /// <param name="error">行動が投げた例外。</param>
        internal static ActionResult Failed(Exception error)
        {
            return new ActionResult(ActionOutcome.Failed, error);
        }
    }
}
