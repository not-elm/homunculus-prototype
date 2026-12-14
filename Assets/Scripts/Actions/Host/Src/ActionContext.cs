using System;

namespace Hmcs.Actions.Host
{
    /// <summary>1 回の実行で、行動に渡すもの。</summary>
    internal sealed class ActionContext : IActionContext
    {
        /// <summary>持ち時間の終わりから作る。</summary>
        /// <param name="endsAt">持ち時間の終わり。PC の現地の時刻で渡す。</param>
        internal ActionContext(DateTime endsAt)
        {
            EndsAt = endsAt;
        }

        /// <inheritdoc />
        public DateTime EndsAt { get; }
    }
}
