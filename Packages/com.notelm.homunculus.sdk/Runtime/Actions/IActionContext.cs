using System;

namespace Hmcs.Actions
{
    /// <summary>実行中の行動に、アプリが渡すもの。</summary>
    /// <remarks>
    /// 実装するのはアプリだけである。拡張は、受け取ったものを使うだけにして、自分では実装しない。
    /// アプリは、あとからメンバーを足すことがある。
    /// </remarks>
    public interface IActionContext
    {
        /// <summary>持ち時間の終わり。PC の現地の時刻である。</summary>
        DateTime EndsAt { get; }

        /// <summary>この行動をするキャラクターの体。null にはならない。</summary>
        ICharacterBody Body { get; }
    }
}
