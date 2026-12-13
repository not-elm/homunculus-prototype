namespace Hmcs.Actions.Host
{
    /// <summary>行動の実行の終わり方。</summary>
    public enum ActionOutcome
    {
        /// <summary>行動が自分で終わった。</summary>
        Completed,

        /// <summary>持ち時間が来たので、終わらせた。</summary>
        TimeLimitReached,

        /// <summary>行動が例外で終わった。</summary>
        Failed
    }
}
