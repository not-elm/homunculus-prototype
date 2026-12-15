using System;

namespace Hmcs.Actions.Host
{
    /// <summary>1 回の実行で、行動に渡すもの。</summary>
    internal sealed class ActionContext : IActionContext
    {
        /// <summary>持ち時間の終わりと、体から作る。</summary>
        /// <param name="endsAt">持ち時間の終わり。PC の現地の時刻で渡す。</param>
        /// <param name="body">行動をするキャラクターの体。</param>
        internal ActionContext(DateTime endsAt, ICharacterBody body)
        {
            EndsAt = endsAt;
            Body = body;
        }

        /// <inheritdoc />
        public DateTime EndsAt { get; }

        /// <inheritdoc />
        public ICharacterBody Body { get; }
    }
}
